<#
.SYNOPSIS
  Orchestrateur de tests du repo PVZ-Modding et miroir local de la CI (.github/workflows).
  Chaque porte de la CI se rejoue ici avec la meme commande ; recapitulatif unifie.

.DESCRIPTION
  Sans aucun flag : suites RAPIDES sans service externe (unitaires back + front avec
  coverage, lint guillemets, contrats). Les suites lourdes s'activent via flags.
  Par defaut une suite dont l'outillage manque est SKIP ; -Strict (implicite avec -Ci)
  transforme tout SKIP en echec, comme la CI.

  Correspondance avec la CI (ci.yml) :
    _quality      -Lint -Contracts -Workflows
    _tests        -Unit -CoverageThreshold 85
    _integration  -Integration
    _security     -Security          (CodeQL et dependency-review : GitHub seul)
    _stack        -Stack             (Lighthouse : -Lighthouse, informatif en CI)
  -Ci rejoue les portes bloquantes en mode strict.

  Code de sortie : 0 si aucune suite n'a echoue, 1 sinon.

.PARAMETER All          Toutes les suites (Playwright sur serveur de dev compris).
.PARAMETER Ci           Miroir des portes bloquantes de PR : -Unit -Lint -Contracts -Workflows
                        -Integration -Security -Stack, couverture 85 %, mode strict.
.PARAMETER Unit         Tests unitaires back + front (+ coverage).
.PARAMETER Lint         Lint front (guillemets + ESLint).
.PARAMETER Contracts    Contrats : i18n (8 catalogues, cles, parametres), contraste, sprites,
                        dotenv x compose, tests des scripts de CI.
.PARAMETER Integration  Tests d'integration PostgreSQL reel (Docker) + garde des migrations.
.PARAMETER Stack        E2E Playwright + a11y sur la pile Docker de prod (port 8230) + trivy images.
.PARAMETER Security     gitleaks (historique) + trivy (dependances), images Docker epinglees.
.PARAMETER Workflows    actionlint (+ shellcheck) sur .github/workflows.
.PARAMETER E2e          Parcours e2e Playwright sur serveur de dev (dev server auto).
.PARAMETER A11y         Audit accessibilite axe-core (Playwright, serveur de dev).
.PARAMETER Responsive   Verification multi-viewport (Playwright, serveur de dev).
.PARAMETER Contrast     Audit contraste : tokens + regles CSS (Node) + axe et sondes pixel.
.PARAMETER Lighthouse   Budgets Lighthouse CI.
.PARAMETER Load         Test de charge k6 (smoke) - requiert le back lance.
.PARAMETER CoverageThreshold  Seuil de couverture globale bloquant (%). 0 = informatif ; -Ci = 85.
.PARAMETER Strict       Tout SKIP compte comme un echec.
.PARAMETER Help         Affiche cette aide.

.EXAMPLE
  .\test.ps1                       # unitaires + guillemets + contrats
.EXAMPLE
  .\test.ps1 -Ci                   # rejoue la CI de PR en local
.EXAMPLE
  .\test.ps1 -Integration -Stack   # base reelle + pile Docker
.EXAMPLE
  .\test.ps1 -CoverageThreshold 85 # gate la couverture a 85%
#>
[CmdletBinding()]
param(
  [switch]$All,
  [switch]$Ci,
  [switch]$Unit,
  [switch]$Lint,
  [switch]$Contracts,
  [switch]$Integration,
  [switch]$Stack,
  [switch]$Security,
  [switch]$Workflows,
  [switch]$E2e,
  [switch]$A11y,
  [switch]$Responsive,
  [switch]$Contrast,
  [switch]$Lighthouse,
  [switch]$Load,
  [int]$CoverageThreshold = 0,
  [switch]$Strict,
  [switch]$Help
)

