$ErrorActionPreference = 'Stop'

# Используем путь скрипта, чтобы запуск работал из любого текущего каталога.
$webPath = Join-Path $PSScriptRoot 'web'
$projectPath = Join-Path $PSScriptRoot 'src/TimeTracker.Api/TimeTracker.Api.csproj'
$npmCommand = if ($env:OS -eq 'Windows_NT') { 'npm.cmd' } else { 'npm' }

Push-Location $webPath
try {
    & $npmCommand ci
    if ($LASTEXITCODE -ne 0) { throw 'Не удалось установить зависимости Vue.' }

    & $npmCommand run build
    if ($LASTEXITCODE -ne 0) { throw 'Не удалось собрать интерфейс Vue.' }
}
finally {
    Pop-Location
}

Write-Host 'Сайт: http://localhost:5187/'
Write-Host 'Swagger: http://localhost:5187/swagger/index.html'
& dotnet run --project $projectPath
if ($LASTEXITCODE -ne 0) { throw 'Сервер завершился с ошибкой.' }
