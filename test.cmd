@echo off
REM ============================================================================
REM  test.cmd - Point d'entree des tests du repo. Delegue a test.ps1, qui
REM  orchestre toutes les suites et sert de miroir local de la CI : chaque
REM  porte de .github/workflows se rejoue avec la meme commande.
REM
REM  Sans argument : unitaires (back + front, coverage) + guillemets + contrats.
REM  Exemples :
REM    test -Ci                  rejoue la CI de PR (strict, coverage 85 %)
REM    test -Integration         PostgreSQL reel + garde des migrations
REM    test -Stack               pile Docker + Playwright/a11y (port 8230)
REM    test -Security -Workflows gitleaks, trivy, actionlint
REM    test -Help
REM ============================================================================
setlocal
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0test.ps1" %*
exit /b %ERRORLEVEL%
