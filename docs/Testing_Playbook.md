# Testing Playbook

## Automated
1. Build all projects:
- `dotnet build GoodWeb.Workbench.sln`

2. Run core tests:
- `dotnet test tests/Core.Tests/GoodWeb.Core.Tests.csproj`

3. Fault injection regression (K1~K6):
- `powershell -ExecutionPolicy Bypass -File .\scripts\run-fault-injection-regression.ps1`

4. Resource curve analysis (site + environment):
- `powershell -ExecutionPolicy Bypass -File .\scripts\analyze-resource-curves.ps1`
- Output:
- `artifacts/reports/resource-curve-analysis.json`
- `docs/資源曲線分析報告.md`

5. Recovery KPI analysis (MTTR/success/flapping/jitter):
- `powershell -ExecutionPolicy Bypass -File .\scripts\analyze-recovery-kpi.ps1`
- Output:
- `artifacts/reports/recovery-kpi-report.json`
- `docs/recovery-kpi-report.md`

## Manual Smoke (WPF)
1. `dotnet run --project src/App/GoodWeb.App.csproj`
2. Add two sites (e.g. `https://example.com`, `https://learn.microsoft.com`).
3. Switch site selection: verify non-selected site is not rebuilt.
4. Trigger state by button and drag-drop: Active / LowMem / Suspended / Unplugged.
5. Re-activate unplugged site: verify WebView is recreated and navigates URL.
6. Add two different workspaces and confirm left list grouped by workspace headers.
7. Open Diagnostics drawer: verify state/url/pid/isSuspended/memoryTarget/lastError.
8. Check log file: `%LOCALAPPDATA%/GoodWeb/logs/events.jsonl`.

## Expected Core Test Coverage
- Lifecycle transition allow/block matrix.
- Settings serialization round-trip.
- URL sanitization (default and opt-in query/fragment).

## Known Caveats
- `dotnet test GoodWeb.Workbench.sln` may be slower in this environment; use project-level test command above.
- Build warning `MSB3277` for `WindowsBase` is tracked as `LIM-004`.