$ErrorActionPreference = 'Continue'
$RepoRoot = $PSScriptRoot
$FrontDir = Join-Path $RepoRoot 'front-pvzf-modding'
$BackTestProj = Join-Path $RepoRoot 'back-pvzf-modding.Tests\back-pvzf-modding.Tests.csproj'
$IntegrationProj = Join-Path $RepoRoot 'back-pvzf-modding.IntegrationTests\back-pvzf-modding.IntegrationTests.csproj'
$CiScripts = Join-Path $RepoRoot 'scripts\ci'
$BackCovDir = Join-Path $RepoRoot '.coverage\back'
$FrontCovDir = Join-Path $FrontDir 'coverage'
$FrontCovFile = Join-Path $FrontCovDir 'cobertura-coverage.xml'
$BackPort = 5050
$ArtifactsRoot = Join-Path $RepoRoot '.test-artifacts'
$StackImages = @('pvzf-modding/api:ci', 'pvzf-modding/web-ssr:ci', 'pvzf-modding/nginx:ci')

if ($Help) {
  Get-Help -Detailed $PSCommandPath
  exit 0
}

# --- Selection des suites -----------------------------------------------------
$anyExplicit = $Unit -or $Lint -or $Contracts -or $Integration -or $Stack -or $Security -or $Workflows `
  -or $E2e -or $A11y -or $Responsive -or $Contrast -or $Lighthouse -or $Load
$default = (-not $All) -and (-not $Ci) -and (-not $anyExplicit)

$runUnit        = $All -or $Ci -or $Unit -or $default
$runLint        = $All -or $Ci -or $Lint -or $default
$runContracts   = $All -or $Ci -or $Contracts -or $default
$runIntegration = $All -or $Ci -or $Integration
$runStack       = $All -or $Ci -or $Stack
$runSecurity    = $All -or $Ci -or $Security
$runWorkflows   = $All -or $Ci -or $Workflows
$runE2e         = $All -or $E2e
$runA11y        = $All -or $A11y
$runResponsive  = $All -or $Responsive
$runContrast    = $All -or $Contrast
$runLighthouse  = $All -or $Lighthouse
$runLoad        = $All -or $Load

# ESLint : bloquant en CI, donc des que le lint est demande explicitement.
$eslintWanted = $All -or $Ci -or $Lint
if ($Ci) {
  $Strict = $true
  if ($CoverageThreshold -le 0) { $CoverageThreshold = 85 }
}

# --- Outillage disponible -----------------------------------------------------
$hasDotnet = [bool](Get-Command dotnet -ErrorAction SilentlyContinue)
$hasNpm    = [bool](Get-Command npm -ErrorAction SilentlyContinue)
$hasNode   = [bool](Get-Command node -ErrorAction SilentlyContinue)
$hasK6     = [bool](Get-Command k6 -ErrorAction SilentlyContinue)
$hasDocker = $false
if (Get-Command docker -ErrorAction SilentlyContinue) {
  & docker info --format '{{.ServerVersion}}' 2>$null | Out-Null
  $hasDocker = ($LASTEXITCODE -eq 0)
}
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

# Premier prerequis manquant, ou '' si tout est la.
function Get-SkipReason([string[]]$Needs) {
  foreach ($need in $Needs) {
    switch ($need) {
      'dotnet'     { if (-not $hasDotnet) { return 'dotnet introuvable' } }
      'node'       { if (-not $hasNode) { return 'node introuvable' } }
      'npm'        { if (-not $hasNpm) { return 'npm introuvable' } elseif (-not $frontNodeModules) { return 'node_modules absent (npm ci)' } }
      'docker'     { if (-not $hasDocker) { return 'Docker indisponible (daemon arrete ?)' } }
      'playwright' { if (-not $hasPlaywright) { return 'Playwright absent (npm ci + npx playwright install chromium)' } }
      'eslint'     { if (-not $hasEslint) { return 'eslint absent (npm ci)' } }
      'lhci'       { if (-not $hasLhci) { return 'lhci absent (npm ci)' } }
    }
  }
  return ''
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
# $SkipReason non vide => SKIP immediat (FAIL en -Strict). -ArchivePlaywright : apres
# execution (PASS ou FAIL), deplace les artefacts Playwright vers .test-artifacts/<suite>/.
function Invoke-Suite([string]$Name, [string]$SkipReason, [scriptblock]$Action, [switch]$ArchivePlaywright) {
  Write-Host ''
  if ($SkipReason) {
    if ($Strict) {
      Write-Host ("[{0}] FAIL (strict) - {1}" -f $Name, $SkipReason) -ForegroundColor Red
      Add-Result $Name 'FAIL' 0 "strict : $SkipReason"
    } else {
      Write-Host ("[{0}] SKIP - {1}" -f $Name, $SkipReason) -ForegroundColor DarkYellow
      Add-Result $Name 'SKIP' 0 $SkipReason
    }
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

# Scripts Node de la CI (scripts/ci/*.mjs) : meme commande qu'en CI.
function Invoke-CiScript([string]$Script, [string[]]$Arguments = @()) {
  Push-Location $RepoRoot
  try { & node (Join-Path $CiScripts $Script) @Arguments | Out-Host; return ($LASTEXITCODE -eq 0) }
  finally { Pop-Location }
}

$mode = if ($Ci) { ' (miroir CI, strict)' } elseif ($Strict) { ' (strict)' } else { '' }
Write-Host '=========================================================================' -ForegroundColor Cyan
Write-Host (' PVZ-Modding - orchestrateur de tests{0}' -f $mode) -ForegroundColor Cyan
Write-Host '=========================================================================' -ForegroundColor Cyan

# Purge des artefacts Playwright du run precedent (uniquement si une suite
# Playwright va tourner, pour ne pas effacer les archives d'un run anterieur
# lors d'un run unitaires/lint seul).
if (($runE2e -or $runA11y -or $runResponsive -or $runContrast -or $runStack) -and (Test-Path $ArtifactsRoot)) {
  Remove-Item -Recurse -Force $ArtifactsRoot
}

# --- Lint front (CI : _quality / contracts) -----------------------------------
if ($runLint) {
  Invoke-Suite 'lint:quotes' (Get-SkipReason @('npm')) { return (Invoke-Npm 'lint:quotes') }
  if ($eslintWanted) {
    Invoke-Suite 'lint:eslint' (Get-SkipReason @('npm', 'eslint')) { return (Invoke-Npm 'lint:eslint') }
  }
}

# --- Contrats (CI : _quality / contracts) -------------------------------------
if ($runContracts) {
  Invoke-Suite 'contract:i18n' (Get-SkipReason @('npm')) { return (Invoke-Npm 'check:i18n') }
  Invoke-Suite 'contract:contrast' (Get-SkipReason @('npm')) { return (Invoke-Npm 'audit:contrast') }
  Invoke-Suite 'contract:sprites' (Get-SkipReason @('npm')) { return (Invoke-Npm 'check:sprites') }
  Invoke-Suite 'contract:dotenv' (Get-SkipReason @('node')) { return (Invoke-CiScript 'env-contract.mjs') }
  Invoke-Suite 'contract:ci-scripts' (Get-SkipReason @('node')) {
    Push-Location $RepoRoot
    try { & node --test 'scripts/ci/*.test.mjs' | Out-Host; return ($LASTEXITCODE -eq 0) }
    finally { Pop-Location }
  }
}

# --- Workflows (CI : _quality / actionlint) -----------------------------------
if ($runWorkflows) {
  Invoke-Suite 'workflows' (Get-SkipReason @('node', 'docker')) { return (Invoke-CiScript 'scan.mjs' @('actionlint')) }
}

# --- Unitaires back + front (CI : _tests) -------------------------------------
if ($runUnit) {
  $skip = Get-SkipReason @('dotnet')
  if (-not $skip -and -not (Test-Path $BackTestProj)) { $skip = 'projet de test .NET absent' }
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

  $skipF = Get-SkipReason @('npm')
  Invoke-Suite 'unit:front' $skipF {
    if (Test-Path $FrontCovDir) { Remove-Item -Recurse -Force $FrontCovDir }
    return (Invoke-Npm 'test:ci')
  }
  if (-not $skipF) { $unitRan = $true }
}

# --- Integration PostgreSQL + migrations (CI : _integration) ------------------
if ($runIntegration) {
  Invoke-Suite 'integration' (Get-SkipReason @('dotnet', 'node', 'docker')) {
    # Baseline = derniere migration de la release en production (origin/main, sinon main).
    $baseline = ''
    foreach ($ref in @('origin/main', 'main')) {
      $baseline = (& node (Join-Path $CiScripts 'baseline-migration.mjs') $ref 2>$null | Select-Object -First 1)
      if ($baseline) { break }
    }
    $env:PVZF_IT_BASELINE_MIGRATION = $baseline
    $shown = if ($baseline) { $baseline } else { '(avant-derniere migration)' }
    Write-Host ("  baseline de migration : {0}" -f $shown) -ForegroundColor DarkGray
    try {
      & dotnet test $IntegrationProj -c Release --logger 'console;verbosity=minimal' | Out-Host
      return ($LASTEXITCODE -eq 0)
    } finally {
      Remove-Item Env:\PVZF_IT_BASELINE_MIGRATION -ErrorAction SilentlyContinue
    }
  }
}

# --- Securite (CI : _security, hors CodeQL / dependency-review) ---------------
if ($runSecurity) {
  Invoke-Suite 'security:secrets' (Get-SkipReason @('node', 'docker')) { return (Invoke-CiScript 'scan.mjs' @('secrets')) }
  Invoke-Suite 'security:deps' (Get-SkipReason @('dotnet', 'node', 'docker')) { return (Invoke-CiScript 'scan.mjs' @('deps')) }
}

# --- Pile Docker + Playwright + trivy images (CI : _stack) --------------------
if ($runStack) {
  Invoke-Suite 'stack:e2e' (Get-SkipReason @('node', 'docker', 'playwright')) {
    # Images pvzf-modding/*:ci construites, testees (port 8230), scannees, puis supprimees.
    try {
      $ok = Invoke-CiScript 'stack-e2e.mjs' @('--build')
      $scanned = Invoke-CiScript 'scan.mjs' (@('images') + $StackImages)
      return ($ok -and $scanned)
    } finally {
      & docker image rm @StackImages 2>$null | Out-Null
    }
  }
}

# --- Playwright sur serveur de dev (hors CI : diagnostic rapide) --------------
if ($runE2e) {
  Invoke-Suite 'e2e' (Get-SkipReason @('playwright')) { return (Invoke-Npm 'e2e') } -ArchivePlaywright
}
if ($runA11y) {
  Invoke-Suite 'a11y' (Get-SkipReason @('playwright')) { return (Invoke-Npm 'test:a11y') } -ArchivePlaywright
}
if ($runResponsive) {
  Invoke-Suite 'responsive' (Get-SkipReason @('playwright')) { return (Invoke-Npm 'test:responsive') } -ArchivePlaywright
}
if ($runContrast) {
  if (-not $runContracts) {
    Invoke-Suite 'contrast:tokens' (Get-SkipReason @('npm')) { return (Invoke-Npm 'audit:contrast') }
  }
  Invoke-Suite 'contrast:axe' (Get-SkipReason @('playwright')) { return (Invoke-Npm 'test:contrast') } -ArchivePlaywright
}

# --- Lighthouse (CI : _stack / lighthouse) ------------------------------------
if ($runLighthouse) {
  Invoke-Suite 'lighthouse' (Get-SkipReason @('lhci')) { return (Invoke-Npm 'test:lighthouse') }
}

# --- Charge k6 (hors CI) ------------------------------------------------------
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
  '{0,-20} {1,-7} {2,9}   {3}' -f 'Suite', 'Statut', 'Duree(s)', 'Detail' | Write-Host
  '{0,-20} {1,-7} {2,9}   {3}' -f ('-'*18), ('-'*6), ('-'*8), ('-'*20) | Write-Host
  foreach ($r in $results) {
    $color = switch ($r.Status) { 'PASS' { 'Green' } 'FAIL' { 'Red' } default { 'DarkYellow' } }
    '{0,-20} {1,-7} {2,9}   {3}' -f $r.Name, $r.Status, $r.Seconds, $r.Detail | Write-Host -ForegroundColor $color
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
