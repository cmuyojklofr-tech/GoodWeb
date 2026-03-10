# PROGRESS

> 每個 Phase 或可交付增量完成後新增一筆 Entry。

## Entry Template

### [YYYY-MM-DD HH:mm TZ] Entry <N> - <Title>
- Scope:
- Why:
- Deliverables:
- Commands:
  - `dotnet build`
  - `dotnet test`
- Build/Test Result:
- Manual Verification Steps:
  1.
  2.
  3.
- Monitoring Summary:
  - sampled pid:
  - memory/cpu snapshot:
  - attribution note:
- Known Limitations touched:
- Rollback:

## Entries

### [2026-02-08 16:10 UTC+8] Entry 1 - Phase 0 文件基線
- Scope: 建立 `PLANS/ARCHITECTURE/DEV_MONITORING_SPEC/KNOWN_LIMITATIONS/DEPENDENCIES/PROGRESS`。
- Why: 先固定架構與驗收門檻，再進程式實作。
- Deliverables:
  - `docs/PLANS.md`
  - `docs/ARCHITECTURE.md`
  - `docs/DEV_MONITORING_SPEC.md`
  - `docs/KNOWN_LIMITATIONS.md`
  - `docs/DEPENDENCIES.md`
  - `docs/PROGRESS.md`
- Commands:
  - `dotnet --info`
- Build/Test Result: 文件階段，未進入程式編譯。
- Manual Verification Steps:
  1. 開啟上述 docs 檔案確認 Phase 0~5、驗收、回滾策略齊全。
  2. 確認硬性約束（WPF UI、WebView2 真實 URL、隱私/安全）已被文件化。
  3. 確認監控欄位與 event types 已明確定義。
- Monitoring Summary:
  - sampled pid: N/A
  - memory/cpu snapshot: N/A
  - attribution note: N/A
- Known Limitations touched: LIM-001~003 初版建立
- Rollback: 回退 docs 檔案即可，不影響可執行碼。

### [2026-02-08 16:25 UTC+8] Entry 2 - Phase 1 骨架與可編譯結構
- Scope: 建立 solution 與 `src/App/Core/Platform/Diagnostics` + `tests/Core.Tests`。
- Why: 形成可 build/test 的最小閉環。
- Deliverables:
  - `GoodWeb.Workbench.sln`
  - `src/App/GoodWeb.App.csproj`
  - `src/Core/GoodWeb.Core.csproj`
  - `src/Platform/GoodWeb.Platform.csproj`
  - `src/Diagnostics/GoodWeb.Diagnostics.csproj`
  - `tests/Core.Tests/GoodWeb.Core.Tests.csproj`
- Commands:
  - `dotnet restore GoodWeb.Workbench.sln`
  - `dotnet build src/Core/GoodWeb.Core.csproj`
- Build/Test Result: Core 專案可編譯；後續 phase 擴展時完成全解建置。
- Manual Verification Steps:
  1. 執行 `dotnet restore GoodWeb.Workbench.sln`。
  2. 執行 `dotnet build src/Core/GoodWeb.Core.csproj`。
  3. 確認 solution 含 App/Core/Platform/Diagnostics/Tests 五專案。
- Monitoring Summary:
  - sampled pid: N/A
  - memory/cpu snapshot: N/A
  - attribution note: N/A
- Known Limitations touched: 無
- Rollback: 刪除新增專案與 solution，回到文件階段。

### [2026-02-08 16:45 UTC+8] Entry 3 - Phase 2 狀態機與設定/策略
- Scope: Core 生命週期狀態機、URL sanitize、settings schema + serializer、單元測試。
- Why: 先把語義真相（state machine/policy）固定，UI 與平台只做編排。
- Deliverables:
  - `src/Core/Domain/SiteStateMachine.cs`
  - `src/Core/Domain/SiteLifecycleState.cs`
  - `src/Core/Settings/AppSettings*.cs`
  - `src/Core/Policies/UrlSanitizer.cs`
  - `tests/Core.Tests/*Tests.cs`
- Commands:
  - `dotnet build tests/Core.Tests/GoodWeb.Core.Tests.csproj`
  - `dotnet test tests/Core.Tests/GoodWeb.Core.Tests.csproj`
- Build/Test Result: 通過 14 tests（state transitions + settings serialization + URL sanitize）。
- Manual Verification Steps:
  1. 執行 `dotnet test tests/Core.Tests/GoodWeb.Core.Tests.csproj`。
  2. 檢查 `Unplugged -> Suspended` 被阻擋且有 reason。
  3. 檢查 URL 預設輸出不含 query/fragment。
- Monitoring Summary:
  - sampled pid: N/A
  - memory/cpu snapshot: N/A
  - attribution note: N/A
- Known Limitations touched: 無
- Rollback: 回退 `src/Core` 與 `tests/Core.Tests` 本輪檔案。

### [2026-02-08 17:05 UTC+8] Entry 4 - Phase 3 診斷/日誌/故障恢復
- Scope: JSONL logger、resource sampler、Diagnostics store、ProcessFailed -> recover 流程。
- Why: 可觀測性前置，避免功能完成後無法定位行為。
- Deliverables:
  - `src/Platform/Logging/*`
  - `src/Platform/Process/*`
  - `src/Diagnostics/ViewModels/*`
  - `src/App/MainWindow.xaml.cs`（ProcessFailed、Recovery、ResourceSample）
- Commands:
  - `dotnet build src/App/GoodWeb.App.csproj`
- Build/Test Result: App 可編譯；含 WebView2 相關 `MSB3277` 警告（詳見 LIM-004）。
- Manual Verification Steps:
  1. 啟動 App，新增一站並等待 navigation。
  2. 檢查 `%LOCALAPPDATA%/GoodWeb/logs/events.jsonl` 有 `Navigation/StateTransition`。
  3. 觸發 Recover 按鈕，確認 `Recovery` 事件追加。
- Monitoring Summary:
  - sampled pid: 由 `BrowserProcessId` 實時取得（需 GUI 執行）
  - memory/cpu snapshot: 由 `ResourceSample` 事件輸出（需 GUI 執行）
  - attribution note: SharedProfile 下明確標示 `shared/not-attributable`
- Known Limitations touched: LIM-001, LIM-002, LIM-004
- Rollback: 回退 `src/Platform`、`src/Diagnostics`、`src/App/MainWindow.xaml.cs`。

### [2026-02-08 17:20 UTC+8] Entry 5 - Phase 4 隔離策略 + 設定持久化
- Scope: SharedProfile / IsolatedPerSite environment 建立與設定套用。
- Why: 滿足隔離策略硬性需求，並可持久化重啟行為。
- Deliverables:
  - `src/Platform/WebView/WebViewEnvironmentPool.cs`
  - `src/App/MainWindow.xaml.cs`（Isolation mode 套用）
  - `src/Core/Settings/AppSettings.cs`
- Commands:
  - `dotnet build src/App/GoodWeb.App.csproj`
- Build/Test Result: 可編譯，設定可存檔到 `%LOCALAPPDATA%/GoodWeb/settings.json`。
- Manual Verification Steps:
  1. App 內切換 Isolation 模式。
  2. 關閉並重啟 App。
  3. 確認模式從 `settings.json` 回復，新增站點使用對應 profile 策略。
- Monitoring Summary:
  - sampled pid: 可在 Diagnostics 顯示
  - memory/cpu snapshot: 透過 ResourceSample 顯示
  - attribution note: SharedProfile 會顯示 not-attributable 標籤
- Known Limitations touched: LIM-002, LIM-004
- Rollback: 切回 SharedProfile 或回退 `AppSettings` 與 pool 實作。

### [2026-02-08 17:35 UTC+8] Entry 6 - Phase 5 UI 完整交互 + 回歸
- Scope: 左清單/中內容/右抽屜、拖曳狀態轉移、主題切換、按鈕操作入口齊備。
- Why: 完成可操作的多站點生命週期工作台。
- Deliverables:
  - `src/App/MainWindow.xaml`
  - `src/App/App.xaml`
  - `src/App/ViewModels/*`
  - `src/App/MainWindow.xaml.cs`
- Commands:
  - `dotnet build GoodWeb.Workbench.sln`
  - `dotnet test tests/Core.Tests/GoodWeb.Core.Tests.csproj`
- Build/Test Result:
  - Build: success（含 WebView2 `MSB3277` warnings）
  - Test: pass（14/14）
- Manual Verification Steps:
  1. 新增兩個站點，切換選取確認不重建背景站點。
  2. 使用按鈕與拖曳將站點切到 Active/LowMem/Suspended/Unplugged，確認非法轉移被阻擋。
  3. 開啟 Diagnostics 抽屜，檢查 state/url/pid/isSuspended/memoryTarget/lastError 顯示並可操作 Recover。
- Monitoring Summary:
  - sampled pid: 由 BrowserProcessId 提供（實機）
  - memory/cpu snapshot: `ResourceSample` 事件（實機）
  - attribution note: SharedProfile 會顯示 `shared/not-attributable`
- Known Limitations touched: LIM-001, LIM-002, LIM-003, LIM-004, LIM-005
- Rollback: 回退 `src/App` UI 與 viewmodel，保留 Core/Platform/Diagnostics。

### [2026-02-08 18:05 UTC+8] Entry 7 - 第二輪全新視角審查與修正
- Scope: 針對 UI/drag/process recovery/分組展示做逐檔二輪檢查並修補穩定性細節。
- Why: 降低隱含例外與交互邊界問題，提升可操作性一致性。
- Deliverables:
  - `src/App/MainWindow.xaml`（workspace 欄位、群組標題顯示）
  - `src/App/ViewModels/MainWindowViewModel.cs`（grouping + workspace input）
  - `src/App/MainWindow.xaml.cs`（拖曳 payload guard、navigation URI parse guard、ProcessFailed handler 解耦）
  - `docs/KNOWN_LIMITATIONS.md`（補充 LIM-004 實測結論）
  - `docs/Testing_Playbook.md`（新增 workspace 分組 smoke）
- Commands:
  - `dotnet build GoodWeb.Workbench.sln`
  - `dotnet test tests/Core.Tests/GoodWeb.Core.Tests.csproj`
- Build/Test Result:
  - Build: success（含既有 `MSB3277` warnings）
  - Test: pass（14/14）
- Manual Verification Steps:
  1. 新增站點時輸入不同 workspace，確認左側清單有群組標題。
  2. 以拖曳觸發狀態轉移，嘗試無效 payload 不應拋例外，狀態列顯示錯誤訊息。
  3. 站點發生 `ProcessFailed` 時可進入恢復流程並輸出 `ProcessEvent/Recovery`。
- Monitoring Summary:
  - sampled pid: 由 BrowserProcessId 取得（實機）
  - memory/cpu snapshot: `ResourceSample`（實機）
  - attribution note: SharedProfile 仍標示 `shared/not-attributable`
- Known Limitations touched: LIM-002, LIM-004
- Rollback: 回退上述 App/UI 檔案與 docs 調整。

### [2026-02-08 18:20 UTC+8] Entry 8 - MSB3277 噪音抑制
- Scope: 將 `MSB3277` 在本 repo 降為 message，維持 build gate 可讀性。
- Why: 目前為已知環境相容噪音，不影響執行但干擾驗收訊號。
- Deliverables:
  - `Directory.Build.props`（`MSBuildWarningsAsMessages += MSB3277`）
  - `docs/KNOWN_LIMITATIONS.md`（更新 LIM-004 現況）
- Commands:
  - `dotnet build GoodWeb.Workbench.sln`
- Build/Test Result:
  - Build: success（0 warnings / 0 errors）
- Manual Verification Steps:
  1. 執行 `dotnet build GoodWeb.Workbench.sln`。
  2. 確認不再顯示 `MSB3277` 警告段落。
  3. 啟動 App，確認功能行為與此前一致。
- Monitoring Summary:
  - sampled pid: N/A（本次為建置噪音處理）
  - memory/cpu snapshot: N/A
  - attribution note: N/A
- Known Limitations touched: LIM-004
- Rollback: 刪除 `Directory.Build.props` 或移除 `MSBuildWarningsAsMessages` 設定。

### [2026-02-08 18:35 UTC+8] Entry 9 - 啟動不跳窗修復
- Scope: 修正啟動時 `XamlParseException`（主題刷色更新導致 frozen brush 例外），並確認可啟動。
- Why: 使用者啟動後視窗未出現，實際為啟動即崩潰。
- Deliverables:
  - `src/App/MainWindow.xaml.cs`（`ApplyBrush` 改為替換 Resource brush instance）
  - 啟動排障流程：清理殘留 `GoodWeb.App` 行程，避免 DLL 鎖定造成舊版殘留
- Commands:
  - `dotnet build src/App/GoodWeb.App.csproj`
  - `dotnet test tests/Core.Tests/GoodWeb.Core.Tests.csproj`
  - `Start-Process src/App/bin/Debug/net8.0-windows/GoodWeb.App.exe`
- Build/Test Result:
  - Build: success
  - Test: pass（14/14）
  - Runtime check: process running（視窗已可正常啟動）
- Manual Verification Steps:
  1. 結束所有 `GoodWeb.App` 行程。
  2. 執行 `dotnet run --project src/App/GoodWeb.App.csproj --no-build --no-restore`。
  3. 確認主視窗出現且可新增站點。
- Monitoring Summary:
  - sampled pid: 啟動驗證為 `RUNNING`（已能存活）
  - memory/cpu snapshot: N/A（本次為啟動修復）
  - attribution note: N/A
- Known Limitations touched: LIM-005（`dotnet run` restore graph 不穩定，建議搭配 `--no-build --no-restore`）
- Rollback: 回退 `MainWindow.xaml.cs` 的 `ApplyBrush` 修改。

### [2026-02-08 18:55 UTC+8] Entry 10 - 墨藍主題 UI 重設計
- Scope: 重做 App 視覺語言（墨藍調色盤、卡片層級、按鈕/輸入框/清單樣式），並重排主畫面資訊密度與可讀性。
- Why: 使用者明確要求「整體風格以墨藍色設計」。
- Deliverables:
  - `src/App/App.xaml`（墨藍色票、漸層背景、控制項風格、拖曳區樣式）
  - `src/App/MainWindow.xaml`（版面重排、站點卡片視覺、診斷區塊改版）
  - `src/App/MainWindow.xaml.cs`（深/淺主題色票同步、診斷欄寬同步、WebView 預設底色）
- Commands:
  - `dotnet build src/App/GoodWeb.App.csproj`
  - `dotnet test tests/Core.Tests/GoodWeb.Core.Tests.csproj`
  - `Start-Process src/App/bin/Debug/net8.0-windows/GoodWeb.App.exe`
- Build/Test Result:
  - Build: success（0 warnings / 0 errors）
  - Test: pass（14/14）
  - Runtime check: process running（主視窗可啟動）
- Manual Verification Steps:
  1. 啟動 App，確認整體視覺為墨藍基調（背景、卡片、按鈕、拖曳區一致）。
  2. 切換 Theme 按鈕，確認深/淺主題都維持藍系語言，且可讀性正常。
  3. 操作 Add Site、清單切換、狀態按鈕與拖曳轉移，確認功能行為未退化。
- Monitoring Summary:
  - sampled pid: 啟動驗證為 `RUNNING`
  - memory/cpu snapshot: 本次主要為 UI 變更，未改取樣邏輯
  - attribution note: 無變更，仍遵守 SharedProfile `not-attributable` 顯示規則
- Known Limitations touched: 無新增
- Rollback: 回退 `src/App/App.xaml`、`src/App/MainWindow.xaml`、`src/App/MainWindow.xaml.cs` 三檔。

### [2026-02-08 19:10 UTC+8] Entry 11 - 方格近無縫樣式調整
- Scope: 移除明顯圓弧視覺與大間距，將站點卡片/診斷卡/拖曳區改為方格接近無縫。
- Why: 使用者要求「不要明顯圓弧區隔，改為方格接近無縫」。
- Deliverables:
  - `src/App/App.xaml`（`CardBorderStyle` 改為 0 圓角、縮小間隔；`FlatTileCardStyle` 新增）
  - `src/App/MainWindow.xaml`（站點卡與診斷卡套用 `FlatTileCardStyle`、膠囊標籤改方角）
- Commands:
  - `dotnet build src/App/GoodWeb.App.csproj`
  - `dotnet test tests/Core.Tests/GoodWeb.Core.Tests.csproj`
- Build/Test Result:
  - Build: success（0 warnings / 0 errors）
  - Test: pass（14/14）
- Manual Verification Steps:
  1. 啟動 App，確認站點卡片與診斷卡為方角且間距極小。
  2. 檢查拖曳狀態區（Active/LowMem/Suspend/Unplug）為方格視覺。
  3. 操作切換站點與狀態轉移，確認功能未受影響。
- Monitoring Summary:
  - sampled pid: 無變更
  - memory/cpu snapshot: 無變更
  - attribution note: 無變更
- Known Limitations touched: 無新增
- Rollback: 回退 `src/App/App.xaml` 與 `src/App/MainWindow.xaml`。

### [2026-02-08 19:35 UTC+8] Entry 12 - Google 風格命令列 + 右上圓球收合
- Scope: 上方網址/功能列改為 Google Omnibox 風格，加入右上角圓球收合；功能欄字色統一白色並改為圖標+文字。
- Why: 使用者要求「像 Google 那條、可縮到右上圓球、白字、字+功能圖標」。
- Deliverables:
  - `src/App/MainWindow.xaml`（TopCommandBar、ToolbarBubbleButton、圖標+文字按鈕、白字功能列）
  - `src/App/MainWindow.xaml.cs`（`ToolbarCollapseButton_Click`、`UpdateToolbarVisualState`）
- Commands:
  - `dotnet build src/App/GoodWeb.App.csproj`
  - `dotnet test tests/Core.Tests/GoodWeb.Core.Tests.csproj`
- Build/Test Result:
  - Build: success（0 warnings / 0 errors）
  - Test: pass（14/14）
- Manual Verification Steps:
  1. 啟動 App，確認上方命令列為膠囊風格，欄位與功能按鈕為白字圖標。
  2. 點擊 `Collapse`，確認命令列收合成右上角圓球；再點圓球可展開。
  3. 驗證 Add Site / Theme / Diagnostics / 站點狀態按鈕都可正常觸發。
- Monitoring Summary:
  - sampled pid: 無變更
  - memory/cpu snapshot: 無變更
  - attribution note: 無變更
- Known Limitations touched: 無新增
- Rollback: 回退 `src/App/MainWindow.xaml` 與 `src/App/MainWindow.xaml.cs`。

### [2026-02-08 20:05 UTC+8] Entry 13 - 全中文化 + 左側新增欄位上移 + 上方列縮高 + 快速凍結保留
- Scope: 全 UI 文案改中文；新增網站欄位移到左側網站面板頂部；上方工具列縮小騰出顯示空間；保留並新增「快速凍結所選」操作欄位。
- Why: 使用者要求介面中文化並增加網站可視區，同時保留快速凍結入口。
- Deliverables:
  - `src/App/MainWindow.xaml`（中文文案、左側新增網站區、上方列縮小、快速凍結按鈕）
  - `src/App/MainWindow.xaml.cs`（`QuickFreezeSelectedButton_Click`、中文狀態訊息）
  - `src/App/ViewModels/SiteViewModel.cs`（`StateDisplay` / `MemoryTargetDisplay`）
  - `src/Diagnostics/ViewModels/SiteDiagnosticsItem.cs`（中文顯示屬性）
  - `src/Diagnostics/ViewModels/ObservableObject.cs`（新增 `RaisePropertyChanged`）
  - `src/Core/Domain/SiteStateMachine.cs`（轉移拒絕原因中文化）
  - `src/App/ViewModels/MainWindowViewModel.cs`（預設狀態列中文）
