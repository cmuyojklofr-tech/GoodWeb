# GoodWeb 專案整體架構深度分析報告

## 1. 分析範圍與方法
- 分析時間點：2026-02-10（以目前工作區內容為準）。
- 檔案範圍：排除 `bin/obj/.vs` 產物後，分析根目錄、`src/*`、`tests/*`、`docs/*`、資產與輔助檔案。
- 目標：
1. 產出整體檔案架構（資料夾與責任分工）。
2. 深入到每個程式碼檔案（`.cs` / `.xaml` / `.csproj` / `.sln` / 主要設定檔）的代碼架構說明。
3. 產出跨模組依賴與資料流（UI -> Domain -> Platform -> Diagnostics）的自然語言化描述。

---

## 2. 專案整體檔案架構

### 2.1 根目錄分區
`GoodWeb` 目前可分為 8 個主要區：
1. `src/`：產品程式碼主體（App/Core/Platform/Diagnostics）。
2. `tests/`：Core 層單元測試。
3. `docs/`：架構、計畫、測試劇本、已知限制、進度紀錄。
4. `logo/`：Logo 原始圖（專案外層資產來源）。
5. `ChromeBookExport/`：Chrome 書籤匯入樣本資料。
6. `臨時東西/`：暫存文字構想資料。
7. 根目錄 build/solution/config 檔案：`.sln`、`Directory.Build.props`、`AGENTS*.md`。
8. 執行輸出紀錄：`run_app.log`、`restore_app_after_logo.log`（運行歷程，非核心程式碼）。

### 2.2 程式碼層級架構（logical）
整體採四層：
1. `src/App`：WPF 視圖與應用協調（實際上承擔大量 orchestration）。
2. `src/Core`：純 Domain 與 policy（狀態機、設定模型、URL sanitize）。
3. `src/Platform`：WebView2 週期控制、資源採樣、結構化日誌落盤。
4. `src/Diagnostics`：診斷資料模型（提供 UI 綁定）。

依賴方向：
- `App -> Diagnostics -> Platform -> Core`
- `Platform -> Core`
- `Core` 不反向依賴其他層。

---

## 3. 建置與配置架構

### 3.1 Solution 與專案拓撲
- `GoodWeb.Workbench.sln`
  - `src/App/GoodWeb.App.csproj`
  - `src/Core/GoodWeb.Core.csproj`
  - `src/Platform/GoodWeb.Platform.csproj`
  - `src/Diagnostics/GoodWeb.Diagnostics.csproj`
  - `tests/Core.Tests/GoodWeb.Core.Tests.csproj`

### 3.2 目標框架與套件策略
- `GoodWeb.App.csproj`：`net8.0-windows` + `UseWPF=true` + `Microsoft.Web.WebView2`。
- 其餘程式庫與測試主要為 `net8.0`。
- `Directory.Build.props`：
  - 關閉 static graph restore（降低既有環境 restore 不穩定問題）。
  - 將 `MSB3277` 降為 message，避免 WebView2/WindowsBase 警告噪音影響日常建置可讀性。

### 3.3 AGENTS 規範雙軌
- `AGENTS.md`：目前短版 repo 規範（WPF 原生 UI、WebView2 真實導覽、logging 最小化、分層依賴）。
- `AGENTS..md`：長版工程契約（更完整硬限制、驗收流程、事件可觀測規範）。

結論：實際上存在「短版 + 長版」雙規範文件，功能上互補，但治理上建議後續整併，避免未來規範漂移。

---

## 4. 逐檔代碼架構分析

## 4.1 Core 層（Domain + Policy + Settings）

### `src/Core/Domain/SiteLifecycleState.cs`
- 定義三組核心 enum：
1. `SiteLifecycleState`：`Active/KeepAliveLowMem/Suspended/Unplugged`。
2. `IsolationMode`：`SharedProfile/IsolatedPerSite`。
3. `MemoryTargetMode`：`Normal/Low/Unknown`。
- 角色：整個系統狀態語意原點。

### `src/Core/Domain/SiteContainerRecord.cs`
- Site 實體資料模型：
  - `SiteId/WorkspaceId/DisplayName/Url`
  - 動態狀態：`State/IsSuspended/MemoryTarget/PID/LastError/LastActiveUtc/LastEventUtc`
- 角色：App 層建立 ViewModel 時的資料來源 DTO。

### `src/Core/Domain/StateTransitionResult.cs`
- `record` 型封裝：`IsAllowed/From/To/Reason`。
- 提供 `Allowed(...)`、`Blocked(...)` 工廠方法。
- 角色：狀態機決策結果統一回傳格式。

