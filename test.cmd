@echo off
REM ============================================================================
REM  test.cmd - Lance toutes les suites de tests du repo (back .NET + front
REM  Angular) avec coverage, puis affiche un resume unifie.
REM  Idempotent : nettoie les artefacts de coverage avant chaque run.
REM  Code de sortie non nul si une suite echoue.
REM ============================================================================
setlocal EnableExtensions
pushd "%~dp0"

set "FAIL=0"
set "BACK_TEST_PROJ=back-pvzf-modding.Tests\back-pvzf-modding.Tests.csproj"
set "BACK_COV_DIR=.coverage\back"
set "FRONT_DIR=front-pvzf-modding"
set "FRONT_COV_DIR=%FRONT_DIR%\coverage"
set "FRONT_COV_FILE=%FRONT_COV_DIR%\cobertura-coverage.xml"

REM ---------------------------------------------------------------------------
REM  Backend - dotnet test + coverlet (build Release : evite le lock bin\Debug)
REM ---------------------------------------------------------------------------
if exist "%BACK_TEST_PROJ%" (
  echo.
  echo [BACK]  dotnet test --collect "XPlat Code Coverage" ...
  if exist "%BACK_COV_DIR%" rmdir /s /q "%BACK_COV_DIR%"
  dotnet test "%BACK_TEST_PROJ%" -c Release --collect:"XPlat Code Coverage" --results-directory "%BACK_COV_DIR%" --verbosity quiet
  if errorlevel 1 (
    echo [BACK]  ECHEC des tests backend.
    set "FAIL=1"
  )
) else (
  echo [BACK]  Aucun projet de test .NET detecte - ignore.
)

REM ---------------------------------------------------------------------------
REM  Frontend - ng test headless + coverage (reporter cobertura via karma.conf)
REM ---------------------------------------------------------------------------
if exist "%FRONT_DIR%\package.json" (
  echo.
  echo [FRONT] ng test --code-coverage --browsers=ChromeHeadless ...
  if exist "%FRONT_COV_DIR%" rmdir /s /q "%FRONT_COV_DIR%"
  pushd "%FRONT_DIR%"
  call npx ng test --watch=false --code-coverage --browsers=ChromeHeadless
  if errorlevel 1 (
    echo [FRONT] ECHEC des tests frontend.
    set "FAIL=1"
  )
  popd
) else (
  echo [FRONT] Aucun package.json detecte - ignore.
)

REM ---------------------------------------------------------------------------
REM  Resume unifie de coverage
REM ---------------------------------------------------------------------------
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0coverage-summary.ps1" -BackCovDir "%~dp0%BACK_COV_DIR%" -FrontCovFile "%~dp0%FRONT_COV_FILE%"

popd
endlocal & exit /b %FAIL%
