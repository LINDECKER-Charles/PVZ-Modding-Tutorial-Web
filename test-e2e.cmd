@echo off
REM ============================================================================
REM  test-e2e.cmd - Executable de la feature 12 (a11y / E2E / Lighthouse).
REM  Delegue a test-e2e.ps1, qui lance via test.ps1 les suites e2e (Playwright,
REM  smoke + parcours critiques), a11y (axe-core) et budgets Lighthouse CI.
REM
REM  Le dev server (port 4200) est demarre automatiquement. Backend optionnel
REM  sur :5050 (parcours dependants marques SKIP sinon). Variables optionnelles :
REM    PVZF_E2E_EMAIL / PVZF_E2E_PASSWORD  compte de test pre-verifie
REM    PVZF_E2E_API                        surcharge de l'URL de l'API
REM
REM  Exemples :
REM    test-e2e
REM    test-e2e -Full     (+ responsive + contraste)
REM    test-e2e -Help
REM ============================================================================
setlocal
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0test-e2e.ps1" %*
exit /b %ERRORLEVEL%