### `src/Core/Domain/SiteStateMachine.cs`
- `ValidateTransition(from, to)` 實作完整轉移矩陣。
- 規則重點：
1. 同狀態重入阻擋。
2. `Unplugged -> Active` 允許。
3. `Unplugged -> Suspended/KeepAliveLowMem` 明確阻擋。
- 角色：Domain 層唯一狀態合法性判斷器。

### `src/Core/Policies/UrlSanitizer.cs`
- `Sanitize(Uri?, includeQuery, includeFragment)`。
- 預設只保留 `scheme://host/path`。
- 角色：隱私預設政策落地點，供 logger/diagnostics 共用。

### `src/Core/Settings/AppSettings.cs`
- 設定主模型：
  - 主題、隔離模式、log URL 可見範圍、採樣間隔。
  - `SitePreferences`、`PersistedSites`、`ClosedSiteProfileBindings`。
- 關鍵設計：
  - `ClosedSiteProfileBindings` 讓 Isolated 模式可選擇重用舊站 profile（保留登入）。

### `src/Core/Settings/AppSettingsSerializer.cs`
- JSON 載入/儲存入口：
  - `LoadOrCreate(path)`：檔案不存在會寫 default。
  - `Save(path, settings)`：確保目錄存在再落檔。
- 角色：App 關閉前/啟動時持久化主路徑。

### `src/Core/GoodWeb.Core.csproj`
- 僅 `net8.0`，不含 UI/WebView 依賴。
- 角色：確保 Domain 可測試、可移植。

---

## 4.2 Platform 層（WebView 執行環境 + 觀測）

### `src/Platform/WebView/WebViewEnvironmentPool.cs`
- 以 `ConcurrentDictionary<string, Lazy<Task<CoreWebView2Environment>>>` 做 environment 池化。
- key 策略：
  - Shared 模式：固定 key `shared`。
  - Isolated 模式：`siteId`。
- 角色：把 profile/UDF 管理從 App 抽離。

### `src/Platform/WebView/WebViewLifecycleService.cs`
- `ApplyAsync(core, target)` 將 Domain state 映射到 WebView2 API。
- 映射：
1. `Active` -> `MemoryUsageTargetLevel.Normal` + `Resume()`
2. `KeepAliveLowMem` -> `MemoryUsageTargetLevel.Low` + `Resume()`
3. `Suspended` -> `TrySuspendAsync()`
- 錯誤分類：
  - `SuspendReturnedFalse`
  - `DisposedInvalidOperation`
  - `RpcDisconnectedCom`
  - `ComFailure`
- 角色：WebView lifecycle 行為封裝與錯誤語意化。

### `src/Platform/Process/ResourceSample.cs`
- 採樣結果 record：時間、PID、WS、PrivateBytes、CPU%、Attribution。

### `src/Platform/Process/ProcessResourceSampler.cs`
- 透過 `Process.TotalProcessorTime` + 前次快照差分估算 CPU%。
- 採樣失敗直接吞例外並回 `null`（best effort）。

### `src/Platform/Logging/DiagnosticEvent.cs`
- 診斷事件結構（JSONL 一行一事件）：
  - eventType、site/workspace、狀態前後、pid、memory/suspend、action、error、instanceId。

### `src/Platform/Logging/IDiagnosticLogger.cs`
- 最小 logger 抽象：`WriteAsync(DiagnosticEvent)`。

### `src/Platform/Logging/JsonlDiagnosticLogger.cs`
- 以 `SemaphoreSlim` 保證 append 序列化。
- 寫入目標：local JSONL 檔案。

### `src/Platform/GoodWeb.Platform.csproj`
- 依賴 `Core` + `Microsoft.Web.WebView2`。
- 角色：平台適配層，不含 WPF 視圖。

---

## 4.3 Diagnostics 層（ViewModel 支撐）

### `src/Diagnostics/ViewModels/ObservableObject.cs`
- INotifyPropertyChanged 基底 + `SetProperty`。

### `src/Diagnostics/ViewModels/DiagnosticsStore.cs`
- `ObservableCollection<SiteDiagnosticsItem>` 容器。
- `GetOrCreate(siteId, workspace, displayName)` 確保同站單一診斷實體。

### `src/Diagnostics/ViewModels/SiteDiagnosticsItem.cs`
- 診斷欄位：
  - `State/UrlSanitized/IsSuspended/MemoryTarget/Pid/LastError/LastEventUtc/Attribution`
- 包含中文顯示轉換屬性：`StateDisplay/MemoryTargetDisplay/AttributionDisplay`。

