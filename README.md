# GoodWeb

GoodWeb is a native WPF desktop workbench for opening and managing multiple real websites with WebView2. It focuses on site lifecycle control, recovery, local diagnostics, and privacy-safe logging.

## Highlights

- Native WPF shell, no HTML wrapper UI
- Real URL navigation with WebView2
- Multi-site lifecycle states: `Active`, `KeepAliveLowMem`, `Suspended`, `Unplugged`
- Shared-profile and isolated-per-site browser environment modes
- Local-only diagnostics with sanitized URLs and no content capture

## Requirements

- Windows 10/11
- .NET 8 SDK for development
- Microsoft Edge WebView2 Runtime on the target machine

## Build

```powershell
dotnet restore GoodWeb.Workbench.sln
dotnet build GoodWeb.Workbench.sln -c Release
dotnet test tests/Core.Tests/GoodWeb.Core.Tests.csproj -c Release
```

## Publish EXE

From Linux or Windows, publish a Windows build with:

```bash
dotnet publish src/App/GoodWeb.App.csproj \
  -c Release \
  -r win-x64 \
  --self-contained false \
  -p:EnableWindowsTargeting=true \
  -o publish/win-x64
```

The main executable will be generated at `publish/win-x64/GoodWeb.App.exe`.

## GitHub Actions

This repository includes a Windows publish workflow at `.github/workflows/publish-win-x64.yml`. You can trigger it manually after pushing the repo and download the packaged Windows artifact from the workflow run.

## Repository Notes

- Architecture: `docs/ARCHITECTURE.md`
- Dependencies: `docs/DEPENDENCIES.md`
- Known limitations: `docs/KNOWN_LIMITATIONS.md`
- Testing playbook: `docs/Testing_Playbook.md`

## License

MIT