- Commands:
  - `dotnet build src/App/GoodWeb.App.csproj`
  - `dotnet test tests/Core.Tests/GoodWeb.Core.Tests.csproj`
  - `Start-Process src/App/bin/Debug/net8.0-windows/GoodWeb.App.exe`
- Build/Test Result:
  - Build: success（0 warnings / 0 errors）
  - Test: pass（14/14）
  - Runtime check: process running
- Manual Verification Steps:
  1. 啟動後確認介面文案中文化，左側上方可直接新增網站與設定工作區/隔離模式。
  2. 點「快速凍結所選」後，所選網站狀態應切換到「凍結」。
  3. 確認上方工具列高度縮小，網站列表可顯示更多。
- Monitoring Summary:
  - sampled pid: 啟動驗證 RUNNING
  - memory/cpu snapshot: 無邏輯變更，沿用既有取樣
  - attribution note: 無變更
- Known Limitations touched: 無新增
- Rollback: 回退上述 7 個檔案。

### [2026-02-08 20:25 UTC+8] Entry 14 - 中鍵快速凍結切換 + 中鍵自動捲動（不衝突）
- Scope: 以中鍵在網站卡切換凍結/解凍；在網頁區中鍵啟用自動捲動（可中鍵再按或 ESC 結束）；新增明顯「目前已凍結」UI 徽章。
- Why: 使用者要求凍結操作更直覺快速，且網頁閱讀要有類 Chrome 中鍵捲動，並避免兩功能衝突。
- Deliverables:
  - `src/App/MainWindow.xaml`（網站卡中鍵事件、WebView 區中鍵捲動事件、凍結徽章、捲動指示器）
  - `src/App/MainWindow.xaml.cs`（中鍵凍結切換、自動捲動計時器、ESC 結束、衝突防護）
  - `docs/KNOWN_LIMITATIONS.md`（LIM-006 最小注入模式）
- Commands:
  - `dotnet build src/App/GoodWeb.App.csproj`
  - `dotnet test tests/Core.Tests/GoodWeb.Core.Tests.csproj`
- Build/Test Result:
  - Build: success（0 warnings / 0 errors）
  - Test: pass（14/14）
- Manual Verification Steps:
  1. 在左側網站卡按中鍵，確認可在「前台/凍結」間切換，且中央出現「目前已凍結」標示。
  2. 在中間網頁區按中鍵，移動滑鼠確認可上下左右自動捲動；再按中鍵或 ESC 可退出。
  3. 驗證中鍵在網站卡與網頁區各自觸發不同功能，不互相干擾。
- Monitoring Summary:
  - sampled pid: 無變更
  - memory/cpu snapshot: 無新增取樣項，沿用既有 ResourceSample
  - attribution note: 無變更
- Known Limitations touched: LIM-006
- Rollback: 回退 `src/App/MainWindow.xaml`、`src/App/MainWindow.xaml.cs`、`docs/KNOWN_LIMITATIONS.md`。

### [2026-02-08 20:55 UTC+8] Entry 15 - 設定齒輪面板與網站清單匯入匯出
- Scope: 在功能列加入齒輪設定（平常隱藏）；提供固定網站、設定群組、匯出網站清單到本地、匯入並快速開啟全部、手動輸入網址批次快速開啟。
- Why: 使用者要求將日常不常用功能收納到設定中，並提供 Chrome 風格的固定/群組與站點清單流轉能力。
- Deliverables:
  - `src/App/MainWindow.xaml`（設定面板 UI、齒輪入口、每站狀態按鈕與凍結 300ms 閃爍視覺）
  - `src/App/MainWindow.xaml.cs`（設定事件、匯入匯出、快速開啟、固定/群組、中鍵凍結與中鍵捲動協調）
  - `src/App/ViewModels/SiteViewModel.cs`（`WorkspaceId` 可編輯、`IsPinned`、`FreezeFlash`）
  - `src/App/ViewModels/MainWindowViewModel.cs`（Pinned 優先排序、RefreshSitesView）
  - `src/Core/Settings/AppSettings.cs`（`SitePreference.IsPinned`）
  - `src/App/Models/SiteListExchangeDocument.cs`（網站清單交換格式）
- Commands:
  - `dotnet build src/App/GoodWeb.App.csproj`
  - `dotnet test tests/Core.Tests/GoodWeb.Core.Tests.csproj`
  - `Start-Process src/App/bin/Debug/net8.0-windows/GoodWeb.App.exe`
- Build/Test Result:
  - Build: success（0 warnings / 0 errors）
  - Test: pass（14/14）
  - Runtime check: process running
- Manual Verification Steps:
  1. 點功能列「設定(齒輪)」，確認面板開關正常且預設隱藏。
  2. 固定/取消固定所選網站，確認左側列表排序刷新。
  3. 設定群組後確認站點分組更新。
  4. 匯出 JSON，再匯入並開啟全部，確認站點批次載入。
  5. 在設定輸入多行網址，按「快速開啟全部」確認批次開站。
  6. 中鍵網站卡切換凍結，確認有 300ms 閃爍與凍結徽章。
- Monitoring Summary:
  - sampled pid: 啟動驗證 RUNNING
  - memory/cpu snapshot: 沿用既有 ResourceSample
  - attribution note: 無變更
- Known Limitations touched: LIM-006
- Rollback: 回退上述 6 個程式檔與本 entry。

### [2026-02-08 21:35 UTC+8] Entry 16 - Chrome 風格分頁列 + 凍結流程重構 + 浮動球收合
- Scope: 重建主視窗 XAML 與 code-behind，落地上方分頁列、右上新增站點對話框、設定內診斷、Toast、浮動球收合/拖曳/貼邊、F11 全螢幕、狀態圓點可視化。
- Why: 使用者要求「分頁像 Chrome、凍結直覺可見、診斷預設隱藏、底部狀態欄改 Toast、右上新增站點與設定收納」。
- Deliverables:
  - `src/App/MainWindow.xaml`
  - `src/App/MainWindow.xaml.cs`
  - `src/App/AddSiteDialog.xaml`
  - `src/App/AddSiteDialog.xaml.cs`
  - `src/App/TextPromptDialog.xaml`
  - `src/App/TextPromptDialog.xaml.cs`
  - `src/App/ViewModels/MainWindowViewModel.cs`
- Commands:
  - `dotnet build src/App/GoodWeb.App.csproj`
  - `dotnet test tests/Core.Tests/GoodWeb.Core.Tests.csproj`
  - `Start-Process src/App/bin/Debug/net8.0-windows/GoodWeb.App.exe`
- Build/Test Result:
  - Build: success（0 warnings / 0 errors）
  - Test: pass（14/14）
  - Runtime check: process running
- Manual Verification Steps:
  1. 啟動 App，確認網站分頁在最上排（可關閉、右鍵選單、固定站不顯示 X）。
  2. 點「🧊 凍結」或分頁中鍵，確認可切換凍結/解凍，右上角狀態圓點同步變化（綠/亮藍/淡黃呼吸）。
  3. 點右上齒輪，確認診斷預設關閉，勾選後才顯示。
  4. 點「＋ 新增」開啟對話框，輸入名稱/網址後確認可新增並載入。
  5. 點「◉ 收合」後出現可拖曳浮動球，拖到邊緣可貼邊半圓；點球可展開。
  6. 按 `F11` 切換全螢幕再切回。
- Monitoring Summary:
  - sampled pid: 由 `BrowserProcessId` + `ResourceSample` 持續取樣
  - memory/cpu snapshot: 每輪 sample 寫入 JSONL
  - attribution note: SharedProfile 仍標記 `shared/not-attributable`
- Known Limitations touched: 無新增
- Rollback: 回退本 entry 所列 7 個檔案即可返回前一版 UI。

### [2026-02-08 22:05 UTC+8] Entry 17 - 分頁拖曳重排 + 右鍵細化 + 分頁自動壓縮 + 浮動球顯示修復
- Scope: 補齊 Chrome 風格分頁交互：拖曳重排、右鍵複製/新群組開啟、過多分頁自動壓縮，並修正收合後浮動球可能消失問題。
- Why: 使用者要求「分頁拖曳重排、右鍵操作更完整、過多網站自動壓縮、收合浮動球不消失」。
- Deliverables:
  - `src/App/MainWindow.xaml`
  - `src/App/MainWindow.xaml.cs`
  - `src/App/ViewModels/MainWindowViewModel.cs`
- Commands:
  - `dotnet build src/App/GoodWeb.App.csproj`
  - `dotnet test tests/Core.Tests/GoodWeb.Core.Tests.csproj`
  - `Start-Process src/App/bin/Debug/net8.0-windows/GoodWeb.App.exe`
- Build/Test Result:
  - Build: success（0 warnings / 0 errors）
  - Test: pass（14/14）
  - Runtime check: process running
- Manual Verification Steps:
  1. 開啟 6+ 個網站，確認分頁寬度會隨數量自動壓縮（單格寬度降低）。
  2. 拖曳分頁到其他分頁位置，確認可重排；Pinned 只能在 pinned 區內重排。
  3. 分頁右鍵選單可執行：複製網址、複製標題、在新群組開啟。
  4. 收合後確認浮動球仍顯示於最上層，可拖曳、可貼邊，再點可展開工具列。
- Monitoring Summary:
  - sampled pid: 由 `BrowserProcessId` 維持既有取樣
  - memory/cpu snapshot: 由 `ResourceSample` 維持寫入 JSONL
  - attribution note: SharedProfile 持續標示 `shared/not-attributable`
- Known Limitations touched: 無新增
- Rollback: 回退上述 3 檔。

### [2026-02-08 22:25 UTC+8] Entry 18 - 浮動球拖曳強化 + 3D 像素射擊入口
- Scope: 修正浮動球拖曳/貼邊/最上層顯示穩定性，新增功能區「3D像素射擊遊戲入口」並可對網站射擊套用狀態模式。
- Why: 使用者要求拖曳懸浮球體驗修復，並新增可操控射擊入口（命中後改變網站狀態）。
- Deliverables:
  - `src/App/MainWindow.xaml`
  - `src/App/MainWindow.xaml.cs`
  - `src/App/ViewModels/MainWindowViewModel.cs`
  - `src/App/Models/SiteCombatSnapshot.cs`
  - `src/App/PixelShooterWindow.xaml`
  - `src/App/PixelShooterWindow.xaml.cs`
- Commands:
  - `dotnet build src/App/GoodWeb.App.csproj`
  - `dotnet test tests/Core.Tests/GoodWeb.Core.Tests.csproj`
  - `Start-Process src/App/bin/Debug/net8.0-windows/GoodWeb.App.exe`
- Build/Test Result:
  - Build: success（0 warnings / 0 errors）
  - Test: pass（14/14）
  - Runtime check: process running
- Manual Verification Steps:
  1. 收合工具列後確認浮動球顯示於最上層，拖曳可移動，貼邊後維持半圓，點擊可展開。
  2. 點功能列「🎮 射擊入口」開啟遊戲視窗；畫面顯示目前所有網站與狀態。
  3. 右下切換子彈模式（啟用/節省記憶體/凍結），滑鼠瞄準並射擊，確認命中站點切換到對應狀態。
  4. 主畫面分頁狀態圓點與站點狀態同步更新。
- Monitoring Summary:
  - sampled pid: 由現有 `BrowserProcessId` + `ResourceSample` 持續追蹤
  - memory/cpu snapshot: 維持寫入 JSONL
  - attribution note: SharedProfile 模式仍顯示 `shared/not-attributable`
- Known Limitations touched: 無新增
- Rollback: 回退上述 6 檔。

### [2026-02-08 22:40 UTC+8] Entry 19 - 射擊模式操控優化（滑鼠隱藏 / 小點準星 / 槍械視覺 / 高幀更新）
- Scope: 射擊模式改為更接近 FPS 體驗：滑鼠隱藏、小點準星、畫面下方武器視覺、更新頻率提升至約 60 FPS。
- Why: 使用者回報準星刷新慢且視覺不夠射擊遊戲感，要求操控更流暢。
- Deliverables:
  - `src/App/PixelShooterWindow.xaml.cs`
- Commands:
  - `dotnet build src/App/GoodWeb.App.csproj`
  - `dotnet test tests/Core.Tests/GoodWeb.Core.Tests.csproj`
  - `Start-Process src/App/bin/Debug/net8.0-windows/GoodWeb.App.exe`
- Build/Test Result:
  - Build: success（0 warnings / 0 errors）
  - Test: pass（14/14）
  - Runtime check: process running
- Manual Verification Steps:
  1. 開啟射擊入口後確認系統滑鼠隱藏，準星為小點。
  2. 移動滑鼠觀察準星更新，應比此前明顯順暢（約 60fps）。
  3. 畫面底部可看到武器視覺（槍身/槍管/握把）。
  4. 關閉射擊視窗後，主程式滑鼠游標恢復顯示。
- Monitoring Summary:
  - sampled pid: 無新增取樣來源，沿用原有 ResourceSample
  - memory/cpu snapshot: 無新增欄位
  - attribution note: 無變更
- Known Limitations touched: 無新增
- Rollback: 回退 `src/App/PixelShooterWindow.xaml.cs`。

### [2026-02-08 20:16 UTC+8] Entry 20 - 分頁拖曳框縮小 + 設定改 Popup 防 WebView 蓋住
- Scope: 縮小分頁卡最小寬度與工具列佔位，並將設定面板由主視窗覆蓋層改為 Popup（獨立視窗層）以避免被 WebView2 蓋住。
- Why: 使用者回報分頁拖曳框過大遮擋內容，且設定面板會被網頁覆蓋。
- Deliverables:
  - src/App/MainWindow.xaml
  - src/App/MainWindow.xaml.cs
- Commands:
  - dotnet build src/App/GoodWeb.App.csproj
  - Start-Process src/App/bin/Debug/net8.0-windows/GoodWeb.App.exe
- Build/Test Result:
  - Build: success（0 warnings / 0 errors）
  - Runtime check: process running
- Manual Verification Steps:
  1. 開啟多分頁，確認分頁寬度更緊湊，拖曳時不再大面積遮擋。
  2. 點右上角「⚙」開啟設定，確認設定視窗顯示在最上層，不會被 WebView 蓋住。
  3. 再點一次「⚙」或點外部，設定可正常關閉。
- Monitoring Summary:
  - sampled pid: 無新增來源，維持原有 ResourceSample
  - memory/cpu snapshot: 無新增欄位
- attribution note: 無變更
- Known Limitations touched: 無新增
- Rollback: 回退上述 2 檔。

### [2026-02-09 09:05 UTC+8] Entry 21 - 凍結穩定化 + 分頁拖曳精細化 + 射擊槍械 3D 指向視角
- Scope: 修復凍結操作失敗體驗、分頁拖曳命中區過大、舊浮動層干擾；重做射擊模式武器視覺為右側第一人稱朝前指向。
- Why: 使用者要求完整交付，包含凍結可靠、分頁操作接近 Chrome、設定不被網頁覆蓋、射擊模式槍械改為右側朝前的 3D 指向。
- Deliverables:
  - `src/App/MainWindow.xaml`
  - `src/App/MainWindow.xaml.cs`
  - `src/App/ViewModels/MainWindowViewModel.cs`
  - `src/App/PixelShooterWindow.xaml`
  - `src/App/PixelShooterWindow.xaml.cs`
- Commands:
  - `dotnet build src/App/GoodWeb.App.csproj`
  - `dotnet test tests/Core.Tests/GoodWeb.Core.Tests.csproj`
  - `Start-Process src/App/bin/Debug/net8.0-windows/GoodWeb.App.exe`
- Build/Test Result:
  - Build: success（0 warnings / 0 errors）
  - Test: pass（14/14）
  - Runtime check: process running
- Manual Verification Steps:
  1. 開啟站點後按「🧊 凍結」，若可暫停則進入凍結；若站點拒絕 suspend，會自動退到省記憶體並提示，不再卡紅錯誤。
  2. 分頁拖曳僅在分頁標題/狀態區觸發；關閉按鈕區不再誤觸拖曳。
  3. 右鍵分頁可使用：前台、凍結/解凍、省記憶體、關閉分頁、複製網址、複製標題、新群組開啟。
  4. 收合後工具列僅在上方分頁列右側顯示圓形入口，不再使用舊浮動層。
  5. 開啟射擊模式後滑鼠隱藏、準星固定小點；槍械在右下並朝中心準星方向，射擊有後座與槍口閃光。
- Monitoring Summary:
  - sampled pid: 維持 `BrowserProcessId` + `ResourceSample`
  - memory/cpu snapshot: 既有 JSONL 事件持續寫入
  - attribution note: SharedProfile 仍標記 `shared/not-attributable`
- Known Limitations touched: LIM-001（TrySuspendAsync best-effort）
- Rollback: 回退上述 5 檔與本 entry。

### [2026-02-09 09:15 UTC+8] Entry 22 - 左上角文字改為 LOGO 圖片
- Scope: 將主視窗左上角標題文字改為 `LOGO.PNG` 圖片顯示。
- Why: 使用者要求左上角文字改成品牌 Logo。
- Deliverables:
  - `src/App/MainWindow.xaml`
  - `src/App/GoodWeb.App.csproj`
- Commands:
  - `dotnet build src/App/GoodWeb.App.csproj`
  - `Start-Process src/App/bin/Debug/net8.0-windows/GoodWeb.App.exe`
- Build/Test Result:
  - Build: success（0 warnings / 0 errors）
  - Runtime check: process running
- Manual Verification Steps:
  1. 啟動 App，確認左上角刷新按鈕右側顯示 Logo 圖片。
  2. 確認視窗拖曳區仍可使用，不影響上方分頁列互動。
- Monitoring Summary:
  - sampled pid: 無新增取樣來源
  - memory/cpu snapshot: 無變更
- attribution note: 無變更
- Known Limitations touched: 無新增
- Rollback: 回退上述 2 檔與本 entry。

### [2026-02-09 09:22 UTC+8] Entry 23 - Logo 透明邊裁切 + 左上位置/尺寸校正
- Scope: 分析 `Logo.png` 可見區域過小問題，新增裁切後資源 `LogoDisplay.png`，並重設左上欄位寬度與顯示尺寸。
- Why: 使用者回報即使放大仍非常小，截圖顯示實際可見圖像被大量透明邊壓縮。
- Deliverables:
  - `src/App/Assets/LogoDisplay.png`
  - `src/App/GoodWeb.App.csproj`
  - `src/App/MainWindow.xaml`
- Commands:
  - `dotnet build src/App/GoodWeb.App.csproj`
  - `Start-Process src/App/bin/Debug/net8.0-windows/GoodWeb.App.exe`
- Build/Test Result:
  - Build: success（0 warnings / 0 errors）
  - Runtime check: process running
- Manual Verification Steps:
  1. 啟動 App，確認左上角 Logo 尺寸明顯放大，位置貼近刷新按鈕右側。
  2. 確認 Logo 不再是遠處小點，且不影響上方分頁列操作。
- Monitoring Summary:
  - sampled pid: 無新增來源
  - memory/cpu snapshot: 無變更
- attribution note: 無變更
- Known Limitations touched: 無新增
- Rollback: 回退上述 3 檔與本 entry。

### [2026-02-09 09:30 UTC+8] Entry 24 - 重啟網址遺失修復（啟動期防覆蓋 + 新增即持久化）
- Scope: 修復重啟後 `persistedSites` 可能被啟動期事件覆蓋清空問題，並強化新增網站後立即持久化。
- Why: 使用者回報「重開不會記錄之前開啟的網址」。
- Deliverables:
  - `src/App/MainWindow.xaml.cs`