### `src/Diagnostics/GoodWeb.Diagnostics.csproj`
- 依賴 `Core` + `Platform`，不依賴 App。

---

## 4.4 App 層（WPF UI + Orchestration）

### `src/App/App.xaml`
- 全域資源字典中心：
  - 色票、按鈕樣式、文字框樣式、卡片樣式、drop zone 樣式。
- 角色：視覺主題與控件樣式統一入口。

### `src/App/App.xaml.cs`
- 空 Application code-behind（啟動點主要在 XAML `StartupUri`）。

### `src/App/AssemblyInfo.cs`
- `ThemeInfo` 設定。

### `src/App/Models/SiteCombatSnapshot.cs`
- 射擊模式快照 DTO：
  - `SiteId/DisplayName/WorkspaceId/State/FaviconSource/SourceUrl`。

### `src/App/Models/SiteListExchangeDocument.cs`
- 匯入匯出資料結構：
  - `SiteListExchangeDocument` + `SiteListExchangeItem`。

### `src/App/ViewModels/MainWindowViewModel.cs`
- 主畫面狀態容器：
  - `Sites`、`FilteredSites`、`SelectedSite`、`SearchText`、`TabItemWidth`、`IsolationMode`。
- 提供：
  - `AddSite()`、`MoveSite()`、`FindSite()`、`RefreshSitesView()`。
- 重點：分頁拖曳重排規則（含 pinned 分頁不可跨類型重排）。

### `src/App/ViewModels/SiteViewModel.cs`
- 單站 VM，包裝 site 全部 UI 綁定欄位。
- 包含顯示轉換屬性：
  - `StateDisplay`、`MemoryTargetDisplay`。
- favicon 策略：
  - 預設 `pack://application:,,,/Assets/LogoNocolorDisplay.png`。

### `src/App/AddSiteDialog.xaml` + `.cs`
- 新增網站輸入對話框（name/url/workspace）。
- code-behind 只處理 confirm/cancel 與欄位取值。

### `src/App/TextPromptDialog.xaml` + `.cs`
- 通用單欄文字輸入對話框（重命名/群組等用途）。

### `src/App/PixelShooterWindow.xaml`
- 射擊模式視圖：
  - Canvas 3D-like rendering 區。
  - 模式切換（凍結/低記憶體/啟用）radio。
  - 暫停 overlay。

### `src/App/PixelShooterWindow.xaml.cs`
- 以 `DispatcherTimer` 驅動場景重繪與連發。
- 核心架構：
1. 由外部注入兩個委派：
   - `_snapshotProvider`：拉取站點快照。
   - `_applyState`：回寫命中狀態到主系統。
2. 內部做 3D 投影近似渲染、命中判斷、滑鼠鎖定、auto-fire。
3. 命中後僅透過 callback 回主窗口，不直接觸碰 MainWindow 狀態容器。

### `src/App/MainWindow.xaml`
- 單窗口整合 UI，主要區塊：
1. Top strip：分頁列 + 窗口控制 + 新增/設定入口。
2. Command bar：導航欄 + 射擊入口 + 收合。
3. WebView host：中央內容區 + 中鍵自動捲動指示器。
4. Popup 層：初始頁、狀態點、toast、拖曳預覽、設定 flyout。
- 事件密集，幾乎所有互動透過 code-behind handlers。

### `src/App/MainWindow.xaml.cs`（核心協調器）
- 本專案最關鍵檔案（約 3,100 行），是 UI + 應用服務 + 部分平台流程的集中實作。
- 主要職責群組：
1. 啟動與恢復：載入設定、還原分頁與狀態、初始化 timers。
2. 分頁生命週期：新增/關閉/複製/重命名/固定/群組。
3. 狀態轉移編排：`TransitionSiteAsync`（鎖、狀態驗證、WebView apply、重試、recovery、log）。
4. WebView 實例管理：`EnsureWebViewAsync`、`SiteWebViewHandle`、事件掛載/拆卸、`EvictWebView`。
5. 導航與地址列：前進後退/網址輸入/初始頁輸入推導（URL vs 搜尋字）。
6. Favicon pipeline：快取、背景抓取、WebView 內部 favicon 更新、fallback。
7. Import/Export：JSON 與 Chrome bookmark HTML 解析。
8. Diagnostics 與 logging：resource sample、event writing、popup feedback。
9. 特殊互動：中鍵凍結、WebView 中鍵自動捲動、tab 拖曳重排、全螢幕。
10. 關閉清理：timer stop、WebView teardown、lock dispose、settings persist。

評估：此檔案實質是「單體 orchestrator」。功能完整，但責任高度集中，後續擴展成本主要由這裡承擔。

