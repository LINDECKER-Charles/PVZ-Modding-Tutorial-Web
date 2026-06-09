@echo off
REM ============================================================================
REM  test.cmd - Point d'entree des tests du repo. Delegue a test.ps1, qui
REM  orchestre toutes les suites (back .NET, front Angular, lint, e2e/a11y/
REM  responsive/contraste Playwright, Lighthouse, charge k6) et affiche un
REM  recapitulatif unifie dans le terminal.
REM
REM  Sans argument : tests unitaires (back + front, avec coverage) + lint.
REM  Suites lourdes via flags PowerShell, ex. :
REM    test -All
REM    test -E2e -A11y
REM    test -Load
REM    test -CoverageThreshold 85
REM    test -Help
REM ============================================================================
setlocal
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0test.ps1" %*
exit /b %ERRORLEVEL%
