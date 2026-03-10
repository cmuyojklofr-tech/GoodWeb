#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "$SCRIPT_DIR/.." && pwd)"

cd "$REPO_ROOT"

dotnet publish src/LinuxApp/GoodWeb.Linux.csproj \
  -c Release \
  -r linux-x64 \
  --self-contained false \
  -o publish/linux-x64
