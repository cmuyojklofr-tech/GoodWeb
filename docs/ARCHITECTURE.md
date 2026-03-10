# ARCHITECTURE

## 1. 分層與目錄
- `src/App`：WPF Shell、MVVM、主題、拖曳交互、導航。
- `src/LinuxApp`：Avalonia Linux shell、站點清單管理、狀態標記、系統瀏覽器啟動。
- `src/Core`：Domain model、狀態機、策略、設定 schema、URL sanitize policy。
- `src/Platform`：WebView2 host/adapters、profile/environment、process/resource sampling、故障事件接線。
- `src/Diagnostics`：診斷 view models、event projection、log query。
- `tests`：Core/Policy/Serializer/State machine 單元測試。

## 2. 核心模型
- `SiteLifecycleState`：`Active | KeepAliveLowMem | Suspended | Unplugged`
- `SiteContainerRecord`：`siteId/workspaceId/displayName/url/currentState/lastActive/isSuspended/browserPid/memoryTarget/lastError`
- `WorkspaceSettings`：隔離模式、日誌策略、診斷採樣頻率、主題。

### 2.1 目前實作對應
- `src/Core/Domain/SiteStateMachine.cs`：合法/非法轉移規則與拒收原因。
- `src/Core/Policies/UrlSanitizer.cs`：預設 URL 去敏（移除 query/fragment）。
- `src/Platform/WebView/WebViewEnvironmentPool.cs`：Shared/Isolated profile 環境建立。
- `src/Platform/WebView/WebViewLifecycleService.cs`：Active/LowMem/Suspend 對應 WebView2 API。
- `src/App/Services/SiteLifecycleAppService.cs`：狀態遷移前置（state machine 驗證、idempotency 去重、operationId）。
- `src/App/Services/SiteRecoveryAppService.cs`：Recovery 協調（K1 env coordination、site/env recreate storm guard、failure burst counters）。
- `src/App/Services/SiteNavigationAppService.cs`：網址解析（URL vs 搜尋 fallback）、翻譯導覽 URL 建構。
- `src/App/Services/SiteTelemetryAppService.cs`：DiagnosticEvent 組裝/寫入統一層（預設 correlationId、sanitize URL、attribution）。
- `src/App/MainWindow.xaml.cs`：UI 命令編排、WebView2 控制、恢復策略、診斷同步。
- `scripts/audit-codebehind-surface.ps1`：MainWindow code-behind 表面積審核（禁止 direct DiagnosticEvent writes）。
- `src/Core/Domain/ProcessFailureDecisionPolicy.cs`：K1~K6 故障決策策略（可故障注入測試）。
- `scripts/run-fault-injection-regression.ps1`：K1~K6 回歸測試執行器與報告產物（`artifacts/reports/fault-injection-regression.json`）。
- `scripts/analyze-resource-curves.ps1`：資源曲線分析器（site + environment 聚合，輸出 JSON/Markdown 報告）。
- `scripts/analyze-recovery-kpi.ps1`：復原 KPI 分析器（MTTR/成功率/抖動率，輸出 JSON/Markdown 報告）。
- `src/App/ViewModels/MainWindowViewModel.cs`：站點搜尋與 workspace 分組（CollectionView GroupDescriptions）。
- `src/LinuxApp/MainWindow.axaml(.cs)`：Linux 版主殼，使用 shared settings/state machine，網站透過 `xdg-open` 交給系統瀏覽器。

## 3. 狀態機

### 3.1 合法轉移
- Active -> KeepAliveLowMem / Suspended / Unplugged
- KeepAliveLowMem -> Active / Suspended / Unplugged
- Suspended -> Active / KeepAliveLowMem / Unplugged
- Unplugged -> Active（透過重建）

### 3.2 非法轉移（需阻擋+原因）
- Unplugged -> Suspended
- Unplugged -> KeepAliveLowMem
- 同狀態重入（例如 Active->Active）

### 3.3 API 映射
- Active：`MemoryUsageTargetLevel = Normal`。
- KeepAliveLowMem：`MemoryUsageTargetLevel = Low`（best effort）。
- Suspended：`TrySuspendAsync` / `Resume`，觀測 `IsSuspended`。
- Unplugged：`Close/Dispose`，再啟用時重建 + Navigate。

## 4. 隔離策略
- `SharedProfile`：共用 Environment/UDF，優點是共享登入；缺點是資源歸因粗。
- `IsolatedPerSite`：每站獨立 UDF/Environment，優點是隔離強；缺點是 RAM/啟動成本更高。
- `SharedProfile` 的 UDF 目前採「單進程鎖定」策略：
  - 若偵測同一 UDF 被其他 GoodWeb 進程占用，會拒絕建立 Shared 環境並回報錯誤（不做隱式搶占）。
  - 目的：避免多進程共享 UDF 競態造成恢復流程與資料夾操作衝突。
- 模式切換語義：
  - 切換僅影響「後續新建或重建」分頁。
  - 既有分頁需重建/重開才會完整套用新模式。
  - UI 會先提示確認；取消則回滾到原模式（不提交設定）。

## 5. 隱私與安全
- 預設 URL sanitize：僅 `host + path`，移除 query/fragment。
- 禁止紀錄頁面內容、輸入內容、DOM。
- 禁止通用高權限注入；如需快捷鍵注入，必須 allowlist 並記錄於 docs。
- 中鍵自動捲動屬「最小注入」：僅使用者在網頁區明確觸發後執行 `window.scrollBy(...)`，且僅限 `http/https` 站點。

## 5.1 Linux 殼差異
- Linux 版不直接承載網頁內容，僅維護 GoodWeb 的站點資料、狀態與工作區。
- `Active` 在 Linux 版代表「已透過系統瀏覽器開啟」；不等價於 Windows 版的內嵌前台分頁實例。
- `KeepAliveLowMem` / `Suspended` / `Unplugged` 在 Linux 版目前是工作流狀態，不直接控制外部瀏覽器進程。

## 6. 事件流
1. UI 命令或拖放 -> `Core.SiteStateMachine.TryTransition`
2. 成功後由 App 協調器呼叫 Platform 對應操作
3. Platform 回傳觀測值（pid/suspend/memory target）
4. Diagnostics 更新與 JSONL log 寫入

## 7. Build/Test Gate
- Build：`dotnet build`
- Test：`dotnet test`
- 若新增依賴：更新 `docs/DEPENDENCIES.md`
- 若行為不確定：更新 `docs/KNOWN_LIMITATIONS.md`
