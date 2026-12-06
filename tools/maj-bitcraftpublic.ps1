# Met à jour les copies du dépôt officiel BitCraftPublic (06/12).
# - references/BitCraftPublic-complet/ : clone complet (client Unity + assets, ~11 Go), jamais dans Git.
# - references/BitCraftPublic/ : seulement le code (licence Apache 2.0), versionné dans le dépôt du bot.
# Lecture seule : rien n'est compilé ni lancé.
# Usage : .\tools\maj-bitcraftpublic.ps1            (vérifie, met à jour si besoin)
#         .\tools\maj-bitcraftpublic.ps1 -Verifier  (vérifie seulement)
param([switch]$Verifier)

$ErrorActionPreference = 'Stop'
$racine = Split-Path -Parent $PSScriptRoot
$complet = Join-Path $racine 'references\BitCraftPublic-complet'
$code = Join-Path $racine 'references\BitCraftPublic'
$url = 'https://github.com/clockworklabs/BitCraftPublic'

$distant = ((git ls-remote $url HEAD) -split '\s+')[0]
if (-not (Test-Path (Join-Path $complet '.git'))) {
    Write-Host "Clone complet absent : git clone $url (environ 4,4 Go à télécharger)."
    if ($Verifier) { exit 1 }
    git -c core.longpaths=true clone $url $complet
    git -C $complet config core.longpaths true
}
$local = (git -C $complet rev-parse HEAD).Trim()
Write-Host "En ligne : $distant"
Write-Host "Local    : $local"
if ($distant -eq $local -and (Test-Path $code)) {
    Write-Host 'À jour : rien à faire.'
    exit 0
}
if ($Verifier) {
    Write-Host 'Nouvelle version en ligne : relancer sans -Verifier pour mettre à jour.'
    exit 2
}

git -C $complet pull --ff-only
$nouveau = (git -C $complet rev-parse HEAD).Trim()
Write-Host 'Fichiers changés :'
git -C $complet diff --stat "$local" "$nouveau" | Select-Object -Last 1

# Copie du code seul : sources et fichiers de projet (voir NOTICE du dépôt). Les assets ne sont pas libres.
$motif = '(\.(cs|rs|py|sh|shader|hlsl|cginc|compute|sln|csproj|asmdef|asmref|proto|sql|ps1)$|(^|/)Cargo\.(toml|lock)$|^[A-Z-]+\.md$|^(LICENSE|NOTICE|DEVELOP\.md)$|(^|/)README\.md$|^\.bitcraft-source-sha$)'
$liste = git -C $complet ls-tree -r --name-only HEAD | Where-Object { $_ -match $motif }
$tmpListe = [IO.Path]::GetTempFileName()
$tmpIndex = [IO.Path]::GetTempFileName()
Remove-Item $tmpIndex
[IO.File]::WriteAllLines($tmpListe, $liste)
$neuf = "$code-neuf"
if (Test-Path $neuf) { Remove-Item -Recurse -Force $neuf }
$env:GIT_INDEX_FILE = $tmpIndex
try {
    git -C $complet read-tree HEAD
    Get-Content $tmpListe | git -C $complet checkout-index "--prefix=$neuf/" --stdin
} finally {
    Remove-Item Env:GIT_INDEX_FILE
    Remove-Item $tmpListe, $tmpIndex -ErrorAction SilentlyContinue
}
if (Test-Path $code) { Remove-Item -Recurse -Force $code }
Move-Item $neuf $code
Write-Host "Copie du code refaite : $($liste.Count) fichiers. Penser à mettre à jour references/README.md (commit $($nouveau.Substring(0,9)))."