- Commands:
  - `dotnet build src/App/GoodWeb.App.csproj`
- Build/Test Result:
  - Build: success（0 warnings / 0 errors）
- Manual Verification Steps:
  1. 開啟 App，新增 1~2 個網站。
  2. 直接關閉 App 再重新開啟。
  3. 確認先前網站分頁會自動還原。
- Monitoring Summary:
  - sampled pid: 無新增來源
  - memory/cpu snapshot: 無變更
  - attribution note: 無變更
- Known Limitations touched: 無新增
- Rollback: 回退 `src/App/MainWindow.xaml.cs` 與本 entry。

### [2026-02-09 10:05 UTC+8] Entry 25 - 射擊模式滑鼠鎖定 + Esc 暫停設定/退出
- Scope: 射擊模式改為滑鼠鎖定在射擊窗；按 `Esc` 開啟暫停設定面板並顯示滑鼠，可選擇繼續或退出。
- Why: 使用者要求射擊時不脫窗，並能在模式內快速退出。
- Deliverables:
  - `src/App/PixelShooterWindow.xaml`
  - `src/App/PixelShooterWindow.xaml.cs`
- Commands:
  - `dotnet build src/App/GoodWeb.App.csproj`
  - `dotnet test tests/Core.Tests/GoodWeb.Core.Tests.csproj`
  - `Start-Process src/App/bin/Debug/net8.0-windows/GoodWeb.App.exe`
- Build/Test Result:
  - Build: success（0 warnings / 0 errors）
  - Test: pass（14/14）
  - Runtime check: process running
- Manual Verification Steps:
  1. 開啟射擊模式，移動滑鼠，確認游標隱藏且移動被限制在射擊視窗內。
  2. 按 `Esc`，確認跳出「射擊設定」覆蓋層並顯示滑鼠。
  3. 點「繼續」回到射擊；再按 `Esc` 點「退出射擊模式」可離開。
- Monitoring Summary:
  - sampled pid: 無新增取樣來源
  - memory/cpu snapshot: 無變更
  - attribution note: 無變更
- Known Limitations touched: 無新增
- Rollback: 回退上述 2 檔與本 entry。

### [2026-02-10 11:25 UTC+8] Entry 26 - 右鍵複製分頁 + 凍結顏色校正 + 中鍵解凍切回前台
- Scope: 新增分頁右鍵「複製分頁」；調整凍結/省記憶體顏色區分；在網頁區中鍵遇凍結狀態時可直接解凍回前台。
- Why: 使用者回報凍結與省記憶體辨識不清，以及中鍵切換體驗不完整，並要求右鍵操作接近 Chrome。
- Deliverables:
  - `src/App/MainWindow.xaml`
  - `src/App/MainWindow.xaml.cs`
  - `src/App/PixelShooterWindow.xaml.cs`
- Commands:
  - `dotnet build src/App/GoodWeb.App.csproj`
  - `dotnet test tests/Core.Tests/GoodWeb.Core.Tests.csproj`
- Build/Test Result:
  - Build: success（0 warnings / 0 errors）
  - Test: pass（14/14）
- Manual Verification Steps:
  1. 對上方分頁按右鍵，確認有「複製分頁」，點擊後會以相同網址新增分頁並打開。
  2. 觀察分頁點與右上狀態點：凍結為亮淺藍（#66E8FF）、省記憶體為黃（#FFD86A）。
  3. 在網頁區中鍵：若目前是凍結，會直接解凍回前台；非凍結則維持中鍵自動捲動行為。
- Monitoring Summary:
  - sampled pid: 無新增取樣來源
  - memory/cpu snapshot: 無變更
  - attribution note: 無變更
- Known Limitations touched: 無新增
- Rollback: 回退上述 3 檔與本 entry。

### [2026-02-10 11:55 UTC+8] Entry 27 - 射擊模式 AK 外觀重做 + 滾輪切換子彈模式
- Scope: 重做射擊模式 UI 文案與槍械像素渲染，新增滑鼠滾輪上下切換子彈模式（凍結/省記憶體/前台啟用）。
- Why: 使用者回報槍械外觀辨識度不足，且希望子彈模式可用滾輪快速切換。
- Deliverables:
  - `src/App/PixelShooterWindow.xaml`
  - `src/App/PixelShooterWindow.xaml.cs`
- Commands:
  - `dotnet build src/App/GoodWeb.App.csproj`
  - `dotnet test tests/Core.Tests/GoodWeb.Core.Tests.csproj`
  - `Start-Process src/App/bin/Debug/net8.0-windows/GoodWeb.App.exe`
- Build/Test Result:
  - Build: success（0 warnings / 0 errors）
  - Test: pass（14/14）
  - Runtime check: process running
- Manual Verification Steps:
  1. 進入射擊模式，確認右下槍械為較大比例且有槍托/機匣/彈匣/槍管層次。
  2. 滑鼠滾輪向上/向下，確認右下子彈模式在三種模式間循環切換。
  3. 射擊命中後確認狀態切換對應目前選中的子彈模式。
- Monitoring Summary:
  - sampled pid: 無新增取樣來源
  - memory/cpu snapshot: 無變更
  - attribution note: 無變更
- Known Limitations touched: 無新增
- Rollback: 回退上述 2 檔與本 entry。

### [2026-02-10 12:25 UTC+8] Entry 28 - 真 3D 瞄準相機 + 分頁壓縮 + 中鍵前台/凍結雙向切換
- Scope: 射擊模式改為 3D 相機（Yaw+Pitch+透視投影）與相對滑鼠瞄準；上方分頁寬度改為可更小壓縮；中鍵切換改為 Active<->Suspended 雙向邏輯。
- Why: 使用者回報只能水平、移動受限卡住，並要求 3D 類型實作與 Chrome 式分頁壓縮。
- Deliverables:
  - `src/App/PixelShooterWindow.xaml.cs`
  - `src/App/MainWindow.xaml.cs`
  - `src/App/MainWindow.xaml`
- Commands:
  - `dotnet build src/App/GoodWeb.App.csproj`
  - `dotnet test tests/Core.Tests/GoodWeb.Core.Tests.csproj`
- Build/Test Result:
  - Build: success（0 warnings / 0 errors）
  - Test: pass（14/14）
- Manual Verification Steps:
  1. 射擊模式移動滑鼠，確認可上下左右瞄準（非僅水平），且不再因邊界卡住。
  2. 上方分頁開很多時，確認分頁寬度可壓縮（較接近 Chrome）。
  3. 在上方分頁中鍵：Active -> 凍結；再中鍵 -> 前台，確認可雙向切換。
- Monitoring Summary:
  - sampled pid: 無新增取樣來源
  - memory/cpu snapshot: 無變更
  - attribution note: 無變更
- Known Limitations touched: 無新增
- Rollback: 回退上述 3 檔與本 entry。

### [2026-02-10 12:45 UTC+8] Entry 29 - 修復中鍵凍結/前台切換 + 縮小網址列前往按鈕
- Scope: 中鍵在上方分頁與網頁區改為穩定雙向切換（凍結<->前台）；網址列「前往」按鈕縮小。
- Why: 使用者回報中鍵無法穩定切回前台，且前往按鈕過大。
- Deliverables:
  - `src/App/MainWindow.xaml.cs`
  - `src/App/MainWindow.xaml`
- Commands:
  - `dotnet build src/App/GoodWeb.App.csproj`
  - `dotnet test tests/Core.Tests/GoodWeb.Core.Tests.csproj`
- Build/Test Result:
  - Build: success（0 warnings / 0 errors）
  - Test: pass（14/14）
- Manual Verification Steps:
  1. 在上方分頁中鍵：若已凍結則切回前台；若前台則進入凍結（失敗時按既有 fallback）。
  2. 網頁區中鍵遇凍結狀態時可直接切回前台。
  3. 檢查網址列「前往」按鈕尺寸已縮小。
- Rollback: 回退上述 2 檔與本 entry。

### [2026-02-10 13:20 UTC+8] Entry 30 - 新增初始頁（可直接輸入網址開站）
- Scope: 在無分頁時顯示初始頁卡片，支援輸入網址後按 Enter/按鈕直接建立站點並開啟。
- Why: 使用者要求「初始頁」可直接輸入網址前往網站。
- Deliverables:
  - `src/App/MainWindow.xaml`
  - `src/App/MainWindow.xaml.cs`
- Commands:
  - `dotnet build src/App/GoodWeb.App.csproj`
  - `dotnet test tests/Core.Tests/GoodWeb.Core.Tests.csproj`
- Build/Test Result:
  - Build: success（0 warnings / 0 errors）
  - Test: pass（14/14）
- Manual Verification Steps:
  1. 在沒有任何網站分頁時，確認主畫面中央出現初始頁卡片。
  2. 在初始頁輸入網址，按 Enter 或「開啟網站」。
  3. 確認會建立新分頁並導覽到該網址，初始頁自動隱藏。
- Rollback: 回退上述 2 檔與本 entry。

### [2026-02-10 13:35 UTC+8] Entry 31 - 修復啟動崩潰（WPF 長度不支援百分比）
- Scope: 修復初始頁容器寬度設定導致的啟動期 XAML 解析失敗。
- Why: 使用者回報「開不了」，定位到 `MaxWidth="86%"` 在 WPF 非法。
- Deliverables:
  - `src/App/MainWindow.xaml`
- Commands:
  - `dotnet build src/App/GoodWeb.App.csproj`
  - `Start-Process src/App/bin/Debug/net8.0-windows/GoodWeb.App.exe`
- Build/Test Result:
  - Build: success（0 errors）
  - Runtime check: process running
- Manual Verification Steps:
  1. 啟動 App，確認不再於啟動即崩潰。
  2. 無分頁時可看到初始頁卡片。
- Rollback: 回退 `src/App/MainWindow.xaml` 與本 entry。

### [2026-02-10 13:55 UTC+8] Entry 32 - 初始頁支援關鍵字搜尋
- Scope: 初始頁輸入框支援「網址或關鍵字」；關鍵字會導向搜尋結果頁（DuckDuckGo）。
- Why: 使用者要求可搜索的初始頁。
- Deliverables:
  - `src/App/MainWindow.xaml`
  - `src/App/MainWindow.xaml.cs`
- Commands:
  - `dotnet build src/App/GoodWeb.App.csproj`
  - `dotnet test tests/Core.Tests/GoodWeb.Core.Tests.csproj`
- Build/Test Result:
  - Build: success（0 warnings / 0 errors）
  - Test: pass（14/14）
- Manual Verification Steps:
  1. 無分頁時，在初始頁輸入 `openai` 後按 Enter，確認會開啟搜尋結果頁。
  2. 輸入 `example.com` 後按 Enter，確認直接開啟該網址。
  3. 輸入 `https://example.com/path`，確認直接導覽網址。
- Rollback: 回退上述 2 檔與本 entry。

### [2026-02-10 14:20 UTC+8] Entry 33 - 網址列聚焦框 + 小型前往按鈕 + 頂部 + 初始頁分頁
- Scope: 網址輸入框聚焦高亮邊框；前往按鈕改為小單格；右上新增純 `+` 按鈕建立初始頁分頁。
- Why: 使用者要求網址列互動更清楚、前往按鈕更精簡、頂部新增快速初始頁入口。
- Deliverables:
  - `src/App/MainWindow.xaml`
  - `src/App/MainWindow.xaml.cs`
- Commands:
  - `dotnet build src/App/GoodWeb.App.csproj`
  - `dotnet test tests/Core.Tests/GoodWeb.Core.Tests.csproj`
- Build/Test Result:
  - Build: success（0 warnings / 0 errors）
  - Test: pass（14/14）
- Manual Verification Steps:
  1. 點網址輸入框，確認邊框變成高亮藍。
  2. 觀察「前往」按鈕為小單格（箭頭圖示），不再延伸。
  3. 點右上純 `+`，確認新增一個「初始頁」分頁。
- Rollback: 回退上述 2 檔與本 entry。

### [2026-02-10 15:35 UTC+8] Entry 34 - 分頁網站圖標 + 拖曳圖標預覽（Chrome 風格）
- Scope: 上方分頁顯示網站圖標（favicon）；分頁拖曳時顯示跟隨滑鼠的拖曳預覽（圖標 + 標題）。
- Why: 使用者要求分頁列更接近 Chrome，並且拖曳時要動態帶著圖標。
- Deliverables:
  - `src/App/ViewModels/SiteViewModel.cs`
  - `src/App/MainWindow.xaml`
  - `src/App/MainWindow.xaml.cs`
- Commands:
  - `dotnet build src/App/GoodWeb.App.csproj -v normal`
  - `dotnet test tests/Core.Tests/GoodWeb.Core.Tests.csproj -v minimal`
  - `Start-Process src/App/bin/Debug/net8.0-windows/GoodWeb.App.exe`
- Build/Test Result:
  - Build: success（0 warnings / 0 errors）
  - Test: pass（14/14）
  - Runtime check: process running
- Manual Verification Steps:
  1. 新增/開啟多個網站，確認分頁左側顯示各站 favicon。
  2. 拖曳任一分頁，確認滑鼠旁有「圖標 + 標題」拖曳預覽，並可完成重排。
  3. 放開拖曳後，拖曳預覽立即消失。
- Monitoring Summary:
  - sampled pid: 無新增採樣來源
  - memory/cpu snapshot: 無變更
  - attribution note: 無變更
- Known Limitations touched: 無新增
- Rollback: 回退上述 3 檔與本 entry。

### [2026-02-10 16:05 UTC+8] Entry 35 - 網址列內嵌前往箭頭 + 網站右鍵翻譯這一頁
- Scope: 將「前往」箭頭按鈕放進網址輸入框右側；在 WebView 內容區右鍵選單新增「翻譯這一頁」。
- Why: 使用者要求網址操作更直覺，並且在網站內右鍵可直接翻譯目前頁面。
- Deliverables:
  - `src/App/MainWindow.xaml`
  - `src/App/MainWindow.xaml.cs`
- Commands:
  - `dotnet build src/App/GoodWeb.App.csproj -v minimal`
  - `dotnet test tests/Core.Tests/GoodWeb.Core.Tests.csproj -v minimal`
- Build/Test Result:
  - Build: success（0 warnings / 0 errors）
  - Test: pass（14/14）
- Manual Verification Steps:
  1. 檢查網址列，確認箭頭按鈕已位於輸入框內右側。
  2. 在任一網站頁面內按右鍵，確認可看到「翻譯這一頁」。
  3. 點擊「翻譯這一頁」，確認會導向 Google Translate 翻譯頁。
- Monitoring Summary:
  - sampled pid: 無新增採樣來源
  - memory/cpu snapshot: 無變更
  - attribution note: 無變更
- Known Limitations touched: 無新增
- Rollback: 回退上述 2 檔與本 entry。

### [2026-02-10 16:35 UTC+8] Entry 36 - 分頁拖曳手感強化 + 中鍵凍結/前台修復 + 初始頁顯示條件修正
- Scope: 分頁拖曳改為整格可拖且加入明顯插入提示；中鍵切換凍結/前台加入復原路徑；初始頁在無站點或選中 `about:*` 分頁時顯示。
- Why: 使用者回報拖曳不易觸發且缺乏落點回饋、凍結後無法切回前台、初始頁無顯示。
- Deliverables:
  - `src/App/MainWindow.xaml`
  - `src/App/MainWindow.xaml.cs`
- Commands:
  - `dotnet build src/App/GoodWeb.App.csproj -v minimal`
  - `dotnet test tests/Core.Tests/GoodWeb.Core.Tests.csproj -v minimal`
  - `Start-Process src/App/bin/Debug/net8.0-windows/GoodWeb.App.exe`
- Build/Test Result:
  - Build: success（0 warnings / 0 errors）
  - Test: pass（14/14）
  - Runtime check: process running
- Manual Verification Steps:
  1. 用滑鼠左鍵在分頁任意位置拖曳，確認可拖動且目標分頁有明顯高亮與左右插入邊條。
  2. 中鍵點分頁：前台 -> 凍結（淺藍）；再中鍵 -> 前台。
  3. 開啟 `about:blank` 初始分頁時，中央初始頁輸入卡片可見。
  4. 凍結失敗時不再自動切黃色省記憶體，改為錯誤提示。
- Monitoring Summary:
  - sampled pid: 無新增採樣來源
  - memory/cpu snapshot: 無變更
  - attribution note: 無變更
- Known Limitations touched: 無新增
- Rollback: 回退上述 2 檔與本 entry。

### [2026-02-10 17:05 UTC+8] Entry 37 - 射擊控制修正（左鍵射擊 / 右鍵開設定）
- Scope: 射擊模式輸入控制修正為左鍵射擊、右鍵開設定（PauseOverlay），並同步更新畫面提示文案。
- Why: 使用者明確要求控制邏輯為「右鍵進設定，左鍵射擊」。
- Deliverables:
  - `src/App/PixelShooterWindow.xaml`
  - `src/App/PixelShooterWindow.xaml.cs`
- Commands:
  - `dotnet build src/App/GoodWeb.App.csproj -v minimal`
  - `dotnet test tests/Core.Tests/GoodWeb.Core.Tests.csproj -v minimal`
- Build/Test Result:
  - Build: success（0 warnings / 0 errors）
  - Test: pass（14/14）
- Manual Verification Steps:
  1. 進入射擊模式後左鍵點擊，確認觸發射擊（提示/命中狀態變化）。
  2. 右鍵點擊，確認開啟設定面板（PauseOverlay）。
  3. ESC 仍可切換暫停/繼續。
- Monitoring Summary:
  - sampled pid: 無新增採樣來源
  - memory/cpu snapshot: 無變更
  - attribution note: 無變更
- Known Limitations touched: 無新增
- Rollback: 回退上述 2 檔與本 entry。

### [2026-02-10 18:20 UTC+8] Entry 38 - 凍結路徑穩定化（stale/disposed 防護 + 一次重建重試 + 鎖路徑收斂）
- Scope: 針對 WebView2 disposed 導致無法凍結，補齊失效檢查、安全淘汰、一次重建重試、例外分類；並修正 ProcessFailed 復原死鎖風險與 Refresh/Navigate 競態路徑。
- Why: 日誌持續出現 `CoreWebView2 members cannot be accessed after the WebView2 control is disposed.`，導致凍結失敗與狀態顏色不一致。
- Deliverables:
  - `src/App/MainWindow.xaml.cs`
  - `src/Platform/WebView/WebViewLifecycleService.cs`
  - `src/Platform/Logging/DiagnosticEvent.cs`
- Commands:
  - `dotnet build src/App/GoodWeb.App.csproj -v minimal`
  - `dotnet test tests/Core.Tests/GoodWeb.Core.Tests.csproj -v minimal`
- Build/Test Result:
  - Build: success（0 warnings / 0 errors）
  - Test: pass（14/14）
- Manual Verification Steps:
  1. 連續對同站點中鍵切換（前台 <-> 凍結）30 次，確認不再出現 disposed 失敗 toast。
  2. 若發生凍結失敗，檢查 `events.jsonl`：應出現 `stale-webview-evicted` + `suspend-retry-recreate`（最多一次），而不是無限重試。
  3. ProcessFailed 模擬復原時，確認 UI 不會卡住（避免同鎖重入）。
- Monitoring Summary:
  - 日誌新增欄位：`webViewInstanceId`、`exceptionKind`（不含頁面內容）
  - errorKind 分類：`DisposedInvalidOperation / RpcDisconnectedCom / SuspendReturnedFalse / Unknown`