### `src/App/GoodWeb.App.csproj`
- WPF 可執行專案。
- 依賴 `Diagnostics` 專案與 WebView2 套件。
- 內含 App 使用資源圖檔引用。

---

## 4.5 Tests 層

### `tests/Core.Tests/SiteStateMachineTests.cs`
- 驗證轉移矩陣合法/非法案例。

### `tests/Core.Tests/UrlSanitizerTests.cs`
- 驗證 URL 預設去敏與 opt-in 顯示 query/fragment。

### `tests/Core.Tests/AppSettingsSerializerTests.cs`
- 驗證設定序列化 round-trip。

### `tests/Core.Tests/GoodWeb.Core.Tests.csproj`
- xUnit 測試專案與必要測試套件。

---

## 5. 跨模組關係與資料流（重點）

## 5.1 生命週期主流程（UI -> Domain -> Platform -> Diagnostics）
1. 使用者在 `MainWindow` 觸發動作（按鈕/右鍵/拖曳/中鍵/射擊回調）。
2. `MainWindow.TransitionSiteAsync` 先呼叫 `SiteStateMachine.ValidateTransition`（Domain 規則）。
3. 若目標非 `Unplugged`，透過 `EnsureWebViewAsync` 確保實例，接著調 `WebViewLifecycleService.ApplyAsync`（Platform）。
4. 寫回 `SiteViewModel`（state/suspend/memory/pid/time/error）。
5. 透過 `DiagnosticsStore` 同步診斷顯示，並寫入 `JsonlDiagnosticLogger`。
6. UI popup、狀態點、網址欄、webview 可見性一併刷新。

## 5.2 WebView 失敗恢復流程
1. `CoreWebView2.ProcessFailed` 事件觸發。
2. `HandleProcessFailedAsync` 根據 failure kind 決定 `Reload` 或 `Unplug + Recreate`。
3. recovery 過程寫入 `ProcessEvent/Recovery/Error` 類事件。
4. 若進程退出，重新 `TransitionSiteAsync(...Active...)` 重建實例。

## 5.3 設定持久化與啟動還原
1. 啟動：`AppSettingsSerializer.LoadOrCreate(settings.json)`。
2. `RestoreSitesFromSettingsAsync` 還原分頁列表與最後狀態。
3. 關閉或重大操作後：`PersistSettings()` 將 sites 與偏好回寫 `settings.json`。

## 5.4 Favicon 流程
1. 開站或啟動後背景預抓（Google S2 + `/favicon.ico`）。
2. WebView navigation 完成後再嘗試 `GetFaviconAsync` 更新快取。
3. 失敗時保留 fallback，不讓 UI 圖示空白。

## 5.5 射擊模式回寫流程
1. `MainWindow` 開啟 `PixelShooterWindow` 並注入 snapshot provider + apply callback。
2. 射擊命中後 `PixelShooterWindow` 呼叫 `_applyState(siteId, targetState)`。
3. callback 回到 `MainWindow.ApplyCombatModeToSiteAsync`，再經 `TransitionSiteAsync` 套用。
4. 設計上刻意避免 combat 模式強制切換主畫面當前網站（以 reason `combat-*` 判斷）。

---

## 6. 檔案架構與代碼架構總結（自然語言）

GoodWeb 的整體檔案架構是典型「多專案分層 + 單 UI 協調核心」：
- 檔案層面看起來有 Core/Platform/Diagnostics 的乾淨分離。
- 代碼層面真正的業務編排重心集中在 `MainWindow.xaml.cs`。
- Core 層保持純粹，專注在狀態語意與設定模型，測試也以這層為主。
- Platform 層把 WebView2 生命周期、process 採樣、logger 做了可重用封裝。
- Diagnostics 層提供 UI 可觀測資料模型，讓狀態與診斷同步可視化。
- App 層除了 UI，還包含大量流程控制（恢復、重試、匯入匯出、favicon、auto-scroll、combat callback），因此擁有最大複雜度。

整體上，本專案不是「鬆散拼接」，而是有明確狀態機核心與可觀測設計；但擴展風險集中在主窗口 code-behind 的持續膨脹。若未來要再擴展功能，最先需要治理的是 App 層 orchestrator 的拆分策略。

---

## 7. 已完成項目對照（本次要求）
1. 已完成：在專案內新增分析報告檔（本文件）。
2. 已完成：報告包含整體檔案架構 + 逐檔代碼架構自然語言說明。
3. 已完成：報告加入跨模組依賴與資料流（UI/Domain/Platform/Diagnostics）整體闡述。
