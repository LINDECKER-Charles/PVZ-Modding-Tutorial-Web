<#
.SYNOPSIS
  Executable dedie a la feature 12 (accessibilite / E2E / Lighthouse). Wrapper
  mince qui delegue a test.ps1 avec les suites navigateur correspondantes.

.DESCRIPTION
  Lance les trois suites couvrant la feature 12 :
    - e2e        : parcours Playwright (smoke + parcours critiques journeys.spec.ts).
    - a11y       : audit accessibilite axe-core WCAG 2.1 A/AA sur les pages cles.
    - lighthouse : budgets Lighthouse CI (perf warn >= 0.90 ; a11y/best-practices
                   error >= 0.90 ; SEO error >= 0.95) sur accueil, about, forum, tuto.

  Le dev server Angular (port 4200) est lance automatiquement par Playwright
  (webServer) et Lighthouse CI (startServerCommand) : rien a demarrer cote front.

  Backend optionnel : les parcours qui exigent l'API (localhost:5050) sont
  marques SKIP si elle n'est pas joignable (jamais un echec). Pour les parcours
  authentifies, fournir un compte pre-verifie via les variables d'environnement :
    PVZF_E2E_EMAIL / PVZF_E2E_PASSWORD   identifiants du compte de test
    PVZF_E2E_API                         surcharge de l'URL de l'API (defaut :5050)

  Defaut Development : si PVZF_E2E_EMAIL / PVZF_E2E_PASSWORD sont absents et que
  le back repond sur localhost:5050, le wrapper pose les identifiants du compte
  E2E seede au demarrage du back en Development (e2e@local.test, cf.
  appsettings.Development.json / DevelopmentSeeder). Toute valeur deja presente
  dans l'environnement est prioritaire.

  Code de sortie : celui de test.ps1 (0 si aucune suite en echec, 1 sinon ;
  les SKIP ne font pas echouer).

.PARAMETER Full  Ajoute les suites responsive et contraste (toutes les suites navigateur).
.PARAMETER Help  Affiche cette aide.

.EXAMPLE
  .\test-e2e.ps1            # e2e + a11y + lighthouse
.EXAMPLE
  .\test-e2e.ps1 -Full      # + responsive + contraste
.EXAMPLE
  $env:PVZF_E2E_EMAIL = 'qa@example.org'; $env:PVZF_E2E_PASSWORD = '...'
  .\test-e2e.ps1            # active les parcours authentifies
#>
[CmdletBinding()]
param(
  [switch]$Full,
  [switch]$Help
)

if ($Help) {
  Get-Help -Detailed $PSCommandPath
  exit 0
}

# Identifiants par defaut du compte E2E seede par le back en Development
# (DevelopmentSeeder / appsettings.Development.json). Poses uniquement si rien
# n'est fourni par l'environnement ET que l'API repond sur :5050 — sinon les
# parcours authentifies restent SKIP, comme avant.
if (-not $env:PVZF_E2E_EMAIL -and -not $env:PVZF_E2E_PASSWORD) {
  $backUp = $false
  try {
    $client = New-Object System.Net.Sockets.TcpClient
    $iar = $client.BeginConnect('localhost', 5050, $null, $null)
    if ($iar.AsyncWaitHandle.WaitOne(800) -and $client.Connected) { $client.EndConnect($iar); $backUp = $true }
    $client.Close()
  } catch { $backUp = $false }

  if ($backUp) {
    $env:PVZF_E2E_EMAIL = 'e2e@local.test'
    $env:PVZF_E2E_PASSWORD = 'E2e!Local-Passw0rd'
    Write-Host 'Back joignable sur :5050 - compte E2E seede par defaut (e2e@local.test). Override possible via PVZF_E2E_EMAIL / PVZF_E2E_PASSWORD.' -ForegroundColor DarkCyan
  }
}

& (Join-Path $PSScriptRoot 'test.ps1') -E2e -A11y -Lighthouse -Responsive:$Full -Contrast:$Full
exit $LASTEXITCODE
