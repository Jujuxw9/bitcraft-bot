# Vérification automatique de la mémoire du projet (dossier memory/ et CLAUDE.md).
# Contrôles mécaniques seulement (le sens est vérifié par l'agent mémoire : voir PROMPT.md).
# Usage : powershell -ExecutionPolicy Bypass -File tools/agent-memoire/verifier-memoire.ps1
# Sortie : une ligne par problème, « ERREUR » (à corriger) ou « ATTENTION » (à regarder). Code de sortie 1 s'il y a une erreur.
# Structure depuis le 2026-12-14 (D-126, D-130) : ETAT.md et PASSATION.md à la racine de memory/,
# memory/archive/ (ancien, lecture seule) et memory/site-recettes/ (autre session) ignorés pour les règles de forme.

$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [Text.Encoding]::UTF8
$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$memory = Join-Path $root 'memory'
$archive = Join-Path $memory 'archive'
$site = Join-Path $memory 'site-recettes'
$errors = 0
$warnings = 0

function Report([string]$level, [string]$file, [string]$message) {
    $relative = $file.Replace($root + '\', '').Replace('\', '/')
    Write-Host "$level  $relative : $message"
    if ($level -eq 'ERREUR') { $script:errors++ } else { $script:warnings++ }
}

function Read-Text([string]$path) { [IO.File]::ReadAllText($path, [Text.Encoding]::UTF8) }
function Is-Under([string]$path, [string]$dir) { $path.StartsWith($dir + '\', [StringComparison]::OrdinalIgnoreCase) }
function Line-Count([string]$path) { @(Get-Content $path -Encoding UTF8).Count }

$all = @(Get-ChildItem $memory -Recurse -Filter *.md) + @(Get-Item (Join-Path $root 'CLAUDE.md')) + @(Get-Item (Join-Path $root 'README.md'))
$living = @($all | Where-Object { -not (Is-Under $_.FullName $archive) -and -not (Is-Under $_.FullName $site) })

# 1. Liens Markdown vers des fichiers qui n'existent pas.
#    Fichiers vivants : ERREUR. Archive et site des recettes : ATTENTION (on ne les réécrit pas).
foreach ($f in $all) {
    $level = if ($living -contains $f) { 'ERREUR' } else { 'ATTENTION' }
    $text = Read-Text $f.FullName
    $text = [regex]::Replace($text, '(?s)```.*?```', '')   # blocs de code ignorés (gabarits)
    foreach ($m in [regex]::Matches($text, '\]\(([^)\s]+)\)')) {
        $target = $m.Groups[1].Value
        if ($target -match '^(https?:|mailto:|#)') { continue }
        $target = ($target -split '#')[0]
        if ($target -eq '') { continue }
        $target = [Uri]::UnescapeDataString($target)
        $full = [IO.Path]::GetFullPath((Join-Path $f.DirectoryName $target))
        if (-not (Test-Path $full)) { Report $level $f.FullName "lien cassé vers « $target »" }
    }
}

# 2. Décisions et questions : un fichier par ID, ID unique, listé dans l'index avec le même statut.
function Check-Series([string]$folder, [string]$prefix) {
    $dir = Join-Path $memory $folder
    $index = Read-Text (Join-Path $dir 'README.md')
    $ids = @{}
    foreach ($f in Get-ChildItem $dir -Filter "$prefix-*.md") {
        if ($f.Name -notmatch "^$prefix-(\d{3})-") { Report 'ERREUR' $f.FullName "nom hors format $prefix-NNN-sujet.md"; continue }
        $id = "$prefix-$($Matches[1])"
        if ($ids.ContainsKey($id)) { Report 'ERREUR' $f.FullName "identifiant $id en double (aussi : $($ids[$id]))" }
        $ids[$id] = $f.Name
        if ($index -notmatch [regex]::Escape("($($f.Name))")) { Report 'ERREUR' (Join-Path $dir 'README.md') "$id absent de l'index" }
        $text = Read-Text $f.FullName
        if ($text -notmatch "^#\s*$id\b") { Report 'ATTENTION' $f.FullName "le titre ne commence pas par « # $id »" }
        if ($text -match '\*\*Statut\*\*\s*:\s*([^\r\n]+)') {
            $status = $Matches[1].Trim()
            $row = ($index -split "`n") | Where-Object { $_ -match [regex]::Escape("[$id]") } | Select-Object -First 1
            $first = ($status -split '[\s(;]')[0]
            if ($row -and $row -notmatch [regex]::Escape($first)) { Report 'ATTENTION' $f.FullName "statut « $status » différent de l'index" }
            foreach ($ref in [regex]::Matches($status, '(D|Q)-\d{3}')) {
                $refDir = if ($ref.Value.StartsWith('D')) { 'decisions' } else { 'questions-ouvertes' }
                if (-not (Get-ChildItem (Join-Path $memory $refDir) -Filter "$($ref.Value)-*.md")) { Report 'ERREUR' $f.FullName "statut renvoie vers $($ref.Value), qui n'existe pas" }
            }
        } else { Report 'ATTENTION' $f.FullName "pas de ligne « **Statut** : … »" }
    }
    # Trous dans la numérotation (un ID n'est jamais réutilisé : un trou est suspect).
    $numbers = $ids.Keys | ForEach-Object { [int]$_.Substring($prefix.Length + 1) } | Sort-Object
    if ($numbers) {
        for ($n = 1; $n -le $numbers[-1]; $n++) {
            if ($numbers -notcontains $n) { Report 'ATTENTION' $dir ("{0}-{1:000} manquant dans la suite" -f $prefix, $n) }
        }
    }
    # Lignes de l'index sans fichier.
    foreach ($m in [regex]::Matches($index, "\[($prefix-\d{3})\]\(([^)]+)\)")) {
        if (-not (Test-Path (Join-Path $dir $m.Groups[2].Value))) { Report 'ERREUR' (Join-Path $dir 'README.md') "$($m.Groups[1].Value) listé mais fichier absent" }
    }
}
Check-Series 'decisions' 'D'
Check-Series 'questions-ouvertes' 'Q'

# 3. Index des décisions : section « Règles en vigueur » présente, historique en UN tableau continu.
$decIndexPath = Join-Path $memory 'decisions/README.md'
$decLines = @(Get-Content $decIndexPath -Encoding UTF8)
if (-not ($decLines -match '^## Règles en vigueur')) { Report 'ERREUR' $decIndexPath "section « ## Règles en vigueur » absente" }
$rowIdx = @(for ($i = 0; $i -lt $decLines.Count; $i++) { if ($decLines[$i] -match '^\| \[D-\d{3}\]') { $i } })
if ($rowIdx.Count -gt 0) {
    for ($i = $rowIdx[0]; $i -le $rowIdx[-1]; $i++) {
        if ($decLines[$i] -notmatch '^\|') { Report 'ERREUR' $decIndexPath "historique coupé à la ligne $($i + 1) : le tableau D-NNN doit être continu"; break }
    }
}

# 4. Chaque fichier vivant est cité dans le README.md de son dossier, dans memory/README.md ou dans memory/ETAT.md.
$mainIndex = (Read-Text (Join-Path $memory 'README.md')) + (Read-Text (Join-Path $memory 'ETAT.md'))
foreach ($dir in @(Get-Item $memory) + @(Get-ChildItem $memory -Directory -Recurse)) {
    if ((Is-Under $dir.FullName $archive) -or $dir.FullName -eq $archive -or (Is-Under $dir.FullName $site) -or $dir.FullName -eq $site) { continue }
    $localIndex = Join-Path $dir.FullName 'README.md'
    $local = if (Test-Path $localIndex) { Read-Text $localIndex } else { '' }
    foreach ($f in Get-ChildItem $dir.FullName -Filter *.md -File) {
        if ($f.Name -eq 'README.md') { continue }
        if ($local -notmatch [regex]::Escape($f.Name) -and $mainIndex -notmatch [regex]::Escape($f.Name)) {
            Report 'ERREUR' $f.FullName "pas cité dans un index (README.md du dossier, memory/README.md ou memory/ETAT.md)"
        }
    }
}

# 5. Fichiers de démarrage courts (D-126) : lecture en moins de 5 minutes.
$limits = @{ 'memory/ETAT.md' = 80; 'memory/PASSATION.md' = 40; 'CLAUDE.md' = 70 }
foreach ($k in $limits.Keys) {
    $p = Join-Path $root $k
    if (-not (Test-Path $p)) { Report 'ERREUR' $p "absent"; continue }
    $n = Line-Count $p
    if ($n -gt $limits[$k]) { Report 'ERREUR' $p "$n lignes ($($limits[$k]) au plus)" }
}

# 6. Fichiers vivants trop longs (règle de découpage : ~300 lignes).
foreach ($f in $living) {
    $n = Line-Count $f.FullName
    if ($n -gt 300) { Report 'ATTENTION' $f.FullName "$n lignes (découper au-delà de ~300)" }
}

# 7. Version : Directory.Build.props, ETAT.md et dernier .exe local doivent concorder.
[xml]$props = Get-Content (Join-Path $root 'Directory.Build.props') -Encoding UTF8
$version = ($props.Project.PropertyGroup.Version | Where-Object { $_ }) | Select-Object -First 1
$etat = Join-Path $memory 'ETAT.md'
if ((Read-Text $etat) -notmatch [regex]::Escape("v$version")) { Report 'ATTENTION' $etat "ne cite pas la version en cours v$version" }
$exe = Join-Path $root "artifacts/release/BitcraftBot-v$version.exe"
if (-not (Test-Path $exe)) { Report 'ATTENTION' $exe "absent : la version v$version n'est pas fabriquée" }

# 8. Jeton ou e-mail : interdit partout, archive comprise (D-039).
foreach ($f in $all) {
    $text = Read-Text $f.FullName
    if ($text -match 'eyJ[A-Za-z0-9_-]{20,}\.[A-Za-z0-9_-]{20,}') { Report 'ERREUR' $f.FullName "ressemble à un jeton : à retirer tout de suite" }
    if ($text -match '[A-Za-z0-9._%+-]+@(gmail|hotmail|outlook|yahoo|orange|free)\.[a-z]{2,}') { Report 'ERREUR' $f.FullName "adresse e-mail personnelle : à retirer" }
}

Write-Host ""
Write-Host "Bilan : $errors erreur(s), $warnings point(s) d'attention, $($all.Count) fichiers lus ($($living.Count) vivants)."
if ($errors -gt 0) { exit 1 }
