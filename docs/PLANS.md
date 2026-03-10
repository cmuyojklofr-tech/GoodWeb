# EXEC_PLAN / PLANS

## 1. 目標與硬約束對齊
- 目標：建立 Windows 原生桌面「多站點 Web 工作台」，支援多站並存、生命週期管理、可觀測診斷。
- 硬約束：
  - UI 僅 WPF（禁止 HTML UI shell）。
  - 網站僅由 WebView2 導覽真實 URL（禁止快照/離線重建/DOM 還原）。
  - 多站切換不重建未顯示站點（除非手動或策略觸發）。
  - 預設隱私最小化記錄（URL 去 query/fragment，且不記內容/輸入）。
  - 注入僅 allowlist、最小化、文件化。

## 2. 需求拆分與驗收

### Phase 0 文件先行
- 交付：`ARCHITECTURE`、`DEV_MONITORING_SPEC`、`KNOWN_LIMITATIONS`、`PROGRESS`、`DEPENDENCIES`、本計畫。
- 驗收：文件可直接指導 build/test、狀態機、隔離策略、監控與回滾。
- 風險：需求歧義。
- 回滾：以文件版本回退，不影響可執行碼。

### Phase 1 最小可跑骨架
- 交付：Solution + `src/App`/`src/Core`/`src/Platform`/`src/Diagnostics` + `tests`，可新增 2 站、切換不重建、Unplug 後可重建。
- 驗收：
  - `dotnet build` 成功。
  - 手動：新增兩站 -> 切換 -> 原站仍存活；Unplug -> Re-activate 後重建導覽。
- 風險：WebView2 初始化與 WPF threading。
- 回滾：保留核心 domain 與 mock host，暫停真實 WebView2 綁定。

### Phase 2 狀態機落地
- 交付：Active/KeepAliveLowMem/Suspended/Unplugged 轉移規則、非法轉移阻擋原因、命令入口（按鈕+拖曳）。
- 驗收：單元測試覆蓋合法/非法轉移；UI 顯示阻擋原因。
- 風險：Suspend/Resume API 行為受網站與平台影響。
- 回滾：保持狀態機 pure domain，不回退資料模型。

### Phase 3 診斷/日誌/故障恢復
- 交付：JSONL 結構化日誌、Diagnostics 抽屜、ProcessFailed 事件與 Reload/Recreate 恢復流程。
- 驗收：
  - 產生日誌事件：Navigation/StateTransition/ProcessEvent/ResourceSample/Error/Recovery。
  - Diagnostics 顯示 state、sanitized URL、pid、IsSuspended、lastError。
- 風險：共享進程下歸因精度。
- 回滾：保持事件模型，降級為 shared/not attributable 標示。

### Phase 4 隔離策略與設定
- 交付：SharedProfile / IsolatedPerSite 模式、設定持久化、啟動時套用。
- 驗收：切換策略後新增站點按策略建立 Environment/UDF。
- 風險：模式切換對既有 session 行為。
- 回滾：設定回退到 SharedProfile。

### Phase 5 UI 完整交互與主題
- 交付：左清單搜尋與 workspace 分組、中間內容區、右診斷抽屜、拖曳狀態管理、深淺主題。
- 驗收：操作可視且不阻塞 UI；非法拖放可觀測提示；切換主題即時生效。
- 風險：大量 UI 事件互動一致性。
- 回滾：保留按鈕控制為主，拖曳入口可 feature flag 關閉。

## 3. 設計摘要（跨 Phase）
- 單一真實來源：`Core.SiteContainerRecord` + `Core.SiteStateMachine`。
- App 層只做編排；Platform 層包 WebView2 API；Diagnostics 層純顯示與查詢。
- 生命週期操作皆 async + cancellation；任何失敗回報到 `StateTransitionResult.Reason` 與 `Error` log。
- 監控前置：先實作 logger/schema，再接流程事件，避免後補。

## 4. 驗證步驟（每 Phase 固定）
1. `dotnet build`
2. `dotnet test`
3. 手動 Smoke（新增站點、切換、四態轉移、Unplug 重建、故障恢復）
4. 檢查 `logs/*.jsonl` 與 Diagnostics 抽屜
5. 寫入 `docs/PROGRESS.md` 一筆完整 Entry（命令、手動驗證、監控摘要、限制、回滾）

## 5. 不確定性與追蹤
- WebView2 `TrySuspendAsync` 與 `IsSuspended` 可能受頁面活動喚醒影響。
- SharedProfile 模式下 process 計量無法精準 per-site 歸因。
- 上述均需寫入 `KNOWN_LIMITATIONS` 並在相關程式碼註解標示限制 ID。
