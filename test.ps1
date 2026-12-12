<#
.SYNOPSIS
  Orchestrateur de tests du repo PVZ-Modding. Lance les suites demandees (back .NET,
  front Angular, lint, e2e/a11y/responsive/contraste Playwright, Lighthouse, charge k6)
  et affiche un recapitulatif unifie dans le terminal.

.DESCRIPTION
  Sans aucun flag : lance les suites RAPIDES et sans dependance externe (tests
  unitaires back + front avec coverage, et lint front). Les suites lourdes
  (navigateur, serveur lance, binaire k6) s'activent via flags. Chaque suite dont
  l'outillage est absent est marquee SKIP (jamais une erreur bloquante).

  Code de sortie : 0 si aucune suite n'a echoue, 1 sinon. Les SKIP n'echouent pas.

.PARAMETER All         Lance toutes les suites.
.PARAMETER Unit        Tests unitaires back + front (+ coverage).
.PARAMETER Lint        Lint front (smart-quotes + ESLint).
.PARAMETER E2e         Parcours e2e Playwright (lance le dev server automatiquement).
.PARAMETER A11y        Audit accessibilite axe-core (Playwright).
.PARAMETER Responsive  Verification multi-viewport (Playwright).
.PARAMETER Contrast    Audit contraste : tokens + regles CSS (Node) + axe et sondes pixel clair/sombre.
.PARAMETER Lighthouse  Budgets Lighthouse CI.
.PARAMETER Load        Test de charge k6 (smoke) — requiert le back lance.
.PARAMETER CoverageThreshold  Seuil de couverture globale bloquant (%, ex. 85). 0 = informatif.
.PARAMETER Help        Affiche cette aide.

.EXAMPLE
  .\test.ps1                       # unitaires + lint
.EXAMPLE
  .\test.ps1 -All                  # tout
.EXAMPLE
  .\test.ps1 -E2e -A11y            # seulement e2e + accessibilite
.EXAMPLE
  .\test.ps1 -CoverageThreshold 85 # gate la couverture a 85%
#>
[CmdletBinding()]
param(
  [switch]$All,
  [switch]$Unit,
  [switch]$Lint,
  [switch]$E2e,
  [switch]$A11y,
  [switch]$Responsive,
  [switch]$Contrast,
  [switch]$Lighthouse,
  [switch]$Load,
  [int]$CoverageThreshold = 0,
  [switch]$Help
)

$ErrorActionPreference = 'Continue'
$RepoRoot = $PSScriptRoot
$FrontDir = Join-Path $RepoRoot 'front-pvzf-modding'
$BackTestProj = Join-Path $RepoRoot 'back-pvzf-modding.Tests\back-pvzf-modding.Tests.csproj'
$BackCovDir = Join-Path $RepoRoot '.coverage\back'
$FrontCovDir = Join-Path $FrontDir 'coverage'
$FrontCovFile = Join-Path $FrontCovDir 'cobertura-coverage.xml'
$BackPort = 5050
$ArtifactsRoot = Join-Path $RepoRoot '.test-artifacts'

if ($Help) {
  Get-Help -Detailed $PSCommandPath
  exit 0
}

# --- Selection des suites -----------------------------------------------------
$anyExplicit = $Unit -or $Lint -or $E2e -or $A11y -or $Responsive -or $Contrast -or $Lighthouse -or $Load
$default = (-not $All) -and (-not $anyExplicit)

$runUnit       = $All -or $Unit -or $default
$runLint       = $All -or $Lint -or $default
$runE2e        = $All -or $E2e
$runA11y       = $All -or $A11y
$runResponsive = $All -or $Responsive
$runContrast   = $All -or $Contrast
$runLighthouse = $All -or $Lighthouse
$runLoad       = $All -or $Load

# --- Outillage disponible -----------------------------------------------------
$hasDotnet = [bool](Get-Command dotnet -ErrorAction SilentlyContinue)
$hasNpm    = [bool](Get-Command npm -ErrorAction SilentlyContinue)
$hasK6     = [bool](Get-Command k6 -ErrorAction SilentlyContinue)
$frontNodeModules = Test-Path (Join-Path $FrontDir 'node_modules')
$hasPlaywright = Test-Path (Join-Path $FrontDir 'node_modules\@playwright\test')
$hasEslint     = Test-Path (Join-Path $FrontDir 'node_modules\eslint')
$hasLhci       = Test-Path (Join-Path $FrontDir 'node_modules\@lhci\cli')