- Known Limitations touched:
  - `LIM-001`（WebView2 `TrySuspendAsync` best-effort，可能被隱式喚醒）
- Rollback: 回退上述 3 檔與本 entry。

### [2026-02-10 18:40 UTC+8] Entry 39 - 凍結軟重試（TrySuspendAsync false）
- Scope: 在凍結轉移 (`Suspended`) 路徑加入短延遲軟重試，降低 `TrySuspendAsync returned false` 導致的表面凍結失敗。
- Why: 依使用者回報與 logs，disposed 重建後仍有 `SuspendReturnedFalse`，需要在同站點鎖內做短時間再嘗試。
- Deliverables:
  - `src/App/MainWindow.xaml.cs`
- Commands:
  - `dotnet build src/App/GoodWeb.App.csproj -v minimal`
  - `dotnet test tests/Core.Tests/GoodWeb.Core.Tests.csproj -v minimal`
- Build/Test Result:
  - Build: success（0 warnings / 0 errors）
  - Test: pass（14/14）
- Manual Verification Steps:
  1. 對同一分頁快速連續中鍵切換 20 次，觀察凍結成功率是否提升。
  2. 檢查 `events.jsonl`：`suspend-retry-soft` 可出現，但同一次操作最多 2 次軟重試。
  3. 若仍失敗，應有清楚 `SuspendReturnedFalse` 記錄，不會無限重建。
- Monitoring Summary:
  - 新增 action: `suspend-retry-soft`
  - 使用同站點鎖，不允許凍結/導覽並發插入
- Rollback: 回退 `src/App/MainWindow.xaml.cs` 與本 entry。

### [2026-02-10 19:10 UTC+8] Entry 40 - 初始頁/提示覆蓋修正 + 中鍵分頁不切換 + lock 釋放
- Scope: 修正初始頁在 WebView 上層顯示、Toast 與狀態點不再被網站覆蓋；中鍵對分頁僅切換該分頁狀態不改當前選中；補上 site lock 清理與 URL 列關鍵字搜尋 fallback。
- Why: 使用者回報初始頁會灰掉、提示/狀態被網站蓋住、中鍵會切換到該網站。
- Deliverables:
  - `src/App/MainWindow.xaml`
  - `src/App/MainWindow.xaml.cs`
- Commands:
  - `dotnet build src/App/GoodWeb.App.csproj -v minimal`
  - `dotnet test tests/Core.Tests/GoodWeb.Core.Tests.csproj -v minimal`
  - `Start-Process src/App/bin/Debug/net8.0-windows/GoodWeb.App.exe`
- Build/Test Result:
  - Build: success（0 warnings / 0 errors）
  - Test: pass（14/14）
  - Runtime check: process running
- Manual Verification Steps:
  1. 新增初始頁分頁，確認初始卡片穩定顯示，不會被 WebView 灰蓋。
  2. 觸發任一 Toast 與右上狀態點，確認永遠在網站上層。
  3. 對未選中的分頁按中鍵，確認不切到該分頁，但該分頁狀態可切換凍結/前台。
  4. 關閉大量分頁後重複操作，確認無 lock 累積異常。
- Monitoring Summary:
  - Overlay 類型改為 Popup（避免 WPF/Win32 airspace 被 WebView 蓋住）
  - site lock 在移除分頁與關窗時會 Dispose
- Rollback: 回退上述 2 檔與本 entry。

### [2026-02-10 19:25 UTC+8] Entry 41 - 初始頁輸入穩定化（IME）+ 顯示卡住修正
- Scope: 修正初始頁卡片偶發持續顯示與中文輸入跑到左上角問題。
- Why: 使用者回報初始頁輸入時 IME 組字位置錯誤，且初始頁有時無法按預期關閉。
- Deliverables:
  - `src/App/MainWindow.xaml`
  - `src/App/MainWindow.xaml.cs`
- Commands:
  - `dotnet build src/App/GoodWeb.App.csproj -v minimal`
  - `dotnet test tests/Core.Tests/GoodWeb.Core.Tests.csproj -v minimal`
  - `Start-Process src/App/bin/Debug/net8.0-windows/GoodWeb.App.exe`
- Build/Test Result:
  - Build: success（0 warnings / 0 errors）
  - Test: pass（14/14）
  - Runtime check: process running
- Manual Verification Steps:
  1. 在初始頁輸入框切到中文輸入法，確認組字顯示在輸入框位置而非左上角。
  2. 從初始頁輸入網址開啟網站，確認初始頁卡片立即收合。
  3. 導航完成後再次檢查初始頁不會殘留顯示。
- Monitoring Summary:
  - 初始頁 popup 改為 `AllowsTransparency=False`（IME 位置修正）
  - 導航流程與 NavigationCompleted 都會刷新初始頁可見性
- Rollback: 回退上述 2 檔與本 entry。

### [2026-02-10 19:40 UTC+8] Entry 42 - 拖曳殘留框清除 + 失焦隱藏初始頁浮層
- Scope: 修正分頁拖曳後殘留框；修正初始頁浮層在切到其他程式時覆蓋外部視窗。
- Why: 使用者回報拖拉框殘留、初始頁輸入框在切換到其他程式時仍浮在最上層。
- Deliverables:
  - `src/App/MainWindow.xaml`
  - `src/App/MainWindow.xaml.cs`
- Commands:
  - `dotnet build src/App/GoodWeb.App.csproj -v minimal`
  - `dotnet test tests/Core.Tests/GoodWeb.Core.Tests.csproj -v minimal`
  - `Start-Process src/App/bin/Debug/net8.0-windows/GoodWeb.App.exe`
- Build/Test Result:
  - Build: success（0 warnings / 0 errors）
  - Test: pass（14/14）
  - Runtime check: process running
- Manual Verification Steps:
  1. 拖曳分頁並在空白處放開，確認分頁列不會殘留藍色拖曳框。
  2. 初始頁開啟時切到其他程式，確認初始頁浮層不會覆蓋其他程式。
  3. 回到本程式後，初始頁浮層按條件恢復顯示（無站點/about/unplugged）。
- Monitoring Summary:
  - 新增視窗 Activated/Deactivated 事件控制 overlay popup 可見性。
  - 拖曳結束會全量重置分頁 drop visual。
- Rollback: 回退上述 2 檔與本 entry。

### [2026-02-10 19:50 UTC+8] Entry 43 - 初始頁回到前景不復原修正
- Scope: 修正從其他程式切回後初始頁輸入框不自動恢復顯示。
- Why: `_isInitialPopupVisible` 快取值在失焦關閉 popup 後未重置，回前景被 early-return 擋住。
- Deliverables:
  - `src/App/MainWindow.xaml.cs`
- Commands:
  - `dotnet build src/App/GoodWeb.App.csproj -v minimal`
  - `dotnet test tests/Core.Tests/GoodWeb.Core.Tests.csproj -v minimal`
- Build/Test Result:
  - Build: success（0 warnings / 0 errors）
  - Test: pass（14/14）
- Manual Verification Steps:
  1. 顯示初始頁後切去其他程式，再切回，確認初始頁輸入框會恢復顯示。
  2. 切換多次前景/背景，確認不再偶發消失。
- Rollback: 回退上述檔案與本 entry。

### [2026-02-10 20:00 UTC+8] Entry 44 - 上方分頁拖拉欄移除（改分頁壓縮）
- Scope: 移除上方分頁列水平拖拉/捲動欄，改為分頁寬度壓縮顯示。
- Why: 使用者回報網站列表仍出現拖拉欄，影響視覺與操作。
- Deliverables:
  - `src/App/MainWindow.xaml`
  - `src/App/MainWindow.xaml.cs`
- Commands:
  - `dotnet build src/App/GoodWeb.App.csproj -v minimal`
  - `dotnet test tests/Core.Tests/GoodWeb.Core.Tests.csproj -v minimal`
- Build/Test Result:
  - Build: success（0 warnings / 0 errors）
  - Test: pass（14/14）
- Manual Verification Steps:
  1. 開啟大量分頁，確認上方不再出現可拖動的水平捲動欄。
  2. 分頁會自動壓縮寬度（最小寬 18）而非出現拖拉欄。
- Rollback: 回退上述 2 檔與本 entry。

### [2026-02-10 20:35 UTC+8] Entry 45 - Chrome 匯出導入 + 固定分頁縮小（Chrome 風格）
- Scope: 支援直接匯入 Chrome `bookmarks.html` 並一次開啟；固定分頁改為圖示優先的窄分頁。
- Why: 使用者提供 `ChromeBookExport/bookmarks_2026_2_10.html`，要求一鍵導入與 Chrome 近似固定分頁外觀。
- Deliverables:
  - `src/App/MainWindow.xaml`
  - `src/App/MainWindow.xaml.cs`
- Commands:
  - `dotnet build src/App/GoodWeb.App.csproj -v minimal`
  - `dotnet test tests/Core.Tests/GoodWeb.Core.Tests.csproj -v minimal`
- Build/Test Result:
  - Build: success（0 warnings / 0 errors）
  - Test: pass（14/14）
- Manual Verification Steps:
  1. 點「設定 > 匯入並全部開啟」，選擇 `ChromeBookExport/bookmarks_2026_2_10.html`，確認大量站點可一次開啟。
  2. 固定任一分頁，確認該分頁縮成窄格（圖示為主、不顯示標題）。
  3. 取消固定後，分頁恢復一般寬度。
- Monitoring Summary:
  - 匯入流程新增 HTML 解析：萃取 `<A HREF="...">Title</A>`，去重後送入既有批次開站流程。
  - 檔案選擇器預設會優先指向 `ChromeBookExport` 目錄（若存在）。
- Rollback: 回退上述 2 檔與本 entry。

### [2026-02-10 20:50 UTC+8] Entry 46 - 分頁列空白區可拖曳視窗
- Scope: 讓上方網站分頁列中「沒有網站格」的空白區也能拖動整個程式視窗。
- Why: 使用者要求在分頁列空白區（非分頁卡片）可直接拖曳視窗。
- Deliverables:
  - `src/App/MainWindow.xaml`
  - `src/App/MainWindow.xaml.cs`
- Commands:
  - `dotnet build src/App/GoodWeb.App.csproj -v minimal`
  - `dotnet test tests/Core.Tests/GoodWeb.Core.Tests.csproj -v minimal`
- Build/Test Result:
  - Build: success（0 warnings / 0 errors）
  - Test: pass（14/14）
- Manual Verification Steps:
  1. 開多個分頁後，點上方分頁列右側空白處並拖動，確認視窗可移動。
  2. 點分頁卡片本體時，不會誤觸整窗拖曳（仍可正常分頁操作）。
  3. 在空白區雙擊，確認可最大化/還原（與標題列一致）。
- Rollback: 回退上述 2 檔與本 entry。

### [2026-02-10 21:00 UTC+8] Entry 47 - 分頁列滑鼠滾輪水平捲動（隱藏捲動條）
- Scope: 上方網站分頁列表支援滑鼠滾輪水平捲動，且不顯示拖曳/捲動條。
- Why: 使用者要求在分頁列上可用滑鼠滾輪切換分頁區段，同時維持無拖曳條畫面。
- Deliverables:
  - `src/App/MainWindow.xaml`
  - `src/App/MainWindow.xaml.cs`
- Commands:
  - `dotnet build src/App/GoodWeb.App.csproj -v minimal`
  - `dotnet test tests/Core.Tests/GoodWeb.Core.Tests.csproj -v minimal`
- Build/Test Result:
  - Build: success（0 warnings / 0 errors）
  - Test: pass（14/14）
- Manual Verification Steps:
  1. 開啟大量分頁，將游標放在上方分頁列後滾動滾輪，確認分頁列可左右移動。
  2. 確認上方仍不顯示水平捲動條。
  3. 分頁本身拖曳重排與中鍵功能仍可正常使用。
- Rollback: 回退上述 2 檔與本 entry。

### [2026-02-10 21:08 UTC+8] Entry 48 - 射擊模式目標圖標改為上下分布
- Scope: 修正射擊模式網站目標圖標擠成單排，改為多層（上中下）立體分布。
- Why: 使用者回報射擊模式目標圖標「一整排擠在一起」，不利瞄準與辨識。
- Deliverables:
  - `src/App/PixelShooterWindow.xaml.cs`
- Commands:
  - `dotnet build src/App/GoodWeb.App.csproj -v minimal`
  - `dotnet test tests/Core.Tests/GoodWeb.Core.Tests.csproj -v minimal`
- Build/Test Result:
  - Build: success（0 warnings / 0 errors）
  - Test: pass（14/14）
- Manual Verification Steps:
  1. 開啟射擊模式並準備多個網站目標，確認目標分布在上/中/下不同高度，而非同一水平線。
  2. 左右轉向時，目標仍保有前後層次（深度）而不擠在平面。
- Rollback: 回退上述檔案與本 entry。

### [2026-02-10 21:16 UTC+8] Entry 49 - 射擊模式大量站點（約40）加大間距
- Scope: 針對大量站點時目標過密，調整 3D 佈局為更寬間距與更多垂直層。
- Why: 使用者回報約 40 個網站時仍太擠，要求「排更開」。
- Deliverables:
  - `src/App/PixelShooterWindow.xaml.cs`
- Commands:
  - `dotnet build src/App/GoodWeb.App.csproj -v minimal`
  - `dotnet test tests/Core.Tests/GoodWeb.Core.Tests.csproj -v minimal`
- Build/Test Result:
  - Build: success（0 warnings / 0 errors）
  - Test: pass（14/14）
- Manual Verification Steps:
  1. 開啟約 40 個網站後進入射擊模式，確認目標橫向與縱向間距明顯拉開。
  2. 檢查佈局已自動切到 5 欄 × 4 層，並保持前後深度分離。
- Rollback: 回退上述檔案與本 entry。

### [2026-02-10 21:24 UTC+8] Entry 50 - 射擊模式進入卡頓優化
- Scope: 降低射擊模式「剛進入」與大量目標時的卡頓感。
- Why: 使用者回報進入射擊模式有延遲、卡一下。
- Deliverables:
  - `src/App/PixelShooterWindow.xaml.cs`
- Commands:
  - `dotnet build src/App/GoodWeb.App.csproj -v minimal`
  - `dotnet test tests/Core.Tests/GoodWeb.Core.Tests.csproj -v minimal`
- Build/Test Result:
  - Build: success（0 warnings / 0 errors）
  - Test: pass（14/14）
- Manual Verification Steps:
  1. 進入射擊模式，觀察首幀是否更快出現、主觀卡頓是否下降。
  2. 開啟 30+ 站點後進入射擊模式，確認仍可流暢移動與射擊。
- Monitoring Summary:
  - 首幀改為 `DispatcherPriority.ContextIdle` 啟動，先讓視窗呈現再進入重繪。
  - 目標數 >= 24 時自動切換較輕渲染節奏（24ms）。
  - 大量目標改精簡卡片內容，減少每幀 UI element 建立成本。
- Rollback: 回退上述檔案與本 entry。

### [2026-02-10 21:34 UTC+8] Entry 51 - Google 登入中心（持久登入導向）
- Scope: 在設定新增「Google 登入中心」按鈕，一鍵開啟 Google 帳號登入頁並導向可持久化模式。
- Why: 使用者希望簡單登入 Google，且重開後仍保持登入直到 session 過期。
- Deliverables:
  - `src/App/MainWindow.xaml`
  - `src/App/MainWindow.xaml.cs`
- Commands:
  - `dotnet build src/App/GoodWeb.App.csproj -v minimal`
  - `dotnet test tests/Core.Tests/GoodWeb.Core.Tests.csproj -v minimal`
- Build/Test Result:
  - Build: success（0 warnings / 0 errors）
  - Test: pass（14/14）
- Manual Verification Steps:
  1. 開啟「設定 > 開啟登入中心」，確認自動開啟 `https://accounts.google.com/` 分頁。
  2. 若原本不是 SharedProfile，確認會自動切到 SharedProfile 並提示。
  3. 登入 Google 後關閉程式再開，確認仍維持登入（直到服務端 session 到期）。
- Security Notes:
  - 未做任何帳密注入或頁面內容擷取；僅使用 WebView2 原生 cookie/profile。
- Rollback: 回退上述 2 檔與本 entry。

### [2026-02-10 21:45 UTC+8] Entry 52 - 射擊模式圖標/連發 + 主畫面登入與工具列清理
- Scope: 完成使用者提出的 5 項調整（射擊圖標、全自動射擊、網址列右側按鍵移除、初始頁預設值、登入與圖標視覺修正）。
- Why: 提升實際操作一致性與視覺品質，避免覆蓋目前網站與不必要 UI 干擾。
- Deliverables:
  - `src/App/Models/SiteCombatSnapshot.cs`
  - `src/App/PixelShooterWindow.xaml`
  - `src/App/PixelShooterWindow.xaml.cs`
  - `src/App/MainWindow.xaml`
  - `src/App/MainWindow.xaml.cs`
- Commands:
  - `dotnet build src/App/GoodWeb.App.csproj -v minimal`
  - `dotnet test tests/Core.Tests/GoodWeb.Core.Tests.csproj -v minimal`
- Build/Test Result:
  - Build: success（0 warnings / 0 errors）
  - Test: pass（14/14）
- Manual Verification Steps:
  1. 射擊模式內每個網站目標有網站圖標，左鍵按住可連發（放開即停止）。
  2. 網址列右側不再顯示「前台/凍結/卸載」三個按鍵。
  3. 初始頁輸入框預設為空，不自動帶入 Google 網址。
  4. 點設定中的 Google 登入會開新分頁，不覆蓋當前網站分頁。
  5. 上方網站列圖標不再有外框方格，改為純圖標圓形顯示。
- Rollback: 回退上述 5 檔與本 entry。

### [2026-02-10 22:03 UTC+8] Entry 53 - 射擊模式目標改為多層上下分布（40 站優化）
- Scope: 調整射擊模式目標的 3D 排列，避免大量站點時擠成單排。
- Why: 使用者回報目標過度集中、上下分布不明顯。
- Deliverables:
  - `src/App/PixelShooterWindow.xaml.cs`
- Commands:
  - `dotnet build src/App/GoodWeb.App.csproj --no-restore -v minimal`
- Build/Test Result:
  - Build: success（0 warnings / 0 errors）
- Manual Verification Steps:
  1. 開啟 30~40 個網站後進入射擊模式。
  2. 確認目標在上中下與前後深度都有分層，不再壓成單列。
  3. 轉動視角時可見不同高度目標。
- Rollback: 回退 `src/App/PixelShooterWindow.xaml.cs` 與本 entry。

### [2026-02-10 22:22 UTC+8] Entry 54 - 射擊模式網站圖標修復與灰階預設圖標
- Scope: 修復射擊模式目標圖標不顯示，並在無 favicon 時使用 `logoNocolor` 灰階圖標。
- Why: 使用者回報射擊模式看不到網站圖標，且希望無圖標時有一致預設圖示。
- Deliverables:
  - `src/App/GoodWeb.App.csproj`
  - `src/App/Assets/LogoNocolor.png`
  - `src/App/Models/SiteCombatSnapshot.cs`
  - `src/App/MainWindow.xaml.cs`
  - `src/App/PixelShooterWindow.xaml.cs`
- Commands:
  - `dotnet build src/App/GoodWeb.App.csproj --no-restore -v minimal`
  - `dotnet test tests/Core.Tests/GoodWeb.Core.Tests.csproj --no-restore -v minimal`
- Build/Test Result:
  - Build: success（0 warnings / 0 errors）
  - Test: pass（14/14）
