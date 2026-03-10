# GoodWeb

GoodWeb is a native WPF desktop workbench for opening and managing multiple real websites with WebView2. It focuses on site lifecycle control, recovery, local diagnostics, and privacy-safe logging.

This repository also includes a Linux-oriented companion app at `src/LinuxApp`. Because WPF + WebView2 are Windows-only, the Linux app currently manages saved sites and opens them in the system browser instead of embedding the page inside the app.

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

## Linux Requirements

- Linux desktop with `xdg-open`
- .NET 8 SDK for development
- .NET 8 runtime for execution if you publish framework-dependent output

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

## Linux Version

Build the Linux companion app with:

```bash
dotnet build src/LinuxApp/GoodWeb.Linux.csproj -c Release
```

Run it with:

```bash
dotnet run --project src/LinuxApp/GoodWeb.Linux.csproj -c Release
```

Publish the Linux build with:

```bash
dotnet publish src/LinuxApp/GoodWeb.Linux.csproj \
  -c Release \
  -r linux-x64 \
  --self-contained false \
  -o publish/linux-x64
```

Or use:

```bash
./scripts/publish-linux-x64.sh
```

The Linux entrypoint will be generated under `publish/linux-x64/GoodWeb.Linux`.

Current Linux behavior differences:

- Sites open in the system default browser instead of an embedded tab view
- Lifecycle states are still tracked through the shared Core state machine
- Process/resource diagnostics from the Windows WebView2 host are not available yet

## GitHub Actions

This repository includes a Windows publish workflow at `.github/workflows/publish-win-x64.yml`. You can trigger it manually after pushing the repo and download the packaged Windows artifact from the workflow run.

## Repository Notes

- Architecture: `docs/ARCHITECTURE.md`
- Dependencies: `docs/DEPENDENCIES.md`
- Known limitations: `docs/KNOWN_LIMITATIONS.md`
- Testing playbook: `docs/Testing_Playbook.md`

## License

MIT