function Test-TcpPort([string]$TargetHost, [int]$Port) {
  try {
    $client = New-Object System.Net.Sockets.TcpClient
    $iar = $client.BeginConnect($TargetHost, $Port, $null, $null)
    $ok = $iar.AsyncWaitHandle.WaitOne(800)
    if ($ok -and $client.Connected) { $client.EndConnect($iar); $client.Close(); return $true }
    $client.Close(); return $false
  } catch { return $false }
}

# --- Collecte des resultats ---------------------------------------------------
$results = New-Object System.Collections.Generic.List[object]
$unitRan = $false

function Add-Result([string]$Name, [string]$Status, [double]$Seconds, [string]$Detail = '') {
  $results.Add([pscustomobject]@{ Name = $Name; Status = $Status; Seconds = $Seconds; Detail = $Detail })
}

# Archive les artefacts Playwright (playwright-report + test-results) sous
# .test-artifacts/<suite>/ : l'orchestrateur enchaine plusieurs suites Playwright
# qui ecraseraient sinon mutuellement leurs rapports/traces.
function Save-PlaywrightArtifacts([string]$Suite) {
  $safeName = $Suite -replace '[^A-Za-z0-9_-]', '-'
  $dest = Join-Path $ArtifactsRoot $safeName
  foreach ($dirName in @('playwright-report', 'test-results')) {
    $src = Join-Path $FrontDir $dirName
    if (-not (Test-Path $src)) { continue }
    if (-not (Test-Path $dest)) { New-Item -ItemType Directory -Force -Path $dest | Out-Null }
    $target = Join-Path $dest $dirName
    if (Test-Path $target) { Remove-Item -Recurse -Force $target }
    try {
      Move-Item -Path $src -Destination $target -Force -ErrorAction Stop
    } catch {
      Write-Host ("  (artefacts non archivables : {0})" -f $_.Exception.Message) -ForegroundColor DarkYellow
    }
  }
  if (Test-Path $dest) {
    Write-Host ("  artefacts Playwright -> {0}" -f $dest) -ForegroundColor DarkGray
  }
}

# Execute une suite : $Action doit renvoyer $true (succes) ou $false (echec).
# $SkipReason non vide => SKIP immediat. -ArchivePlaywright : apres execution
# (PASS ou FAIL), deplace les artefacts Playwright vers .test-artifacts/<suite>/.
function Invoke-Suite([string]$Name, [string]$SkipReason, [scriptblock]$Action, [switch]$ArchivePlaywright) {
  Write-Host ''
  if ($SkipReason) {
    Write-Host ("[{0}] SKIP - {1}" -f $Name, $SkipReason) -ForegroundColor DarkYellow
    Add-Result $Name 'SKIP' 0 $SkipReason
    return
  }
  Write-Host ("[{0}] ..." -f $Name) -ForegroundColor Cyan
  $sw = [System.Diagnostics.Stopwatch]::StartNew()
  $ok = $false
  try {
    # Les actions streament la sortie native vers l'hote (Out-Host) et n'emettent
    # qu'un unique booleen de succes. On prend le dernier objet emis par securite.
    $res = & $Action
    $ok = if ($null -eq $res) { $false } else { [bool](@($res)[-1]) }
  } catch { Write-Host $_.Exception.Message -ForegroundColor Red; $ok = $false }
  $sw.Stop()
  if ($ArchivePlaywright) { Save-PlaywrightArtifacts $Name }
  $secs = [math]::Round($sw.Elapsed.TotalSeconds, 1)
  if ($ok) {
    Write-Host ("[{0}] PASS ({1}s)" -f $Name, $secs) -ForegroundColor Green
    Add-Result $Name 'PASS' $secs
  } else {
    Write-Host ("[{0}] FAIL ({1}s)" -f $Name, $secs) -ForegroundColor Red
    Add-Result $Name 'FAIL' $secs
  }
}