- Manual Verification Steps:
  1. 進入射擊模式，確認目標卡片優先顯示網站 favicon。
  2. 對沒有 favicon 的站點，確認改顯示灰階預設圖（LogoNocolor）。
  3. 斷網或 favicon URL 無法載入時，仍可穩定顯示灰階預設圖。
- Rollback: 回退上述檔案與本 entry。

### [2026-02-10 22:31 UTC+8] Entry 55 - nocolor 預設圖標裁切修正（避免圖標過小）
- Scope: 修正射擊模式無 favicon fallback 圖標顯示過小問題。
- Why: `logoNocolor` 原圖透明邊界過大，實際像素區塊太小。
- Deliverables:
  - `src/App/Assets/LogoNocolorDisplay.png`（裁切透明邊界後版本）
  - `src/App/GoodWeb.App.csproj`
  - `src/App/PixelShooterWindow.xaml.cs`
- Commands:
  - `dotnet build src/App/GoodWeb.App.csproj --no-restore -v minimal`
  - `dotnet test tests/Core.Tests/GoodWeb.Core.Tests.csproj --no-restore -v minimal`
- Build/Test Result:
  - Build: success（0 warnings / 0 errors）
  - Test: pass（14/14）
- Manual Verification Steps:
  1. 在射擊模式命中無 favicon 的站點，確認顯示灰階 logo 且尺寸正常。
  2. 與先前版本相比，不再只顯示中心很小一塊像素。
- Rollback: 回退上述檔案與本 entry。

### [2026-02-10 22:44 UTC+8] Entry 56 - favicon 顯示鏈路修正 + 無圖標灰階 fallback + 圖標尺寸放大
- Scope: 修正網站與射擊模式圖標顯示，並將無圖標站點統一使用灰階 logo fallback。
- Why: 使用者回報 favicon 未顯示、全部變灰階，且 fallback 圖示過小。
- Deliverables:
  - `src/App/ViewModels/SiteViewModel.cs`
  - `src/App/MainWindow.xaml.cs`
  - `src/App/MainWindow.xaml`
  - `src/App/PixelShooterWindow.xaml.cs`
  - `src/App/Assets/LogoNocolorDisplay.png`（重新以 alpha threshold 裁切）
- Commands:
  - `dotnet build src/App/GoodWeb.App.csproj --no-restore -v minimal`
  - `dotnet test tests/Core.Tests/GoodWeb.Core.Tests.csproj --no-restore -v minimal`
- Build/Test Result:
  - Build: success（0 warnings / 0 errors）
  - Test: pass（14/14）
- Manual Verification Steps:
  1. 開啟多個網站後，確認上方網站列可顯示 favicon。
  2. 對無 favicon 網站，確認顯示灰階 LogoNocolorDisplay。
  3. 進入射擊模式，確認目標圖標可顯示 favicon；無圖標時使用灰階 fallback，且尺寸明顯放大。
- Rollback: 回退上述檔案與本 entry。

### [2026-02-10 22:53 UTC+8] Entry 57 - favicon 真實取得修正與列表/射擊模式一致 fallback
- Scope: 修正網站列表與射擊模式 favicon 來源，確保有圖標站點可顯示、無圖標站點固定顯示灰階預設圖。
- Why: 使用者回報射擊模式全灰階、列表部分網站圖標失效、無圖標網站未套用灰階預設。
- Deliverables:
  - `src/App/ViewModels/SiteViewModel.cs`
  - `src/App/MainWindow.xaml.cs`
  - `src/App/MainWindow.xaml`
- Commands:
  - `dotnet build src/App/GoodWeb.App.csproj --no-restore -v minimal`
  - `dotnet test tests/Core.Tests/GoodWeb.Core.Tests.csproj --no-restore -v minimal`
- Build/Test Result:
  - Build: success（0 warnings / 0 errors）
  - Test: pass（14/14）
- Manual Verification Steps:
  1. 開啟有 favicon 的網站（如 YouTube/GitHub）後，確認上方分頁顯示實際網站圖標。
  2. 開啟無 favicon 或 about 頁，確認顯示灰階預設圖標。
  3. 進入射擊模式，確認目標圖標與分頁圖標一致，不再全部灰階。
- Rollback: 回退上述檔案與本 entry。

### [2026-02-10 23:02 UTC+8] Entry 58 - favicon 問題二次修正（開機預抓、快取、防消失）
- Scope: 針對「射擊模式多數灰階 / 列表圖標失效 / 需手動刷新才出圖標」做完整修正。
- Why: 目前 favicon 更新過度依賴站點已載入，且失敗時會覆蓋成預設圖導致圖標消失。
- Deliverables:
  - `src/App/MainWindow.xaml.cs`
  - `src/App/ViewModels/SiteViewModel.cs`
- Changes:
  - 新增 favicon 背景預抓（不載入網站頁面）與本機快取流程。
  - 啟動恢復站點後自動預抓所有站點圖標；新增/初始頁開站/網址導覽時也會觸發預抓。
  - `UpdateSiteFaviconAsync` 改為：成功才覆蓋；失敗不再把既有圖標洗回灰階。
  - 移除 WebView 建立時強制把 `FaviconSource` 設回 default 的邏輯（修正圖標消失）。
  - 拖曳預覽圖標載入保留 fallback，避免空白。
- Commands:
  - `dotnet build src/App/GoodWeb.App.csproj --no-restore -v minimal`
  - `dotnet test tests/Core.Tests/GoodWeb.Core.Tests.csproj --no-restore -v minimal`
- Build/Test Result:
  - Build: success（0 warnings / 0 errors）
  - Test: pass（14/14）
- Manual Verification Steps:
  1. 重開程式後，不點開網站，觀察上方網站列是否逐步出現 favicon。
  2. 無 favicon 的網站應維持灰階預設圖，不應空白。
  3. 進入射擊模式，應與網站列圖標一致；不應再全部灰階。
  4. 已出現的圖標在站點導覽後不應無故消失。
- Rollback: 回退上述檔案與本 entry。

### [2026-02-10 23:08 UTC+8] Entry 59 - favicon 穩定化（開機預抓 + 不覆蓋既有圖標）
- Scope: 針對「射擊模式仍大量灰階、列表圖標有時消失、需手動刷新才出圖標」做二次修正。
- Deliverables:
  - `src/App/MainWindow.xaml.cs`
  - `src/App/ViewModels/SiteViewModel.cs`
- Changes:
  - 新增開機與新增/導覽時的 favicon 預抓任務（不載入網站頁面）。
  - favicon 預抓支援兩路來源：Google S2 + 站點 `/favicon.ico`，成功後寫入本機快取。
  - `UpdateSiteFaviconAsync` 改為「成功才覆蓋」：避免網站導覽後把既有圖標洗掉。
  - 移除建立 WebView 時強制回寫 default favicon 的動作。
  - `SiteViewModel.Url` setter 改為僅在目前是空/預設圖時才重設 favicon，避免已解析圖標被覆蓋。
- Commands:
  - `dotnet build src/App/GoodWeb.App.csproj --no-restore -v minimal`
  - `dotnet test tests/Core.Tests/GoodWeb.Core.Tests.csproj --no-restore -v minimal`
- Build/Test Result:
  - Build: success（0 warnings / 0 errors）
  - Test: pass（14/14）
- Manual Verification Steps:
  1. 重開程式後先不點開網站，觀察網站列圖標是否逐步補齊。
  2. 射擊模式中確認與網站列圖標一致，不再全部灰階。
  3. 導覽/切站後圖標不應無故消失；無圖標站維持灰階預設圖。
- Rollback: 回退上述檔案與本 entry。

### [2026-02-10 23:16 UTC+8] Entry 60 - 射擊命中只改狀態不自動跳轉網站
- Scope: 修正射擊模式命中站點時會強制切換到該站點的行為。
- Why: 使用者要求射擊命中後僅套用狀態（前台/凍結/省記憶體），不影響目前正在看的頁面。
- Deliverables:
  - `src/App/MainWindow.xaml.cs`
- Changes:
  - 在 `TransitionSiteAsync` 新增 `shouldRevealInForeground` 判斷。
  - 針對 `reason` 為 `combat-*` 的 `Active` 轉移，僅更新狀態與日誌，不執行 `ShowSelectedWebView`。
  - 非射擊來源（工具列、右鍵選單、一般導覽）維持原本切頁行為。
- Commands:
  - `dotnet build src/App/GoodWeb.App.csproj --no-restore -v minimal`
  - `dotnet test tests/Core.Tests/GoodWeb.Core.Tests.csproj --no-restore -v minimal`
- Build/Test Result:
  - Build: success（0 warnings / 0 errors）
  - Test: pass（14/14）
- Manual Verification Steps:
  1. 開啟至少兩個網站並停留在 A。
  2. 進入射擊模式，命中 B（含切 Active 與切凍結）。
  3. 確認 A 不會被切走，僅 B 狀態變更。
- Rollback: 回退 `src/App/MainWindow.xaml.cs` 與本 entry。

### [2026-02-11 00:03 UTC+8] Entry 61 - 關閉後重開同站可選擇沿用舊 Profile（Cookie/Session）
- Scope: `IsolatedPerSite` 下新增「同站重開可選擇沿用既有 profile」流程。
- Why: 目前關閉分頁後重開同網址會生成新 SiteId，導致新 profile、登入狀態不延續。
- Deliverables:
  - `src/Core/Settings/AppSettings.cs`
  - `src/App/MainWindow.xaml.cs`
- Changes:
  - 新增設定欄位 `ClosedSiteProfileBindings`（`workspace|origin -> siteId`）。
  - 關閉分頁成功後記錄該站 profile 對應（僅 `IsolatedPerSite` 且 http/https）。
  - 新增網站（含初始頁開站）時，若偵測到同站舊 profile，彈窗讓使用者選擇：
    - 是：沿用舊 profile（保留 cookie/session）
    - 否：建立新 profile
    - 取消：不開啟
  - 若舊 profile 路徑不存在，會自動清理失效對應，避免錯配。
- Commands:
  - `dotnet build src/App/GoodWeb.App.csproj --no-restore -v minimal`
  - `dotnet test tests/Core.Tests/GoodWeb.Core.Tests.csproj --no-restore -v minimal`
- Build/Test Result:
  - Build: success（0 warnings / 0 errors）
  - Test: pass（14/14）
- Manual Verification Steps:
  1. 切換 `IsolatedPerSite`。
  2. 開啟並登入某網站（如 Twitch），再關閉該分頁。
  3. 重新用相同站點開新分頁，選擇「是（沿用舊 Profile）」。
  4. 確認登入狀態延續。
  5. 再關閉重開一次並選「否」，確認會是新登入狀態。
- Rollback: 回退上述檔案與本 entry。

### [2026-02-12 19:07 UTC+8] Entry 62 - 建立「極度詳盡執行清單」與自動核對勾選/報告
- Scope: 依需求建立單一權威執行清單，並加入自動核對機制（自動勾選 + 產生報告）。
- Deliverables:
  - `docs/執行清單.md`
  - `scripts/verify-checklist.ps1`
  - `docs/執行清單_自動檢驗報告.md`
- Changes:
  - 新增 `docs/執行清單.md`：
    - 鎖定原始需求 `R001~R016`、Scope Guard、Phase Gate、Auto Gate、Manual Gate、DoD、每輪模板。
    - 明確規定後續開發必須依本清單流程執行。
  - 新增 `scripts/verify-checklist.ps1`：
    - 自動檢驗 `A001~A012`。
    - 依檢驗結果自動更新 `docs/執行清單.md` 中 `<!-- AUTO:Ax -->` 對應核取框。
    - 輸出 `docs/執行清單_自動檢驗報告.md`（含摘要、失敗詳情、結論）。
  - 修正腳本健壯性：
    - 移除 A005 對 docs 掃描造成的誤判（改為僅掃 src/tests 代碼與專案檔）。
    - 修正 `PASS/FAIL` 計數在單一失敗案例顯示空值的問題。
- Commands:
  - `powershell -ExecutionPolicy Bypass -File .\scripts\verify-checklist.ps1`
- Build/Test Result:
  - Build: 由自動核對 A008 驗證通過。
  - Test: A009 在本環境失敗（`NU1301`，無法連線 `https://api.nuget.org/v3/index.json`）。
- Auto Checklist Result:
  - Report: `docs/執行清單_自動檢驗報告.md`
  - Pass: 11
  - Fail: 1（A009）
- Manual Verification Steps:
  1. 開啟 `docs/執行清單.md`，確認 `A001~A012` 已由腳本自動勾選/取消。
  2. 開啟 `docs/執行清單_自動檢驗報告.md`，確認表格、失敗詳情、結論完整。
  3. 在可連網環境重跑腳本，確認 A009 可轉為通過。
- Known Limitations:
  - 目前執行環境受網路限制，無法存取 NuGet，導致測試還原失敗（A009）。
- Rollback:
  - 回退 `docs/執行清單.md`、`scripts/verify-checklist.ps1`、`docs/執行清單_自動檢驗報告.md`，以及本 entry。

### [2026-02-12 19:15 UTC+8] Entry 63 - 優化 A009 測試 Gate（離線穩定模式）
- Scope: 修正自動核對中 A009 在受限網路環境下的誤失敗，維持「不 restore、不 build」的穩定測試驗證。
- Deliverables:
  - `scripts/verify-checklist.ps1`
  - `docs/執行清單.md`
  - `docs/執行清單_自動檢驗報告.md`
- Changes:
  - 將 A009 測試命令從：
    - `dotnet test tests/Core.Tests/GoodWeb.Core.Tests.csproj --no-restore -v minimal`
  - 調整為：
    - `dotnet test tests/Core.Tests/GoodWeb.Core.Tests.csproj --no-build --no-restore -v minimal`
  - 同步更新執行清單內 A009 命令文字，避免規格與腳本不一致。
- Commands:
  - `dotnet test tests/Core.Tests/GoodWeb.Core.Tests.csproj --no-build --no-restore -v minimal`
  - `powershell -ExecutionPolicy Bypass -File .\scripts\verify-checklist.ps1`
- Build/Test Result:
  - Build: 由自動核對 A008 驗證通過。
  - Test: 14/14 通過（本機離線可重現）。
- Auto Checklist Result:
  - Report: `docs/執行清單_自動檢驗報告.md`
  - Pass: 12
  - Fail: 0
- Manual Verification Steps:
  1. 執行 `powershell -ExecutionPolicy Bypass -File .\scripts\verify-checklist.ps1`。
  2. 確認 `docs/執行清單.md` 的 `A001~A012` 皆為 `[x]`。
  3. 開啟 `docs/執行清單_自動檢驗報告.md`，確認顯示 `PASS 12 / FAIL 0`。
- Known Limitations:
  - A009 依賴既有已建置測試輸出；若先清空 `bin/obj`，需先建置再執行核對腳本。
- Rollback:
  - 回退上述檔案與本 entry。

### [2026-02-12 21:04 UTC+8] Entry 64 - 依「優化需求」產出完整嚴謹《優化方案.md》
- Scope: 深度分析 `docs/優化需求.txt` 並形成可執行、可驗收、可回滾的整體優化方案文檔。
- Deliverables:
  - `docs/優化方案.md`
  - `docs/執行清單_自動檢驗報告.md`（重跑更新）
- Changes:
  - 新增 `docs/優化方案.md`，內容覆蓋：
    - 來源文檔 0~11 節的逐段合理性判定與補強點。
    - 現況量化證據（MainWindow 規模、責任密度）。
    - 目標架構、Failure Matrix（K1~K6）、隔離策略契約、Telemetry-first 落地規範。
    - 分階段執行路徑（O0~O6）、驗收矩陣、回滾策略。
    - 副作用與 trade-off、對「每視窗資源占用優化」的正負向影響分析與控制措施。
    - 追蹤矩陣（優化需求章節 -> 本方案章節）。
- Commands:
  - `powershell -ExecutionPolicy Bypass -File .\scripts\verify-checklist.ps1`
- Build/Test Result:
  - Build/Test: 由自動核對腳本包含驗證，結果通過。
- Auto Checklist Result:
  - Report: `docs/執行清單_自動檢驗報告.md`
  - Pass: 12
  - Fail: 0
- Manual Verification Steps:
  1. 開啟 `docs/優化方案.md`，確認包含「合理性分析、分階段方案、驗收與回滾、副作用分析」。
  2. 對照 `docs/優化需求.txt` 的 0~11 節，確認有完整映射（追蹤矩陣）。
  3. 重新執行自動核對腳本，確認報告仍為 PASS 12 / FAIL 0。
- Known Limitations:
  - 本次交付為規劃與架構方案文檔，尚未實際拆分代碼與導入服務層。
- Rollback:
  - 回退 `docs/優化方案.md` 與本 entry。

### [2026-02-12 21:25 UTC+8] Entry 65 - 拆解極度詳盡任務清單 + 嚴格進程檢驗規範 + 審核腳本
- Scope: 依你提供的 v1.1 審核要求，落地「可機械驗證」的任務拆解與審核鏈，避免上下文遺忘與口頭完成。
- Deliverables:
  - `docs/優化方案_v1.1.md`
  - `docs/優化任務清單.md`
  - `docs/進程檢驗規範.md`
  - `scripts/generate-optimization-metrics.ps1`
  - `scripts/audit-optimization.ps1`
  - `docs/優化審核報告.md`
  - `docs/優化靜態度量.md`
  - `artifacts/metrics/mainwindow.metrics.json`
- Changes:
  - 新增 v1.1 修訂方案文件，補齊你指出的必修訂項：
    - 可重現證據鏈（腳本輸出）
    - K1 事件協調條款（ProcessFailed/BrowserProcessExited 順序不保證）
    - telemetry schema 補欄（schemaVersion/eventId/idempotencyKey/sequence）
    - 隱私紅線（禁止 rawUrl/addressBarText/searchQueryText）
    - UDF 多進程協調/阻止條款
    - environmentKey 聚合條款
  - 新增極度詳盡任務清單（O0~O6）、依賴、evidence 路徑、Auto Gate（A101~A113）。
  - 新增進程檢驗規範（勾選、證據、反遺忘、失敗處理）。
  - 新增靜態度量腳本，輸出 JSON + Markdown。
  - 新增審核腳本，功能包含：
    - 自動跑度量/build/test
    - 自動驗證 v1.1 關鍵條款存在
    - 自動檢查已勾選任務的 evidence 是否存在
    - 自動更新任務清單 Auto Gate 勾選
    - 產生審核報告
- Commands:
  - `powershell -ExecutionPolicy Bypass -File .\scripts\audit-optimization.ps1`
- Build/Test Result:
  - Build: success
  - Test: pass（14/14）
- Auto Checklist Result:
  - Report: `docs/優化審核報告.md`
  - Pass: 13
  - Fail: 0
- Manual Verification Steps:
  1. 開啟 `docs/優化任務清單.md`，確認 A101~A113 均為 `[x]`。
  2. 開啟 `docs/優化審核報告.md`，確認 `PASS 13 / FAIL 0`。
  3. 檢查 `artifacts/metrics/mainwindow.metrics.json` 與 `docs/優化靜態度量.md` 已生成。
  4. 開啟 `docs/優化方案_v1.1.md`，確認含必修訂條款。
- Known Limitations:
  - 目前僅完成「規範化與審核鏈」層，尚未開始 O1~O6 的程式碼重構任務實作。
- Rollback:
  - 回退上述新增檔案與本 entry。

