#!/bin/sh
set -eu

project_root=$(CDPATH= cd -- "$(dirname -- "$0")" && pwd)
cd "$project_root"
if ! docker compose version >/dev/null 2>&1 || ! docker info >/dev/null 2>&1; then
    printf 'Запустите Docker с поддержкой Docker Compose.\n' >&2
    exit 1
fi

docker compose up --build --wait --wait-timeout 120
url='http://127.0.0.1:8087/'
printf 'Табель: %s\nАдминистратор: admin / Tabel-local-admin-2026!\nСотрудник: anna / Tabel-local-team-2026!\n' "$url"
if [ "$(uname -s)" = Darwin ]; then
    open "$url"
elif command -v xdg-open >/dev/null 2>&1; then
    xdg-open "$url" || true
fi