function Invoke-Npm([string]$Script) {
  Push-Location $FrontDir
  try { & npm run $Script | Out-Host; return ($LASTEXITCODE -eq 0) }
  finally { Pop-Location }
}

Write-Host '=========================================================================' -ForegroundColor Cyan
Write-Host ' PVZ-Modding - orchestrateur de tests' -ForegroundColor Cyan
Write-Host '=========================================================================' -ForegroundColor Cyan

# Purge des artefacts Playwright du run precedent (uniquement si une suite
# Playwright va tourner, pour ne pas effacer les archives d'un run anterieur
# lors d'un run unitaires/lint seul).
if (($runE2e -or $runA11y -or $runResponsive -or $runContrast) -and (Test-Path $ArtifactsRoot)) {
  Remove-Item -Recurse -Force $ArtifactsRoot
}

# --- BACK : tests unitaires + coverage ---------------------------------------
if ($runUnit) {
  $skip = if (-not $hasDotnet) { 'dotnet introuvable' } elseif (-not (Test-Path $BackTestProj)) { 'projet de test .NET absent' } else { '' }
  Invoke-Suite 'unit:back' $skip {
    if (Test-Path $BackCovDir) { Remove-Item -Recurse -Force $BackCovDir }
    # NB: passer les arguments via un tableau pour que PowerShell quote correctement
    # "XPlat Code Coverage" (sinon l'espace casse l'arg natif et la coverage est perdue).
    $runSettings = Join-Path $RepoRoot 'coverlet.runsettings'
    $dotnetArgs = @('test', $BackTestProj, '-c', 'Release',
      '--collect:XPlat Code Coverage', '--settings', $runSettings,
      '--results-directory', $BackCovDir, '--verbosity', 'quiet')
    & dotnet @dotnetArgs | Out-Host
    return ($LASTEXITCODE -eq 0)
  }
  if (-not $skip) { $unitRan = $true }

  # --- FRONT : tests unitaires + coverage ---
  $skipF = if (-not $hasNpm) { 'npm introuvable' } elseif (-not $frontNodeModules) { 'node_modules absent (npm install)' } else { '' }
  Invoke-Suite 'unit:front' $skipF {
    if (Test-Path $FrontCovDir) { Remove-Item -Recurse -Force $FrontCovDir }
    Push-Location $FrontDir
    try { & npx ng test --watch=false --code-coverage --browsers=ChromeHeadless | Out-Host; return ($LASTEXITCODE -eq 0) }
    finally { Pop-Location }
  }
  if (-not $skipF) { $unitRan = $true }
}

# --- LINT front ---------------------------------------------------------------
if ($runLint) {
  $skip = if (-not $hasNpm) { 'npm introuvable' } elseif (-not $frontNodeModules) { 'node_modules absent (npm install)' } else { '' }
  # ESLint n'est lance qu'en mode explicite (-Lint / -All) pour ne pas polluer le
  # run par defaut avec la dette de lint pre-existante. Le run par defaut se limite
  # au check rapide smart-quotes (deja vert).
  $eslintWanted = $All -or $Lint
  Invoke-Suite 'lint:front' $skip {
    $q = Invoke-Npm 'lint:quotes'
    $e = $true
    if ($eslintWanted) {
      if ($hasEslint) { $e = Invoke-Npm 'lint:eslint' } else { Write-Host '  (eslint non installe - npm install)' -ForegroundColor DarkYellow }
    }
    return ($q -and $e)
  }
}

# --- E2E Playwright -----------------------------------------------------------
if ($runE2e) {
  $skip = if (-not $hasPlaywright) { 'Playwright absent (npm install + npx playwright install)' } else { '' }
  Invoke-Suite 'e2e' $skip { return (Invoke-Npm 'e2e') } -ArchivePlaywright
}

# --- A11y axe-core ------------------------------------------------------------
if ($runA11y) {
  $skip = if (-not $hasPlaywright) { 'Playwright absent (npm install + npx playwright install)' } else { '' }
  Invoke-Suite 'a11y' $skip { return (Invoke-Npm 'test:a11y') } -ArchivePlaywright
}