### [2026-02-12 22:05 UTC+8] Entry 66 - O1 第一批重構落地（T101~T103）+ O0 契約證據補齊（T001~T005）
- Scope: 依 `docs/優化任務清單.md` 從 O1 開始實作第一批重構，並補齊 O0 依賴任務證據，完成可審核勾選。
- Deliverables:
  - `src/Core/Domain/SiteGenerationTracker.cs`
  - `tests/Core.Tests/SiteGenerationTrackerTests.cs`
  - `src/App/MainWindow.xaml.cs`
  - `src/App/GoodWeb.App.csproj`
  - `Directory.Build.props`
  - `docs/KNOWN_LIMITATIONS.md`
  - `artifacts/evidence/T001.md`
  - `artifacts/evidence/T002.md`
  - `artifacts/evidence/T003.md`
  - `artifacts/evidence/T004.md`
  - `artifacts/evidence/T005.md`
  - `artifacts/evidence/T101.md`
  - `artifacts/evidence/T102.md`
  - `artifacts/evidence/T103.md`
  - `docs/優化任務清單.md`
  - `docs/優化審核報告.md`（重跑）
- Changes:
  - O1/T101：
    - 新增 `SiteGenerationTracker`，提供 `Next/GetCurrent/IsCurrent/Remove`。
    - 新增 `SiteGenerationTrackerTests`（3 測試）。
    - `MainWindow` 的 `SiteWebViewHandle` 新增 `Generation`，在 `EnsureWebViewAsync` 建立時升級 generation。
  - O1/T102：
    - 新增 `ValidateCurrentInstanceOrDropAsync` 與 `LogStaleCallbackDroppedAsync`。
    - 在 `ProcessFailed/HistoryChanged/FaviconChanged/ContextMenuRequested/NavigationCompleted/UpdateSiteFaviconAsync` 路徑接入 stale callback drop 防護與事件記錄（`stale-callback-dropped`）。
  - O1/T103：
    - 新增 `ApplySiteProjectionWrite` 作為 VM 單寫入口。
    - 關鍵 callback/狀態提交路徑改為透過該入口寫入（URL、LastError、BrowserProcessId、Favicon、State commit）。
  - 建置穩定性：
    - `Directory.Build.props` 新增 `RestorePackagesPath=$(UserProfile)\.nuget\packages`，修正本環境 restore 指向錯誤快取路徑問題。
    - `GoodWeb.App.csproj` 設定 `<BuildInParallel>false</BuildInParallel>`，避免 `_GetProjectReferenceTargetFrameworkProperties` 平行探測間歇失敗（見 `LIM-007`）。
    - `docs/KNOWN_LIMITATIONS.md` 新增 `LIM-007`。
  - 任務與證據：
    - 新增 T001~T005、T101~T103 evidence 檔案。
    - `docs/優化任務清單.md` 將 T001~T005、T101~T103 勾選為完成。
- Commands:
  - `dotnet restore .\GoodWeb.Workbench.sln --ignore-failed-sources -v minimal`
  - `dotnet build .\src\App\GoodWeb.App.csproj --no-restore -v minimal`
  - `dotnet test .\tests\Core.Tests\GoodWeb.Core.Tests.csproj --no-restore -v minimal`
  - `powershell -ExecutionPolicy Bypass -File .\scripts\audit-optimization.ps1`
- Build/Test Result:
  - Build: success（0 warning / 0 error）
  - Test: pass（17/17）
- Auto Checklist Result:
  - Report: `docs/優化審核報告.md`
  - Pass: 13
  - Fail: 0
- Manual Verification Steps:
  1. 開啟 `docs/優化任務清單.md`，確認 `T001~T005`、`T101~T103` 已勾選，且 evidence 路徑存在。
  2. 執行 `powershell -ExecutionPolicy Bypass -File .\scripts\audit-optimization.ps1`，確認 `PASS=13 FAIL=0`。
  3. 執行 `dotnet test .\tests\Core.Tests\GoodWeb.Core.Tests.csproj --no-restore -v minimal`，確認 17 測試通過。
  4. 檢查 `src/App/MainWindow.xaml.cs`，確認 callback 路徑已接入 generation 檢查與 stale callback drop 記錄。
- Known Limitations:
  - `LIM-004`、`LIM-005`、`LIM-007` 仍存在，已以文件化與配置方式降低風險。
- Rollback:
  - 回退本 entry 涉及檔案，並重跑 `scripts/audit-optimization.ps1` 驗證任務勾選與 Gate 回到前一狀態。

### [2026-02-18 15:10 UTC+8] Entry 67 - O1 第二批重構落地（T104~T105）
- Scope: 完成 `intent/effective` 雙相狀態模型與 `idempotencyKey` 去重提交，封閉同站點重入提交造成的重複轉移問題。
- Deliverables:
  - `src/Core/Domain/IdempotencySubmissionGate.cs`
  - `tests/Core.Tests/IdempotencySubmissionGateTests.cs`
  - `src/App/ViewModels/SiteViewModel.cs`
  - `src/Diagnostics/ViewModels/SiteDiagnosticsItem.cs`
  - `src/Platform/Logging/DiagnosticEvent.cs`
  - `src/App/MainWindow.xaml`
  - `src/App/MainWindow.xaml.cs`
  - `artifacts/evidence/T104.md`
  - `artifacts/evidence/T105.md`
  - `docs/優化任務清單.md`
  - `docs/優化審核報告.md`（重跑）
- Changes:
  - O1/T104：
    - `SiteViewModel` 新增 `IntendedState` 與 transition intent/commit 追蹤欄位。
    - 狀態遷移流程拆為 `intent -> committed`，Diagnostics 顯示改為 intent/effective 雙相資訊。
    - telemetry 新增 `transition-intent` 與 `transition-committed` phase 記錄。
  - O1/T105：
    - 新增 `IdempotencySubmissionGate`（per-site scope 去重）。
    - `TransitionSiteAsync` 新增 `idempotencyKey` 輸入，重複鍵直接 skip 並記錄 `idempotency-duplicate-skip`。
    - commit 成功後記憶 key；站點釋放時清除 scope，避免泄漏。
    - `DiagnosticEvent` 新增 `operationId/idempotencyKey/transitionPhase` 欄位。
- Commands:
  - `dotnet build .\src\App\GoodWeb.App.csproj --no-restore -v minimal`
  - `dotnet test .\tests\Core.Tests\GoodWeb.Core.Tests.csproj --no-restore -v minimal`
  - `powershell -ExecutionPolicy Bypass -File .\scripts\audit-optimization.ps1`
- Build/Test Result:
  - Build: success（0 warning / 0 error）
  - Test: pass（21/21）
- Auto Checklist Result:
  - Report: `docs/優化審核報告.md`
  - Pass: 13
  - Fail: 0
- Manual Verification Steps:
  1. 開啟 `artifacts/evidence/T104.md`、`artifacts/evidence/T105.md`，確認落地項與驗證命令完整。
  2. 執行 `dotnet test .\tests\Core.Tests\GoodWeb.Core.Tests.csproj --no-restore -v minimal`，確認 21 測試通過。
  3. 執行 `powershell -ExecutionPolicy Bypass -File .\scripts\audit-optimization.ps1`，確認 `PASS=13 FAIL=0`。
  4. 開啟 `docs/優化任務清單.md`，確認 `T104`、`T105` 已勾選且 evidence 路徑存在。
- Known Limitations:
  - K1~K6 故障矩陣（O2）尚未實作；目前僅完成 O1 一致性治理的第二批任務。
- Rollback:
  - 回退本 entry 涉及檔案（尤其 `MainWindow.xaml.cs`、`SiteViewModel.cs`、`IdempotencySubmissionGate.cs`），並重跑 build/test/audit 驗證回到前一狀態。

### [2026-02-18 15:45 UTC+8] Entry 68 - O2 第一批故障矩陣落地（T201: K1 BrowserProcessExited）
- Scope: 導入 environment 級事件協調，整合 `ProcessFailed(BrowserProcessExited)` 與 `BrowserProcessExited`，避免雙重恢復提交。
- Deliverables:
  - `src/Core/Domain/EnvironmentRecoveryCoordinator.cs`
  - `tests/Core.Tests/EnvironmentRecoveryCoordinatorTests.cs`
  - `src/Platform/WebView/WebViewEnvironmentPool.cs`
  - `src/Platform/Logging/DiagnosticEvent.cs`
  - `src/App/MainWindow.xaml.cs`
  - `artifacts/evidence/T201.md`
  - `docs/優化任務清單.md`
- Changes:
  - 新增 environment 單寫域協調器：
    - `TryBegin` 提供 in-flight 去重與時間窗口去重。
    - `Complete` 釋放單寫域並記錄完成時間。
  - WebView environment lease 化：
    - `WebViewEnvironmentPool` 新增 `EnvironmentLease` 與 `EnvironmentKey`。
    - MainWindow 建立 WebView 時記錄 `EnvironmentKey`，並按環境一次性訂閱 `BrowserProcessExited`。
  - K1 協調恢復流程：
    - `HandleProcessFailedAsync` 的 `BrowserProcessExited` 改走 environment 恢復，不再單站直接重建。
    - `HandleBrowserProcessExitedAsync` 與 `RecoverEnvironmentFailureAsync` 共用同一去重閘門。
    - 恢復時批次 evict 同 environment 站點，再逐站重建並恢復原狀態。
  - 可觀測性補齊：
    - `DiagnosticEvent` 新增 `EnvironmentKey`，K1 路徑可關聯 environment 級恢復。
- Commands:
  - `dotnet build .\src\App\GoodWeb.App.csproj --no-restore -v minimal`
  - `dotnet test .\tests\Core.Tests\GoodWeb.Core.Tests.csproj --no-restore -v minimal`
  - `powershell -ExecutionPolicy Bypass -File .\scripts\audit-optimization.ps1`
- Build/Test Result:
  - Build: success（0 warning / 0 error）
  - Test: pass（25/25）
- Auto Checklist Result:
  - Report: `docs/優化審核報告.md`
  - Pass: 13
  - Fail: 0
- Manual Verification Steps:
  1. 強制觸發或模擬 `ProcessFailed(BrowserProcessExited)` 與 `BrowserProcessExited` 近乎同時到達。
  2. 檢查 `events.jsonl`：同一 `environmentKey` 僅一條 `env-failure-accepted`，其餘應為 duplicate skip。
  3. 確認受影響站點被批次 evict 後可逐站恢復，且不出現雙重重建。
  4. 執行 `dotnet test .\tests\Core.Tests\GoodWeb.Core.Tests.csproj --no-restore -v minimal`，確認 25 測試通過。
- Known Limitations:
  - 目前 K1 的「故障注入自動化」仍是手動場景驗證；T601 將補全完整 K1~K6 注入回歸。
- Rollback:
  - 回退本 entry 內檔案，並重跑 build/test/audit 確認清單與 gate 回復到前一狀態。

### [2026-02-18 16:20 UTC+8] Entry 69 - O2 第二批故障矩陣落地（T202: K2 RenderProcessExited）
- Scope: 將 `RenderProcessExited` 從泛用 `Reload` 流程提升為 K2 專屬恢復策略：reload 優先，條件升級 recreate，並補齊近期失敗可觀測資訊。
- Deliverables:
  - `src/Core/Domain/FailureBurstCounter.cs`
  - `tests/Core.Tests/FailureBurstCounterTests.cs`
  - `src/App/MainWindow.xaml.cs`
  - `artifacts/evidence/T202.md`
  - `docs/優化任務清單.md`
- Changes:
  - 新增 `FailureBurstCounter`：
    - 提供每站點滑動窗口故障累計，用於 K2 策略分流。
    - 支援過期清理、容量上限、key 清除。
  - K2 流程落地（MainWindow）：
    - `HandleProcessFailedAsync` 針對 `RenderProcessExited` 記錄 `recentFailures`。
    - 優先執行 `Reload`；若 reload 拋錯、無 handle 或短窗口連發（>=3）則升級為站點級 `Recreate`。
    - recreate 流程為 `Unplug -> Active -> 原目標狀態恢復`，並使用 idempotency key。
    - telemetry `ProcessEvent/Recovery` 補上 K2 action 與 `recentFailures` 訊息，避免與 K1 混淆。
  - 站點釋放時清除 K2 burst counter，避免關站後殘留統計影響新站點。
- Commands:
  - `dotnet build .\src\App\GoodWeb.App.csproj --no-restore -v minimal`
  - `dotnet test .\tests\Core.Tests\GoodWeb.Core.Tests.csproj --no-restore -v minimal`
  - `powershell -ExecutionPolicy Bypass -File .\scripts\audit-optimization.ps1`
- Build/Test Result:
  - Build: success（0 warning / 0 error）
  - Test: pass（29/29）
- Auto Checklist Result:
  - Report: `docs/優化審核報告.md`
  - Pass: 13
  - Fail: 0
- Manual Verification Steps:
  1. 模擬單次 `RenderProcessExited`，確認先走 reload，UI 顯示「已嘗試復原：重新載入」。
  2. 在短時間內連續觸發 `RenderProcessExited`（>=3），確認會升級到站點 recreate。
  3. 檢查 `events.jsonl`，K2 應包含 `recentFailures` 與對應 `actionTaken`（`k2-*`）。
  4. 執行 `dotnet test .\tests\Core.Tests\GoodWeb.Core.Tests.csproj --no-restore -v minimal`，確認 29 測試通過。
- Known Limitations:
  - K2 的故障注入目前仍以手動場景為主；T601 會補完整自動化注入回歸。
- Rollback:
  - 回退本 entry 涉及檔案，並重跑 build/test/audit 以確認清單與 gate 回復。

### [2026-02-18 16:35 UTC+8] Entry 70 - O2 第三批故障矩陣落地（T203: FrameRenderProcessExited）
- Scope: 將 `FrameRenderProcessExited` 從通用 ProcessFailed 路徑拆為 K3 專屬「最小化復原」，避免子框架故障被放大為全站重建。
- Deliverables:
  - `src/App/MainWindow.xaml.cs`
  - `artifacts/evidence/T203.md`
  - `docs/優化任務清單.md`
- Changes:
  - `ProcessFailed` 事件回呼改傳完整 `CoreWebView2ProcessFailedEventArgs` 到處理器。
  - `HandleProcessFailedAsync` 新增 K3 分流：
    - 讀取 `FrameInfosForFailedProcess`（best-effort）取得 `frameCount`。
    - 預設執行最小動作 `Reload`。
    - reload 失敗或無可用 handle 時改 observe-only，不觸發 Unplug/Recreate。
  - telemetry 與提示補齊 K3 特徵：
    - `actionTaken`：`k3-minimal-reload` / `k3-minimal-reload-failed-observe` / `k3-observe-no-handle`
    - `message`：含 `frameCount` 與 `topLevelState`
- Commands:
  - `dotnet build .\src\App\GoodWeb.App.csproj --no-restore -v minimal`
  - `dotnet test .\tests\Core.Tests\GoodWeb.Core.Tests.csproj --no-restore -v minimal`
  - `powershell -ExecutionPolicy Bypass -File .\scripts\audit-optimization.ps1`
- Build/Test Result:
  - Build: success（0 warning / 0 error）
  - Test: pass（29/29）
- Auto Checklist Result:
  - Report: `docs/優化審核報告.md`
  - Pass: 13
  - Fail: 0
- Manual Verification Steps:
  1. 觸發 `FrameRenderProcessExited`，確認 UI 顯示「最小化復原」而非全站卸載。
  2. 檢查 `events.jsonl`，確認 `actionTaken` 為 `k3-*`，且 `message` 含 `frameCount/topLevelState`。
  3. 驗證站點不會因 K3 直接進入 Unplug 或 environment 級恢復流程。
- Known Limitations:
  - K3 的 frame 細節目前僅採 `frameCount` 聚合；若需逐 frame 診斷，後續可在不增加隱私風險前提下擴展。
- Rollback:
  - 回退本 entry 涉及檔案並重跑 build/test/audit，確認任務與審核狀態回復。

### [2026-02-18 16:55 UTC+8] Entry 71 - O2 第四批故障矩陣落地（T204: RenderProcessUnresponsive）
- Scope: 將 `RenderProcessUnresponsive` 從通用 reload 路徑拆成 K4 專屬分流，落實「先降級、後條件式重建」策略。
- Deliverables:
  - `src/App/MainWindow.xaml.cs`
  - `artifacts/evidence/T204.md`
  - `docs/優化任務清單.md`
- Changes:
  - 新增 `_unresponsiveBurstCounter`（3 分鐘窗口）追蹤每站點 unresponsive 連發次數。
  - K4 分流邏輯：
    - 優先嘗試降級 `MemoryUsageTargetLevel=Low`，同步 VM `MemoryTarget=Low`。
    - 將 `exitCode=259` 記錄為 `stillActive` 訊號，不視為「成功退出」。
    - 連發達閾值（>=3）時，升級為站點級重建（`Unplug -> Active -> restore`）。
  - 將站點重建流程泛化（`k2/k4` 共用），避免複製邏輯。
  - 站點釋放時同步清除 `_unresponsiveBurstCounter`。
- Commands:
  - `dotnet build .\src\App\GoodWeb.App.csproj --no-restore -v minimal`
  - `dotnet test .\tests\Core.Tests\GoodWeb.Core.Tests.csproj --no-restore -v minimal`
  - `powershell -ExecutionPolicy Bypass -File .\scripts\audit-optimization.ps1`
- Build/Test Result:
  - Build: success（0 warning / 0 error）
  - Test: pass（29/29）
- Auto Checklist Result:
  - Report: `docs/優化審核報告.md`
  - Pass: 13
  - Fail: 0
- Manual Verification Steps:
  1. 觸發 `RenderProcessUnresponsive`，確認先收到降級提示（LowMem）。
  2. 連續觸發 unresponsive（>=3）後，確認升級為站點重建流程。
  3. 檢查 `events.jsonl`，K4 事件應含 `exitCode/stillActive/recentUnresponsive`。
  4. 驗證不會把 `ExitCode=259` 當作退出成功而跳過復原。
- Known Limitations:
  - K4 目前仍屬本機策略閾值控制（固定 3 次）；T207 會把 cooldown/backoff 參數化為完整抖動治理。
- Rollback:
  - 回退本 entry 涉及檔案並重跑 build/test/audit，確認狀態回復。

### [2026-02-18 17:10 UTC+8] Entry 72 - O2 第五批故障矩陣落地（T205/T206: GPU/Utility 廣播型）
- Scope: 完成 K5/K6 廣播型故障分流，防止 `GpuProcessExited` / `UtilityProcessExited` 誤觸 per-site 重建風暴。
- Deliverables:
  - `src/App/MainWindow.xaml.cs`
  - `artifacts/evidence/T205.md`
  - `artifacts/evidence/T206.md`
  - `docs/優化任務清單.md`
- Changes:
  - K5（GPU）策略：
    - `actionTaken = k5-gpu-observe-degrade`
    - 不走 Unplug/Recreate
    - best-effort 設為 `LowMem` 降級並記錄是否成功
  - K6（Utility）策略：
    - `actionTaken = k6-utility-observe-degrade`
    - observe-only，不觸發站點重建
    - 保留 `processDescription` 診斷上下文
  - 兩者皆以 telemetry 明確區分，不再落入通用重建流程。
- Commands:
  - `dotnet build .\src\App\GoodWeb.App.csproj --no-restore -v minimal`
  - `dotnet test .\tests\Core.Tests\GoodWeb.Core.Tests.csproj --no-restore -v minimal`
  - `powershell -ExecutionPolicy Bypass -File .\scripts\audit-optimization.ps1`
- Build/Test Result:
  - Build: success（0 warning / 0 error）
  - Test: pass（29/29）
