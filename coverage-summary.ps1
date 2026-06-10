<#
.SYNOPSIS
  Consolide les rapports de coverage Cobertura (back .NET / front Angular) en un
  résumé unifié affiché dans le terminal. Appelé par test.cmd.
.NOTES
  Métrique : line-rate = lines-covered / lines-valid (attributs présents sur la
  racine <coverage> aussi bien chez coverlet que chez istanbul/karma).
#>
[CmdletBinding()]
param(
  [string]$BackCovDir,
  [string]$FrontCovFile,
  # Seuil bloquant optionnel (en %). 0 = informatif (aucun échec). >0 = exit 1 si
  # la couverture globale (lignes) est sous le seuil. Aligné sur l'objectif 85%.
  [double]$FailUnder = 0
)

$ErrorActionPreference = 'Stop'

function Read-Cobertura {
  param([string]$Path, [string]$Label)
  if ([string]::IsNullOrWhiteSpace($Path) -or -not (Test-Path -LiteralPath $Path)) { return $null }
  try {
    [xml]$xml = Get-Content -LiteralPath $Path -Raw
  } catch {
    Write-Warning "[$Label] cobertura illisible : $Path"
    return $null
  }
  $root = $xml.coverage
  if ($null -eq $root) { return $null }
  $covered = [double]($root.'lines-covered')
  $valid   = [double]($root.'lines-valid')
  if ($valid -le 0) { return $null }
  [pscustomobject]@{
    Module  = $Label
    Covered = [int]$covered
    Valid   = [int]$valid
    Rate    = $covered / $valid
  }
}

# --- Localisation des fichiers cobertura -------------------------------------
$rows = New-Object System.Collections.Generic.List[object]

# Back : coverlet écrit coverage.cobertura.xml dans un sous-dossier GUID.
if ($BackCovDir -and (Test-Path -LiteralPath $BackCovDir)) {
  $backFile = Get-ChildItem -Path $BackCovDir -Recurse -Filter 'coverage.cobertura.xml' -ErrorAction SilentlyContinue |
              Sort-Object LastWriteTime -Descending | Select-Object -First 1
  if ($backFile) {
    $r = Read-Cobertura -Path $backFile.FullName -Label 'Back  (.NET)'
    if ($r) { $rows.Add($r) }
  }
}

# Front : reporter cobertura de karma (chemin fixe).
if ($FrontCovFile) {
  $r = Read-Cobertura -Path $FrontCovFile -Label 'Front (Angular)'
  if ($r) { $rows.Add($r) }
}

# --- Rendu --------------------------------------------------------------------
Write-Host ''
Write-Host '============================ COVERAGE SUMMARY ============================'
if ($rows.Count -eq 0) {
  Write-Host '  Aucun rapport de coverage trouvé.' -ForegroundColor Yellow
  Write-Host '========================================================================='
  if ($FailUnder -gt 0) { exit 1 }
  return
}

'{0,-18} {1,8} {2,8} {3,9}' -f 'Module', 'Couv.', 'Total', 'Lignes %' | Write-Host
'{0,-18} {1,8} {2,8} {3,9}' -f ('-'*16), ('-'*8), ('-'*8), ('-'*9) | Write-Host

foreach ($row in $rows) {
  $color = if ($row.Rate -ge 0.8) { 'Green' } elseif ($row.Rate -ge 0.5) { 'Yellow' } else { 'Red' }
  $line = '{0,-18} {1,8} {2,8} {3,9}' -f $row.Module, $row.Covered, $row.Valid, ('{0:P1}' -f $row.Rate)
  Write-Host $line -ForegroundColor $color
}

$totCovered = ($rows | Measure-Object -Property Covered -Sum).Sum
$totValid   = ($rows | Measure-Object -Property Valid   -Sum).Sum
$totRate    = if ($totValid -gt 0) { $totCovered / $totValid } else { 0 }
$totColor   = if ($totRate -ge 0.8) { 'Green' } elseif ($totRate -ge 0.5) { 'Yellow' } else { 'Red' }

'{0,-18} {1,8} {2,8} {3,9}' -f ('-'*16), ('-'*8), ('-'*8), ('-'*9) | Write-Host
$totLine = '{0,-18} {1,8} {2,8} {3,9}' -f 'TOTAL', [int]$totCovered, [int]$totValid, ('{0:P1}' -f $totRate)
Write-Host $totLine -ForegroundColor $totColor
Write-Host '========================================================================='

if ($FailUnder -gt 0) {
  $threshold = $FailUnder / 100.0
  if ($totRate -lt $threshold) {
    Write-Host ('  Couverture globale {0:P1} < seuil {1:P0} — ECHEC.' -f $totRate, $threshold) -ForegroundColor Red
    exit 1
  }
  Write-Host ('  Couverture globale {0:P1} >= seuil {1:P0} — OK.' -f $totRate, $threshold) -ForegroundColor Green
}