# --- Responsive ---------------------------------------------------------------
if ($runResponsive) {
  $skip = if (-not $hasPlaywright) { 'Playwright absent (npm install + npx playwright install)' } else { '' }
  Invoke-Suite 'responsive' $skip { return (Invoke-Npm 'test:responsive') } -ArchivePlaywright
}

# --- Contraste : audit tokens (Node) + axe color-contrast (Playwright) --------
if ($runContrast) {
  $skipTok = if (-not $hasNpm) { 'npm introuvable' } elseif (-not $frontNodeModules) { 'node_modules absent (npm install)' } else { '' }
  Invoke-Suite 'contrast:tokens' $skipTok { return (Invoke-Npm 'audit:contrast') }
  $skipPw = if (-not $hasPlaywright) { 'Playwright absent (npm install + npx playwright install)' } else { '' }
  Invoke-Suite 'contrast:axe' $skipPw { return (Invoke-Npm 'test:contrast') } -ArchivePlaywright
}

# --- Lighthouse ---------------------------------------------------------------
if ($runLighthouse) {
  $skip = if (-not $hasLhci) { 'lhci absent (npm install)' } else { '' }
  Invoke-Suite 'lighthouse' $skip { return (Invoke-Npm 'test:lighthouse') }
}

# --- Charge k6 ----------------------------------------------------------------
if ($runLoad) {
  $skip = ''
  if (-not $hasK6) { $skip = 'k6 introuvable (https://k6.io)' }
  elseif (-not (Test-TcpPort 'localhost' $BackPort)) { $skip = "back non joignable sur localhost:$BackPort (lancer l'API)" }
  Invoke-Suite 'load:k6' $skip {
    & k6 run (Join-Path $RepoRoot 'load-tests\smoke.js') | Out-Host
    return ($LASTEXITCODE -eq 0)
  }
}

# --- Recapitulatif unifie -----------------------------------------------------
Write-Host ''
Write-Host '============================== RECAP TESTS ==============================' -ForegroundColor Cyan
if ($results.Count -eq 0) {
  Write-Host '  Aucune suite executee.' -ForegroundColor Yellow
} else {
  '{0,-18} {1,-7} {2,9}   {3}' -f 'Suite', 'Statut', 'Duree(s)', 'Detail' | Write-Host
  '{0,-18} {1,-7} {2,9}   {3}' -f ('-'*16), ('-'*6), ('-'*8), ('-'*20) | Write-Host
  foreach ($r in $results) {
    $color = switch ($r.Status) { 'PASS' { 'Green' } 'FAIL' { 'Red' } default { 'DarkYellow' } }
    '{0,-18} {1,-7} {2,9}   {3}' -f $r.Name, $r.Status, $r.Seconds, $r.Detail | Write-Host -ForegroundColor $color
  }
}
Write-Host '=========================================================================' -ForegroundColor Cyan

# --- Coverage (si suites unitaires executees) --------------------------------
# Le gate de couverture n'est bloquant que si un seuil est demande (>0). Sinon le
# resume est purement informatif (et on n'herite pas d'un code de sortie parasite).
$covExit = 0
if ($unitRan) {
  $global:LASTEXITCODE = 0
  & (Join-Path $RepoRoot 'coverage-summary.ps1') -BackCovDir $BackCovDir -FrontCovFile $FrontCovFile -FailUnder $CoverageThreshold
  if ($CoverageThreshold -gt 0) { $covExit = $LASTEXITCODE }
}

# --- Code de sortie -----------------------------------------------------------
$failCount = @($results | Where-Object { $_.Status -eq 'FAIL' }).Count
$passCount = @($results | Where-Object { $_.Status -eq 'PASS' }).Count
$skipCount = @($results | Where-Object { $_.Status -eq 'SKIP' }).Count
Write-Host ''
Write-Host ("  {0} PASS  /  {1} FAIL  /  {2} SKIP" -f $passCount, $failCount, $skipCount) -ForegroundColor $(if ($failCount -gt 0) { 'Red' } else { 'Green' })

if ($failCount -gt 0 -or $covExit -ne 0) { exit 1 } else { exit 0 }
