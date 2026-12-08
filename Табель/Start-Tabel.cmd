@echo off
setlocal DisableDelayedExpansion
pushd "%~dp0"
docker compose version >nul 2>&1
if errorlevel 1 goto no_compose
docker info >nul 2>&1
if errorlevel 1 goto no_engine
docker compose up --build --wait --wait-timeout 120
if errorlevel 1 goto failed
echo Tabel: http://127.0.0.1:8087/
echo Login: admin / Tabel-local-admin-2026!
echo Employee: anna / Tabel-local-team-2026!
start "" "http://127.0.0.1:8087/"
popd
pause
exit /b 0

:no_compose
echo Install Docker Desktop with Docker Compose and run this file again.
goto failed

:no_engine
echo Start Docker Desktop and run this file again.

:failed
popd
pause
exit /b 1
