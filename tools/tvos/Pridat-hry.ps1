# Vloží tvoje vlastní hry (jedničku, dvojku, trojku) do aplikace pro Apple TV.
# Spouští se dvojklikem na Pridat-hry.cmd. Vedle musí ležet HPEngine-tvOS.ipa; výsledek je HarryPotter-AppleTV.ipa.
# Hry hledá tam, kam je nainstaloval HPEngine pro Windows. Jinou složku jde zadat ručně:
#   Pridat-hry.cmd -HP1 "D:\Hry\HP1" -HP2 "..." -HP3 "..."
param([string]$HP1, [string]$HP2, [string]$HP3, [string]$Ipa, [string]$Out)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
if (-not $Ipa) { $Ipa = Join-Path $PSScriptRoot 'HPEngine-tvOS.ipa' }
if (-not $Out) { $Out = Join-Path $PSScriptRoot 'HarryPotter-AppleTV.ipa' }

$base = if ($env:LOCALAPPDATA) { Join-Path $env:LOCALAPPDATA 'HPEngine' } else { $null }
function Get-Noted([string]$name) {   # cesta, kterou si HPEngine zapsal do textového souboru
    if (-not $base) { return }
    $f = Join-Path $base $name
    if (Test-Path -LiteralPath $f) { (Get-Content -LiteralPath $f -Raw -Encoding UTF8).Trim() }
}
function Get-Sub([string]$dir, [string]$name) {
    Get-ChildItem -LiteralPath $dir -Directory -Force | Where-Object { $_.Name -ieq $name } | Select-Object -First 1
}
function Test-Game([string]$dir) {
    $dir -and (Test-Path -LiteralPath $dir -PathType Container) -and (Get-Sub $dir 'System') -and (Get-Sub $dir 'Maps')
}
function Find-Game([string]$given, [string[]]$places) {
    if ($given) {
        if (-not (Test-Game $given)) { throw "Ve složce $given nejsou podsložky System a Maps, to není nainstalovaná hra." }
        return (Resolve-Path -LiteralPath $given).Path
    }
    foreach ($p in $places) { if (Test-Game $p) { return (Resolve-Path -LiteralPath $p).Path } }
}
function Join-Base([string]$rel) { if ($base) { Join-Path $base $rel } }

try {
    if (-not (Test-Path -LiteralPath $Ipa)) { throw "Chybí soubor $Ipa." }
    $games = [ordered]@{
        HP1 = Find-Game $HP1 @((Get-Noted 'hp1-dir.txt'), (Join-Base 'game'))
        HP2 = Find-Game $HP2 @((Get-Noted 'hp2-root.txt'), (Get-Noted 'hp2-dir.txt'), (Join-Base 'HP2Data\game'))
        HP3 = Find-Game $HP3 @((Get-Noted 'hp3-root.txt'), (Get-Noted 'hp3-dir.txt'), (Join-Base 'HP3Data\game'))
    }
    $titles = @{ HP1 = 'Kámen mudrců'; HP2 = 'Tajemná komnata'; HP3 = 'Vězeň z Azkabanu' }
    if (-not ($games.Values | Where-Object { $_ })) { throw 'Nenašel jsem žádnou hru. Nainstaluj ji nejdřív v HPEngine pro Windows.' }

    $tmp = "$Out.tmp"
    if (Test-Path -LiteralPath $tmp) { Remove-Item -LiteralPath $tmp -Force }
    $level = [IO.Compression.CompressionLevel]::Fastest
    $src = [IO.Compression.ZipFile]::OpenRead($Ipa)
    $dst = [IO.Compression.ZipFile]::Open($tmp, [IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($e in $src.Entries) {
            $n = $dst.CreateEntry($e.FullName, $level)
            $n.ExternalAttributes = $e.ExternalAttributes
            $n.LastWriteTime = $e.LastWriteTime
            if ($e.FullName.EndsWith('/')) { continue }
            $i = $e.Open(); $o = $n.Open()
            try { $i.CopyTo($o) } finally { $o.Dispose(); $i.Dispose() }
        }
        foreach ($g in $games.Keys) {
            $root = $games[$g]
            if (-not $root) { Write-Host ("  {0,-18} není nainstalovaná, vynechávám" -f $titles[$g]); continue }
            $files = @(Get-ChildItem -LiteralPath $root -File -Recurse -Force | Where-Object {
                $rel = $_.FullName.Substring($root.TrimEnd('\', '/').Length + 1)
                ($rel -split '[\\/]')[0] -notin @('HPEngineData', 'HPEngine', 'Mods') -and $_.Name -notin @('.hp1-installed', '.hp1-installing')
            })
            $mb = [math]::Round((($files | Measure-Object Length -Sum).Sum) / 1MB)
            Write-Host ("  {0,-18} {1} souborů, {2} MB  ({3})" -f $titles[$g], $files.Count, $mb, $root)
            foreach ($f in $files) {
                $parts = $f.FullName.Substring($root.TrimEnd('\', '/').Length + 1) -split '[\\/]'
                # Engine otevírá System a Maps přesně s tímhle psaním a Apple TV velikost písmen rozlišuje.
                if ($parts.Count -gt 1) { foreach ($d in 'System', 'Maps') { if ($parts[0] -ieq $d) { $parts[0] = $d } } }
                [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($dst, $f.FullName, "Payload/HPEngine.app/games/$g/" + ($parts -join '/'), $level)
            }
        }
    }
    finally { $dst.Dispose(); $src.Dispose() }
    Move-Item -LiteralPath $tmp -Destination $Out -Force
    Write-Host "`nHotovo: $Out ($([math]::Round((Get-Item -LiteralPath $Out).Length / 1MB)) MB)"
    Write-Host 'Soubor obsahuje tvoje hry, nikam ho neposílej. Teď ho přetáhni do Sideloadly.'
}
catch {
    Write-Host "`nNepovedlo se: $($_.Exception.Message)" -ForegroundColor Red
    exit 1
}