- Auto Checklist Result:
  - Report: `docs/優化審核報告.md`
  - Pass: 13
  - Fail: 0
- Manual Verification Steps:
  1. 觸發 `GpuProcessExited`，確認僅做觀測與降級，不出現重建提示。
  2. 觸發 `UtilityProcessExited`，確認 observe-only，不觸發站點重建。
  3. 檢查 `events.jsonl`，確認 `actionTaken` 分別為 `k5-*` / `k6-*`。
- Known Limitations:
  - K5/K6 目前採保守觀測策略；細緻能力降級面板可在後續 Diagnostics 任務擴充。
- Rollback:
  - 回退本 entry 檔案並重跑 build/test/audit，確認任務與 gate 回復。

### [2026-02-18 17:35 UTC+8] Entry 73 - O2 第六批故障矩陣落地（T207: 重建風暴抑制）
- Scope: 導入通用重建節流治理（cooldown/maxRecreate/backoff），抑制 K1/K2/K4 在短時間連續重建造成的風暴。
- Deliverables:
  - `src/Core/Domain/RecreateStormGuard.cs`
  - `tests/Core.Tests/RecreateStormGuardTests.cs`
  - `src/App/MainWindow.xaml.cs`
  - `artifacts/evidence/T207.md`
  - `docs/優化任務清單.md`
- Changes:
  - 新增 `RecreateStormGuard`：
    - 滑動窗口上限（`maxAttemptsPerWindow`）
    - 冷卻窗口（`cooldownWindow`）
    - 指數退避（`baseBackoff/maxBackoff`）
    - 透過 `AcquireResult` 回報可否執行、延遲與抑制原因
  - 新增 `RecreateStormGuardTests`（5 測試）驗證節流語義。
  - MainWindow 接線：
    - 站點級重建（K2/K4）前先走 `_siteRecreateStormGuard`。
    - environment 級重建（K1）前先走 `_environmentRecreateStormGuard`。
    - 被抑制時只記錄 `suppressed` 事件並 toast，不做重建提交。
    - 重建完成後回報成功/失敗，驅動下一輪 backoff/cooldown。
  - 站點關閉時清除 site guard key，避免歷史節流污染新生命週期。
- Commands:
  - `dotnet build .\src\App\GoodWeb.App.csproj --no-restore -v minimal`
  - `dotnet test .\tests\Core.Tests\GoodWeb.Core.Tests.csproj --no-restore -v minimal`
  - `powershell -ExecutionPolicy Bypass -File .\scripts\audit-optimization.ps1`
- Build/Test Result:
  - Build: success（0 warning / 0 error）
  - Test: pass（34/34）
- Auto Checklist Result:
  - Report: `docs/優化審核報告.md`
  - Pass: 13
  - Fail: 0
- Manual Verification Steps:
  1. 在短時間反覆觸發 K2/K4 重建條件，確認可看到 `recreate-rate-limited` 或 `recreate-cooldown-active`。
  2. 檢查 `events.jsonl`，確認被抑制時 `transitionPhase=suppressed` 並含 recentAttempts。
  3. 確認冷卻結束後能再次進入重建流程，不會永久鎖死。
  4. 觸發 K1 連續 environment 恢復，確認同樣套用節流。
- Known Limitations:
  - 目前節流參數仍為程式內常數；後續可升級為設定檔可調（O3/O4）。
- Rollback:
  - 回退本 entry 涉及檔案並重跑 build/test/audit，確認狀態恢復。

### [2026-02-18 17:55 UTC+8] Entry 74 - O3 第一批 telemetry-first 落地（T301~T303）
- Scope: 完成 telemetry schema 演進基礎（`schemaVersion/eventId/sequence`）與 JSONL 單格式寫入一致化。
- Deliverables:
  - `src/Platform/Logging/DiagnosticEvent.cs`
  - `src/Platform/Logging/JsonlDiagnosticLogger.cs`
  - `docs/DEV_MONITORING_SPEC.md`
  - `artifacts/evidence/T301.md`
  - `artifacts/evidence/T302.md`
  - `artifacts/evidence/T303.md`
  - `docs/優化任務清單.md`
- Changes:
  - T301：
    - `DiagnosticEvent` 新增 `SchemaVersion`，並定義 `CurrentSchemaVersion = "2.0"`。
    - `DEV_MONITORING_SPEC` 增加 schema 演進規範（向後相容/升版流程/logger 守門）。
  - T302：
    - `DiagnosticEvent` 新增 `EventId`、`Sequence` 欄位。
    - logger 在寫入前補全 `schemaVersion/eventId/sequence`（若上層未填）。
    - `OperationId` 保留作跨事件流程關聯。
  - T303：
    - logger 寫入流程收斂為單一路徑 `Normalize -> Serialize(camelCase) -> AppendLine`。
    - `DEV_MONITORING_SPEC` 新增 JSONL 一致化規範，禁止混合舊格式。
- Commands:
  - `dotnet build .\src\App\GoodWeb.App.csproj --no-restore -v minimal`
  - `dotnet test .\tests\Core.Tests\GoodWeb.Core.Tests.csproj --no-restore -v minimal`
  - `powershell -ExecutionPolicy Bypass -File .\scripts\audit-optimization.ps1`
- Build/Test Result:
  - Build: success（0 warning / 0 error）
  - Test: pass（34/34）
- Auto Checklist Result:
  - Report: `docs/優化審核報告.md`
  - Pass: 13
  - Fail: 0
- Manual Verification Steps:
  1. 觸發任一操作（例如狀態切換），檢查 `events.jsonl` 每筆是否有 `schemaVersion/eventId/sequence`。
  2. 驗證 `sequence` 遞增且 `eventId` 唯一。
  3. 檢查 `docs/DEV_MONITORING_SPEC.md` 是否包含 schema 演進與 JSONL 一致化條款。
- Known Limitations:
  - 目前 `sequence` 為單進程遞增；多進程全域排序仍需後續 OTel/集中收集層補強。
- Rollback:
  - 回退本 entry 相關檔案，並重跑 build/test/audit 確認恢復前狀態。

### [2026-02-18 18:10 UTC+8] Entry 75 - O3 第二批 telemetry-first 落地（T304: OTel 對接預留）
- Scope: 補齊 OTel 對接預留契約，確保未來可接 OpenTelemetry，同時保證現行 JSONL 主路徑不被阻塞。
- Deliverables:
  - `src/Platform/Logging/IOtelBridge.cs`
  - `src/Platform/Logging/NoopOtelBridge.cs`
  - `src/Platform/Logging/JsonlDiagnosticLogger.cs`
  - `docs/DEV_MONITORING_SPEC.md`
  - `artifacts/evidence/T304.md`
  - `docs/優化任務清單.md`
- Changes:
  - 新增 `IOtelBridge` 與 `NoopOtelBridge` 契約/預設實作。
  - `JsonlDiagnosticLogger` 加入 bridge 注入點（預設 noop）：
    - 先保證本地 JSONL 寫入
    - 再 best-effort 匯出 bridge
    - bridge 失敗不影響主流程
  - 監控規範文件補充 OTel 預留段落，要求語義與 JSONL 對齊。
- Commands:
  - `dotnet build .\src\App\GoodWeb.App.csproj --no-restore -v minimal`
  - `dotnet test .\tests\Core.Tests\GoodWeb.Core.Tests.csproj --no-restore -v minimal`
  - `powershell -ExecutionPolicy Bypass -File .\scripts\audit-optimization.ps1`
- Build/Test Result:
  - Build: success（0 warning / 0 error）
  - Test: pass（34/34）
- Auto Checklist Result:
  - Report: `docs/優化審核報告.md`
  - Pass: 13
  - Fail: 0
- Manual Verification Steps:
  1. 確認未注入 bridge 時，事件仍正常寫入 JSONL。
  2. 模擬 bridge 失敗（未來接真 bridge 時），確認不影響本地寫入。
  3. 檢查 `docs/DEV_MONITORING_SPEC.md` 已新增 OTel 對接預留規範。
- Known Limitations:
  - 目前仍是 noop 預留，不包含實際 OTel exporter。
- Rollback:
  - 回退本 entry 檔案並重跑 build/test/audit，確認恢復。

### [2026-02-18 18:35 UTC+8] Entry 76 - O4 隔離策略落地（T401~T404）
- Scope: 完成 Shared/Isolated 契約化、Shared UDF 多進程阻止策略、隔離模式切換提示與回滾流程。
- Deliverables:
  - `src/Platform/WebView/WebViewEnvironmentPool.cs`
  - `src/App/MainWindow.xaml.cs`
  - `docs/ARCHITECTURE.md`
  - `docs/KNOWN_LIMITATIONS.md`
  - `artifacts/evidence/T401.md`
  - `artifacts/evidence/T402.md`
  - `artifacts/evidence/T403.md`
  - `artifacts/evidence/T404.md`
  - `docs/優化任務清單.md`
- Changes:
  - T401/T402（契約化）：
    - 補齊 `ARCHITECTURE` 隔離模式語義與套用邊界（僅影響新建/重建分頁）。
    - Shared 模式歸因語義維持 `shared/not-attributable`，Isolated 模式維持 per-site 路徑與舊 profile 重用語義。
  - T403（UDF 多進程協調/阻止）：
    - `WebViewEnvironmentPool` 新增 Shared UDF 命名 mutex 鎖，跨進程占用時拒絕建立 shared 環境。
    - pool 改為 `IDisposable`，App 關閉時釋放鎖。
    - `EnsureWebViewAsync/TransitionSiteAsync` 補錯誤防護，避免初始化失敗導致 UI 崩潰。
    - `KNOWN_LIMITATIONS` 新增 `LIM-008`。
  - T404（切換模式提示與回滾）：
    - 隔離模式切換前提示遷移影響。
    - 使用者取消時回滾到舊模式，不提交設定。
    - 切換成功寫入 `isolation-mode-switched` 結構化事件。
- Commands:
  - `dotnet build .\src\App\GoodWeb.App.csproj --no-restore -v minimal`
  - `dotnet test .\tests\Core.Tests\GoodWeb.Core.Tests.csproj --no-restore -v minimal`
  - `powershell -ExecutionPolicy Bypass -File .\scripts\audit-optimization.ps1`
- Build/Test Result:
  - Build: success（0 warning / 0 error）
  - Test: pass（34/34）
- Auto Checklist Result:
  - Report: `docs/優化審核報告.md`
  - Pass: 13
  - Fail: 0
- Manual Verification Steps:
  1. 開啟已有分頁時切換隔離模式，確認會先彈確認提示；按否應回滾。
  2. 按是切換後，確認 settings 寫入且 toast 顯示模式取捨。
  3. 啟動第二個 GoodWeb（SharedProfile）並開站，確認可觀測到 shared UDF 占用阻止訊息。
  4. 關閉 App 後重新啟動，確認 shared 鎖可重新取得。
- Known Limitations:
  - `LIM-008`：SharedProfile 預設不支援多進程共用同 UDF。
- Rollback:
  - 回退本 entry 涉及檔案並重跑 build/test/audit，確認任務與 gate 回復。

### [2026-02-18 18:55 UTC+8] Entry 77 - O5 第一批重構（T501: Lifecycle AppService）
- Scope: 抽離 `TransitionSiteAsync` 的前置遷移決策（state-machine 驗證、idempotency、operationId）至獨立 Lifecycle AppService。
- Deliverables:
  - `src/App/Services/SiteLifecycleAppService.cs`
  - `src/App/MainWindow.xaml.cs`
  - `docs/ARCHITECTURE.md`
  - `artifacts/evidence/T501.md`
  - `docs/優化任務清單.md`
- Changes:
  - 新增 `SiteLifecycleAppService`：
    - `BeginTransition`：驗證合法轉移 + idempotency key 正規化 + duplicate 判定 + operationId。
    - `CommitTransition`：記錄 idempotency。
    - `ClearScope`：站點釋放時清理。
  - MainWindow 改為呼叫 app service：
    - `TransitionSiteAsync` 前置判定改用 service 回傳結果。
    - commit 階段改用 `CommitTransition`。
    - lock 釋放改用 `ClearScope`。
  - 移除 MainWindow 內重複 idempotency 正規化實作，降低 code-behind 責任。
- Commands:
  - `dotnet build .\src\App\GoodWeb.App.csproj --no-restore -v minimal`
  - `dotnet test .\tests\Core.Tests\GoodWeb.Core.Tests.csproj --no-restore -v minimal`
  - `powershell -ExecutionPolicy Bypass -File .\scripts\audit-optimization.ps1`
- Build/Test Result:
  - Build: success（0 warning / 0 error）
  - Test: pass（34/34）
- Auto Checklist Result:
  - Report: `docs/優化審核報告.md`
  - Pass: 13
  - Fail: 0
- Manual Verification Steps:
  1. 對同站點重複送同 idempotency key 的轉移請求，確認仍只提交一次。
  2. 驗證非法狀態轉移仍被阻擋且可回報原因。
  3. 檢查 `MainWindow.xaml.cs` 不再直接處理 idempotency key 正規化細節。
- Known Limitations:
  - 本輪僅抽離 lifecycle 前置邏輯；Recovery/Navigation/Telemetry AppService（T502~T504）待後續拆分。
- Rollback:
  - 回退本 entry 涉及檔案並重跑 build/test/audit，確認恢復。

### [2026-02-19 02:50 UTC+8] Entry 81 - O5 第五批重構（T505: code-behind 退化為事件轉發層）
- Scope: 將 `MainWindow` 直接遙測寫入責任下沉到 AppService，並導入機械化差異審核，防止 code-behind 回退成厚重實作。
- Deliverables:
  - `src/App/MainWindow.xaml.cs`
  - `src/App/Services/SiteTelemetryAppService.cs`
  - `scripts/audit-codebehind-surface.ps1`
  - `artifacts/metrics/codebehind-surface.json`
  - `artifacts/evidence/T505.md`
  - `docs/ARCHITECTURE.md`
  - `docs/優化任務清單.md`
- Changes:
  - `MainWindow` 不再直接 `new DiagnosticEvent` / `_logger.WriteAsync`，統一改走 `_telemetryAppService`。
  - 移除 `MainWindow` 對 `JsonlDiagnosticLogger` 欄位持有（僅在建構時建立並交給 telemetry service）。
  - `SiteTelemetryAppService` 新增 `Attribution` override 支援，覆蓋 ResourceSample 等特殊歸因欄位。
  - 新增 `audit-codebehind-surface.ps1`：
    - direct diagnostic writes 必須為 0
    - telemetry forwarding 次數門檻
    - app service 欄位數門檻
    - logger field 不得留在 code-behind
  - 產出 `artifacts/metrics/codebehind-surface.json` 作為差異審核證據。
- Commands:
  - `powershell -ExecutionPolicy Bypass -File .\scripts\audit-codebehind-surface.ps1`
  - `dotnet build .\src\App\GoodWeb.App.csproj --no-restore -v minimal`
  - `dotnet test .\tests\Core.Tests\GoodWeb.Core.Tests.csproj --no-restore -v minimal`
  - `powershell -ExecutionPolicy Bypass -File .\scripts\audit-optimization.ps1`
- Build/Test Result:
  - Build: success（0 warning / 0 error）
  - Test: pass（34/34）
- Auto Checklist Result:
  - Report: `docs/優化審核報告.md`
  - Pass: 13
  - Fail: 0
- Manual Verification Steps:
  1. 觸發狀態轉移與 ProcessFailed，確認事件仍正常寫入 `events.jsonl`（透過 telemetry service）。
  2. 執行 `audit-codebehind-surface.ps1`，確認 `directDiagnosticWrites=0`。
  3. 檢查 `artifacts/metrics/codebehind-surface.json` 的 `pass=true`。
- Known Limitations:
  - `MainWindow` 仍承擔 UI 生命週期與 WebView host 編排；後續可持續細分為更細顆粒 command coordinator。
- Rollback:
  - 回退本 entry 涉及檔案，重跑上述四條命令確認恢復。

### [2026-02-19 02:54 UTC+8] Entry 80 - O5 第四批重構（T504: Telemetry AppService）
- Scope: 建立 Telemetry AppService，將高頻 `DiagnosticEvent` 組裝/寫入從 code-behind 抽離，降低重複欄位拼裝與錯漏風險。
- Deliverables:
  - `src/App/Services/SiteTelemetryAppService.cs`
  - `src/App/MainWindow.xaml.cs`
  - `docs/ARCHITECTURE.md`
  - `artifacts/evidence/T504.md`
  - `docs/優化任務清單.md`
- Changes:
  - 新增 `SiteTelemetryAppService`：
    - `WriteSiteEventAsync`：站點事件寫入統一入口（含 default correlationId、sanitize URL、attribution）。
    - `WriteEnvironmentEventAsync`：環境級事件寫入統一入口。
    - request model：`SiteTelemetryWriteRequest` / `EnvironmentTelemetryWriteRequest`。
  - `MainWindow` 先落地於核心路徑：
    - `TransitionSiteAsync`（duplicate/intent/error/retry/commit）
    - `HandleBrowserProcessExitedAsync`
    - `RecoverEnvironmentFailureAsync`
  - 保持既有 telemetry schema 與 actionTaken 語義不變。
- Commands:
  - `dotnet build .\src\App\GoodWeb.App.csproj --no-restore -v minimal`
  - `dotnet test .\tests\Core.Tests\GoodWeb.Core.Tests.csproj --no-restore -v minimal`
  - `powershell -ExecutionPolicy Bypass -File .\scripts\audit-optimization.ps1`
- Build/Test Result:
  - Build: success（0 warning / 0 error）
  - Test: pass（34/34）
- Auto Checklist Result:
  - Report: `docs/優化審核報告.md`
  - Pass: 13
  - Fail: 0
- Manual Verification Steps:
  1. 觸發合法狀態轉移，確認仍產生 intent/committed 事件且欄位完整。
  2. 製造重複 idempotency key，確認仍產生 `idempotency-duplicate-skip`。
  3. 觸發 BrowserProcessExited(Failed)，確認 environment 事件與 recovery 事件仍可追蹤 operationId。
- Known Limitations:
  - 目前 `MainWindow` 仍有部分非核心路徑直接呼叫 `_logger`；會在 `T505` 統整收斂。
- Rollback:
  - 回退本 entry 涉及檔案並重跑 build/test/audit，確認恢復。

### [2026-02-19 02:45 UTC+8] Entry 79 - O5 第三批重構（T503: Navigation AppService）
- Scope: 抽離網址解析與導覽 URL 建構邏輯至 `SiteNavigationAppService`，降低 `MainWindow` 對導航規則細節的耦合。
- Deliverables:
  - `src/App/Services/SiteNavigationAppService.cs`
  - `src/App/MainWindow.xaml.cs`
  - `docs/ARCHITECTURE.md`
  - `artifacts/evidence/T503.md`
  - `docs/優化任務清單.md`
- Changes:
  - 新增 `SiteNavigationAppService`：
    - `ResolveAddressInput`（URL/搜尋 fallback + display name 生成）
    - `TryBuildUri`（補 `https://` 正規化）
    - `BuildTranslateUri`（翻譯頁導覽 URL 組裝）
  - `MainWindow` 改為統一呼叫 `_navigationAppService`：
    - 初始頁開站
    - 上方網址列導覽
    - 匯入網站批次開啟
    - 右鍵「翻譯這一頁」
  - 移除 `MainWindow` 內重複導航 helper（`ResolveInitialPageInput/LooksLikeUrlInput/TryBuildUri`）。
