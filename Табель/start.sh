#!/bin/sh
set -eu

project_root=$(CDPATH= cd -- "$(dirname -- "$0")" && pwd)

cd "$project_root/web"
npm ci
npm run build

cd "$project_root"
printf 'Табель: http://localhost:5187/\nSwagger: http://localhost:5187/swagger/index.html\n'
exec dotnet run --project src/TimeTracker.Api
