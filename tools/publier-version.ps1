# Fabrique le .exe de la version en cours et le range (D-040).
#   artifacts/release/ : toujours la dernière version (BitcraftBot-vX.Y.Z.exe, config.local.json,
#                        donnees-jeu/, journaux/ de toutes les versions, rangés par version).
#   artifacts/old/vX.Y.Z/ : les 10 versions précédentes (les plus anciennes sont supprimées).
# La version est lue dans Directory.Build.props.
# Usage : powershell -ExecutionPolicy Bypass -File tools/publier-version.ps1

$ErrorActionPreference = 'Stop'

# Règle de Julien (29/11) : old/ ne garde que les 10 dernières versions ; les plus anciennes sont supprimées.
# Les dossiers au nom illisible (ex. « vinconnue ») ne sont jamais touchés.
# Usage seul : powershell -File tools/publier-version.ps1 -RangerSeulement
function Ranger-AnciennesVersions([string]$oldDir, [int]$keep = 10) {
    if (-not (Test-Path $oldDir)) { return }
    $dirs = foreach ($d in Get-ChildItem $oldDir -Directory) {
        $v = $null
        if ([version]::TryParse(($d.Name -replace '^v', ''), [ref]$v)) { [pscustomobject]@{ Dir = $d; Version = $v } }
    }
    $toDelete = @($dirs | Sort-Object Version -Descending | Select-Object -Skip $keep)
    foreach ($x in $toDelete) {
        Remove-Item -Recurse -Force $x.Dir.FullName
        Write-Host "Ancienne version $($x.Dir.Name) supprimée (on garde les $keep dernières)."
    }
}

if ($args -contains '-RangerSeulement') {
    Ranger-AnciennesVersions (Join-Path (Join-Path (Split-Path -Parent $PSScriptRoot) 'artifacts') 'old')
    return
}
$root = Split-Path -Parent $PSScriptRoot
$artifacts = Join-Path $root 'artifacts'
$release = Join-Path $artifacts 'release'
$old = Join-Path $artifacts 'old'
$build = Join-Path $artifacts 'build'

[xml]$props = Get-Content (Join-Path $root 'Directory.Build.props') -Encoding UTF8
$version = ($props.Project.PropertyGroup.Version | Where-Object { $_ }) | Select-Object -First 1
if (-not $version) { throw "Version introuvable dans Directory.Build.props." }

Write-Host "Fabrication de la version $version..."
if (Test-Path $build) { Remove-Item -Recurse -Force $build }
dotnet publish (Join-Path $root 'src\BitcraftBot.App') -c Release -r win-x64 `
    --self-contained true -p:PublishSingleFile=true -o $build
if ($LASTEXITCODE -ne 0) { throw "Échec de la fabrication." }

$newExe = Join-Path $build 'BitcraftBot.exe'
$sizeMb = (Get-Item $newExe).Length / 1MB
if ($sizeMb -gt 100) { Write-Warning ("Le .exe fait {0:N1} Mo : trop gros pour une Release GitHub (100 Mo)." -f $sizeMb) }

# Les anciennes versions de release/ partent dans old/vX.Y.Z/ (BitcraftBot.exe d'avant la v0.3.15, ou BitcraftBot-vX.Y.Z.exe).
New-Item -ItemType Directory -Force $release, $old | Out-Null
$targetName = "BitcraftBot-v$version.exe"
foreach ($exe in Get-ChildItem $release -Filter 'BitcraftBot*.exe') {
    if ($exe.Name -eq $targetName) { continue }
    $current = $exe.VersionInfo.ProductVersion -replace '\+.*$', ''
    if (-not $current) { $current = 'inconnue' }
    $dest = Join-Path $old "v$current"
    New-Item -ItemType Directory -Force $dest | Out-Null
    Move-Item $exe.FullName (Join-Path $dest $exe.Name) -Force
    Write-Host "Ancienne version v$current rangée dans $dest"
}

Ranger-AnciennesVersions $old

$currentExe = Join-Path $release $targetName
Copy-Item $newExe $currentExe -Force
Remove-Item -Recurse -Force $build

# v0.5.9 (E-006) : le gardien, à côté du bot (son nom ne commence pas par « BitcraftBot » : jamais rangé dans old/).
dotnet publish (Join-Path $root 'src\BitcraftBot.Guardian') -c Release -r win-x64 `
    --self-contained true -p:PublishSingleFile=true -o $build
if ($LASTEXITCODE -ne 0) { throw "Échec de la fabrication du gardien." }
Copy-Item (Join-Path $build 'Gardien-BitcraftBot.exe') (Join-Path $release 'Gardien-BitcraftBot.exe') -Force
Remove-Item -Recurse -Force $build
Write-Host "OK : Gardien-BitcraftBot.exe dans $release."
Write-Host ("OK : {0} dans {1} ({2:N1} Mo)." -f $targetName, $release, $sizeMb)