- Commands:
  - `dotnet build .\src\App\GoodWeb.App.csproj --no-restore -v minimal`
  - `dotnet test .\tests\Core.Tests\GoodWeb.Core.Tests.csproj --no-restore -v minimal`
  - `powershell -ExecutionPolicy Bypass -File .\scripts\audit-optimization.ps1`
- Build/Test Result:
  - Build: success（0 warning / 0 error）
  - Test: pass（34/34）
- Auto Checklist Result:
  - Report: `docs/優化審核報告.md`
  - Pass: 13
  - Fail: 0
- Manual Verification Steps:
  1. 初始頁輸入一般關鍵字，確認走搜尋 fallback 並新增對應站點。
  2. 初始頁或網址列輸入 `example.com`，確認正規化後導向 `https://example.com`。
  3. 右鍵執行「翻譯這一頁」，確認仍導到 translate URL 且站點可繼續操作。
- Known Limitations:
  - 目前 `TryBuildUri` 仍只接受 http/https 正規化策略；若需支援更多 scheme，待後續導航規則擴充。
- Rollback:
  - 回退本 entry 涉及檔案並重跑 build/test/audit，確認恢復。

### [2026-02-19 02:37 UTC+8] Entry 78 - O5 第二批重構（T502: Recovery AppService）
- Scope: 抽離 Recovery 協調狀態（env coordination、recreate guard、failure burst counter）至 `SiteRecoveryAppService`，讓 `MainWindow` 不再直接持有這些恢復策略狀態。
- Deliverables:
  - `src/App/Services/SiteRecoveryAppService.cs`
  - `src/App/MainWindow.xaml.cs`
  - `docs/ARCHITECTURE.md`
  - `artifacts/evidence/T502.md`
  - `docs/優化任務清單.md`
- Changes:
  - `SiteRecoveryAppService` 新增 failure burst counter 封裝：
    - `RecordRenderProcessExit(...)`
    - `RecordUnresponsive(...)`
    - `ClearSite(...)` 同步清理 burst counter + recreate guard。
  - `MainWindow` recovery 流程改為統一呼叫 `_recoveryAppService`：
    - `HandleBrowserProcessExitedAsync` / `HandleProcessFailedAsync` 的 env coordination 改走 service。
    - site/environment recreate storm guard 的 acquire/report 改走 service。
    - 移除 code-behind 內的 guard key helper 與本地 guard/coordinator/counter 欄位。
  - `ARCHITECTURE` 補充 Recovery AppService 的責任邊界。
- Commands:
  - `dotnet build .\src\App\GoodWeb.App.csproj --no-restore -v minimal`
  - `dotnet test .\tests\Core.Tests\GoodWeb.Core.Tests.csproj --no-restore -v minimal`
  - `powershell -ExecutionPolicy Bypass -File .\scripts\audit-optimization.ps1`
- Build/Test Result:
  - Build: success（0 warning / 0 error）
  - Test: pass（34/34）
- Auto Checklist Result:
  - Report: `docs/優化審核報告.md`
  - Pass: 13
  - Fail: 0
- Manual Verification Steps:
  1. 觸發 `RenderProcessExited`，確認仍會先 reload，連續故障後才進入 site recreate。
  2. 觸發 `BrowserProcessExited(Failed)`，確認 env coordination 仍可去重，且同環境僅一條恢復流程執行。
  3. 移除站點後檢查清理路徑，確認 recovery 狀態由 `SiteRecoveryAppService.ClearSite` 統一回收。
- Known Limitations:
  - 本輪僅完成 Recovery AppService 抽離；Navigation/Telemetry AppService（T503/T504）仍待後續拆分。
- Rollback:
  - 回退本 entry 涉及檔案並重跑 build/test/audit，確認恢復。

### [2026-02-19 02:56 UTC+8] Entry 82 - O6 第一批回歸（T601: K1~K6 故障注入）
- Scope: 建立 K1~K6 故障決策的可測策略層與回歸執行腳本，產出機械化測試報告。
- Deliverables:
  - `src/Core/Domain/ProcessFailureDecisionPolicy.cs`
  - `tests/Core.Tests/ProcessFailureDecisionPolicyTests.cs`
  - `scripts/run-fault-injection-regression.ps1`
  - `artifacts/reports/fault-injection-regression.json`
  - `artifacts/evidence/T601.md`
  - `docs/ARCHITECTURE.md`
  - `docs/優化任務清單.md`
- Changes:
  - 新增 `ProcessFailureDecisionPolicy`（K1~K6 純邏輯決策模型，避免 UI/WebView 時序耦合）。
  - 新增 6 條 K-series 單元測試，覆蓋 env recovery / site recreate escalation / observe-only 策略。
  - 新增回歸腳本 `run-fault-injection-regression.ps1`：
    - 使用 `--filter FullyQualifiedName~ProcessFailureDecisionPolicyTests`
    - 強制 `DOTNET_CLI_UI_LANGUAGE=en` 確保解析穩定
    - 輸出 JSON 報告到 `artifacts/reports/fault-injection-regression.json`
- Commands:
  - `powershell -ExecutionPolicy Bypass -File .\scripts\run-fault-injection-regression.ps1`
  - `dotnet build .\src\App\GoodWeb.App.csproj --no-restore -v minimal`
  - `dotnet test .\tests\Core.Tests\GoodWeb.Core.Tests.csproj --no-restore -v minimal`
  - `powershell -ExecutionPolicy Bypass -File .\scripts\audit-codebehind-surface.ps1`
  - `powershell -ExecutionPolicy Bypass -File .\scripts\audit-optimization.ps1`
- Build/Test Result:
  - Fault injection regression: pass（6/6）
  - Build: success（0 warning / 0 error）
  - Test: pass（40/40）
- Auto Checklist Result:
  - `audit-codebehind-surface`: PASS
  - `audit-optimization`: PASS=13 FAIL=0
- Manual Verification Steps:
  1. 執行 `run-fault-injection-regression.ps1`，確認產生 `fault-injection-regression.json` 且 `pass=true`。
  2. 檢查 report 的 `passedCount/failedCount/total` 是否為 `6/0/6`。
  3. 重跑全量 `dotnet test`，確認回歸測試未破壞既有 Core 測試。
- Known Limitations:
  - 目前為策略層故障注入；UI/WebView 端端對端故障注入需額外引入主機層測試夾具。
- Rollback:
  - 回退本 entry 涉及檔案並重跑上述命令確認恢復。

### [2026-02-19 03:03 UTC+8] Entry 83 - O6 第二批回歸（T602: 資源曲線分析）
- Scope: 建立可重跑的資源曲線分析流程，對 `ResourceSample` 進行 site + environment 聚合，輸出 JSON/Markdown 報告。
- Deliverables:
  - `scripts/analyze-resource-curves.ps1`
  - `artifacts/reports/resource-curve-analysis.json`
  - `docs/資源曲線分析報告.md`
  - `artifacts/evidence/T602.md`
  - `docs/ARCHITECTURE.md`
  - `docs/Testing_Playbook.md`
  - `docs/優化任務清單.md`
- Changes:
  - 新增 `analyze-resource-curves` 腳本：
    - 解析 `%LOCALAPPDATA%\GoodWeb\logs\events.jsonl`
    - 擷取 `ResourceSample`（WS/CPU）
    - 產生 site/environment 聚合與 minute 曲線
    - 缺少 `environmentKey` 時記錄推定來源（event/site-map/inferred-shared/inferred-per-site/unknown）
  - 輸出報告：
    - `resource-curve-analysis.json`（機械可讀）
    - `資源曲線分析報告.md`（人工審核）
  - `Testing_Playbook` 補上 O6 回歸命令。
- Commands:
  - `powershell -ExecutionPolicy Bypass -File .\scripts\analyze-resource-curves.ps1`
  - `dotnet build .\src\App\GoodWeb.App.csproj --no-restore -v minimal`
  - `dotnet test .\tests\Core.Tests\GoodWeb.Core.Tests.csproj --no-restore -v minimal`
  - `powershell -ExecutionPolicy Bypass -File .\scripts\audit-codebehind-surface.ps1`
  - `powershell -ExecutionPolicy Bypass -File .\scripts\audit-optimization.ps1`
- Build/Test Result:
  - Build: success（0 warning / 0 error）
  - Test: pass（40/40）
- Monitoring Sampling Summary:
  - Input events: `36749`
  - ResourceSample: `33722`
  - Parsed samples: `33722`
  - Overall WS Avg/Max/P95: `361.75/505/495 MB`
  - Overall CPU Avg/Max/P95: `0.2/49/0.1 %`
  - Distinct PID/Site: `50/116`
- Auto Checklist Result:
  - `audit-codebehind-surface`: PASS
  - `audit-optimization`: PASS=13 FAIL=0
- Manual Verification Steps:
  1. 執行 `analyze-resource-curves.ps1`，確認輸出 JSON 與 Markdown 報告。
  2. 檢查 JSON `topEnvironmentsByWorkingSet` 是否存在 `shared` 聚合視角。
  3. 檢查 Markdown 報告中的 Top Environments/Top Sites 是否有實際數值。
- Known Limitations:
  - 當舊樣本缺少 `environmentKey`，分析會使用 site-map/attribution 推定；精度受限於原始事件品質。
- Rollback:
  - 回退本 entry 涉及檔案，重跑五條命令確認恢復。

### [2026-02-19 03:09 UTC+8] Entry 84 - O6 第三批回歸（T603: MTTR/成功率/抖動率）
- Scope: 建立可重跑 KPI 分析腳本，從 `events.jsonl` 輸出 MTTR、成功率、抑制率、flapping 與資源抖動指標報告。
- Deliverables:
  - `scripts/analyze-recovery-kpi.ps1`
  - `artifacts/reports/recovery-kpi-report.json`
  - `docs/recovery-kpi-report.md`
  - `artifacts/evidence/T603.md`
  - `docs/ARCHITECTURE.md`
  - `docs/Testing_Playbook.md`
  - `docs/KNOWN_LIMITATIONS.md`
  - `docs/優化任務清單.md`
- Changes:
  - 新增 `analyze-recovery-kpi`：
    - operationId + phase 計算 MTTR（intent->committed）
    - success/suppression rate
    - process flapping rate（120 秒窗 >=3 次 ProcessEvent）
    - resource jitter index（meanAbsDeltaWS / avgWS）
  - 輸出 JSON/Markdown KPI 報告，便於機械檢查與人工審查。
  - 新增 `LIM-009` 說明舊日誌缺少 operationId/phase 時 MTTR 可能為 0。
- Commands:
  - `powershell -ExecutionPolicy Bypass -File .\scripts\analyze-recovery-kpi.ps1`
  - `powershell -ExecutionPolicy Bypass -File .\scripts\analyze-resource-curves.ps1`
  - `dotnet build .\src\App\GoodWeb.App.csproj --no-restore -v minimal`
  - `dotnet test .\tests\Core.Tests\GoodWeb.Core.Tests.csproj --no-restore -v minimal`
  - `powershell -ExecutionPolicy Bypass -File .\scripts\audit-codebehind-surface.ps1`
  - `powershell -ExecutionPolicy Bypass -File .\scripts\audit-optimization.ps1`
- Build/Test Result:
  - Build: success（0 warning / 0 error）
  - Test: pass（40/40）
- Monitoring Sampling Summary:
  - Parsed events: `36749`
  - ProcessEvent: `126`
  - ResourceSample: `33722`
  - MTTR operation count: `0`
  - SuccessRate/SuppressionRate: `0% / 0%`
  - FlappingRate: `100%`
  - OverallResourceJitterIndex: `0.0441`
- Auto Checklist Result:
  - `audit-codebehind-surface`: PASS
  - `audit-optimization`: PASS=13 FAIL=0
- Manual Verification Steps:
  1. 執行 `analyze-recovery-kpi.ps1`，確認輸出 JSON/Markdown 報告存在。
  2. 檢查 JSON `kpi` 欄位含 `mttrSeconds/successRatePercent/flappingRatePercent/overallResourceJitterIndex`。
  3. 對照 `LIM-009`，確認舊日誌缺 operationId 時 MTTR 為 0 的解釋一致。
- Known Limitations:
  - KPI 受事件欄位完整性影響；舊日誌在 operationId/phase 缺失時，MTTR 與成功率不可直接做版本比較。
- Rollback:
  - 回退本 entry 涉及檔案，重跑六條命令確認恢復。

### [2026-02-19 03:12 UTC+8] Entry 85 - O6 最終審核（T604: 全 Gate）
- Scope: 執行最終全 Gate 並完成交付審核，確認任務勾選、evidence、build/test、審核腳本一致。
- Deliverables:
  - `artifacts/evidence/T604.md`
  - `docs/優化任務清單.md`
  - `docs/PROGRESS.md`
  - `docs/優化審核報告.md`
- Commands:
  - `powershell -ExecutionPolicy Bypass -File .\scripts\run-fault-injection-regression.ps1`
  - `powershell -ExecutionPolicy Bypass -File .\scripts\analyze-resource-curves.ps1`
  - `powershell -ExecutionPolicy Bypass -File .\scripts\analyze-recovery-kpi.ps1`
  - `dotnet build .\src\App\GoodWeb.App.csproj --no-restore -v minimal`
  - `dotnet test .\tests\Core.Tests\GoodWeb.Core.Tests.csproj --no-restore -v minimal`
  - `powershell -ExecutionPolicy Bypass -File .\scripts\audit-codebehind-surface.ps1`
  - `powershell -ExecutionPolicy Bypass -File .\scripts\audit-optimization.ps1`
- Build/Test Result:
  - Build: success（0 warning / 0 error）
  - Test: pass（40/40）
- Auto Checklist Result:
  - `run-fault-injection-regression`: PASS
  - `analyze-resource-curves`: PASS
  - `analyze-recovery-kpi`: PASS
  - `audit-codebehind-surface`: PASS
  - `audit-optimization`: PASS=13 FAIL=0
- Manual Verification Steps:
  1. 確認 `docs/優化任務清單.md` 內 O6 任務 `T601~T604` 全部勾選且 evidence 檔存在。
  2. 檢查 `docs/優化審核報告.md` 最終為 `PASS=13 FAIL=0`。
  3. 檢查 `artifacts/evidence/T604.md` 是否記錄完整 Gate 命令與輸出。
- Known Limitations:
  - 指標解讀仍受 `LIM-009`（舊日誌欄位缺失）影響，需用新 schema 日誌觀察趨勢。
- Rollback:
  - 回退本 entry 涉及檔案並重跑全 Gate，確認恢復到前一版本。

### [2026-03-11 01:20 UTC+8] Entry 86 - Windows 發佈與開源倉庫整理
- Scope: 修正 WebView2 publish 衝突、補齊公開倉庫檔案、加入 Windows 發佈 workflow。
- Why: 需要穩定產出 `win-x64` `.exe`，並把本地工作目錄整理成可公開推送的 Git 倉庫。
- Deliverables:
  - `src/App/GoodWeb.App.csproj`
  - `src/Diagnostics/GoodWeb.Diagnostics.csproj`
  - `.gitignore`
  - `README.md`
  - `LICENSE`
  - `.github/workflows/publish-win-x64.yml`
- Commands:
  - `dotnet publish src/App/GoodWeb.App.csproj -c Release -r win-x64 --self-contained false -p:EnableWindowsTargeting=true -o publish/win-x64`
  - `dotnet test tests/Core.Tests/GoodWeb.Core.Tests.csproj -c Release`
  - `zip -r -FS publish/GoodWeb-win-x64.zip publish/win-x64`
- Build/Test Result:
  - Publish: success，已產出 `publish/win-x64/GoodWeb.App.exe`
  - Package: success，已產出 `publish/GoodWeb-win-x64.zip`
  - Test: failed（目前環境僅安裝 .NET 10 runtime，缺少 `Microsoft.NETCore.App 8.0.0`，無法執行 net8 測試宿主）
- Manual Verification Steps:
  1. 在 Windows 主機安裝 WebView2 Runtime 後啟動 `publish/win-x64/GoodWeb.App.exe`。
  2. 驗證多站點新增、切換、Suspend/Resume/Recover 流程可正常運作。
  3. 推送到 GitHub 後執行 `publish-win-x64` workflow，確認可取得 `GoodWeb-win-x64` artifact。
- Monitoring Summary:
  - sampled pid: N/A（本次以建置與倉庫整理為主）
  - memory/cpu snapshot: N/A
  - attribution note: N/A
- Known Limitations touched: LIM-004（WebView2 runtime 需求）
- Rollback: 回退上述 project/docs/workflow 檔案，恢復原 project reference 關係與忽略規則。

### [2026-03-11 01:33 UTC+8] Entry 87 - GitHub Actions publish restore 修正
- Scope: 修正 `publish-win-x64` workflow 在 GitHub Actions 上的 publish 失敗。
- Why: `Restore` 未針對 `win-x64` 產生資產，但 `Publish app` 使用 `--no-restore`，導致 `NETSDK1047`。
- Deliverables:
  - `.github/workflows/publish-win-x64.yml`
  - `docs/PROGRESS.md`
- Commands:
  - `gh run view 22915452825 --repo cmuyojklofr-tech/GoodWeb --log-failed`
  - `git push origin main`
- Build/Test Result:
  - Root cause: `project.assets.json` 缺少 `net8.0-windows/win-x64` target
  - Fix: 移除 publish 階段的 `--no-restore`，讓 publish 針對 RID 自行 restore
- Manual Verification Steps:
  1. Push 修正到 `main`。
  2. 觀察新的 `publish-win-x64` run。
  3. 確認 `Publish app` 與 `Upload artifact` 均成功。
- Monitoring Summary:
  - sampled pid: N/A（CI 修正）
  - memory/cpu snapshot: N/A
  - attribution note: N/A
- Known Limitations touched: 無新增
- Rollback: 將 workflow 還原到前一版，重新檢查 restore/publish 分工。

### [2026-03-11 02:05 UTC+8] Entry 88 - Linux 桌面殼移植
- Scope: 新增 `src/LinuxApp` Avalonia 專案，讓 GoodWeb 在 Linux 上具備可執行版本。
- Why: 現有 WPF + WebView2 方案是 Windows-only，需要一個可在 Linux 編譯/發佈的版本承接站點管理工作流。
- Deliverables:
  - `src/LinuxApp/*`
  - `scripts/publish-linux-x64.sh`
  - `GoodWeb.Workbench.sln`
  - `README.md`
  - `docs/ARCHITECTURE.md`
  - `docs/DEPENDENCIES.md`
  - `docs/PROGRESS.md`
- Commands:
  - `dotnet build src/LinuxApp/GoodWeb.Linux.csproj`
  - `dotnet publish src/LinuxApp/GoodWeb.Linux.csproj -c Release -r linux-x64 --self-contained false -o publish/linux-x64`
- Build/Test Result:
  - Linux build: success
  - Linux publish: success
  - Note: Linux 版目前用系統瀏覽器開站，不含內嵌 WebView 與 Windows 平台診斷
- Manual Verification Steps:
  1. 在 Linux 桌面環境執行 `dotnet run --project src/LinuxApp/GoodWeb.Linux.csproj -c Release`。
  2. 新增一個網址並點 `Open in Browser`，確認 `xdg-open` 會啟動系統瀏覽器。
  3. 切換 `Active / Low Memory / Suspend / Unplug`，確認狀態與 `settings.json` 能持久化。
- Monitoring Summary:
  - sampled pid: N/A（Linux 版目前不追蹤外部瀏覽器進程）
  - memory/cpu snapshot: N/A
  - attribution note: Linux shell 僅維護 GoodWeb 自己的狀態
- Known Limitations touched: LIM-010
- Rollback: 回退 `src/LinuxApp`、腳本與文件更新，並將 solution 移除該專案。
