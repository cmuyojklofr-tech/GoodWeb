# KNOWN_LIMITATIONS

## LIM-001 TrySuspendAsync 不是硬保證
- 說明：`TrySuspendAsync` 受 WebView2/網站內部活動影響，可能被隱式喚醒。
- 影響：Suspended 站點可能出現非預期背景活動。
- 緩解：持續觀測 `IsSuspended`，事件記錄喚醒與恢復行為。

## LIM-002 SharedProfile 模式資源歸因不精準
- 說明：多站共享同一瀏覽器進程時，OS 指標無法嚴格按站點切分。
- 影響：per-site 記憶體/CPU 僅可標示 approximate 或 not-attributable。
- 緩解：UI 顯示歸因等級，不做虛假精準數值。

## LIM-003 Unplugged 會遺失暫態
- 說明：銷毀 WebView 實例會丟失 JS heap、未提交表單、即時連線。
- 影響：重新啟用後僅能保留 profile 持久資料（cookie/storage 視模式而定）。
- 緩解：操作前在 UI 提示，並提供快速恢復重導覽。

## LIM-004 WebView2 套件在目前 SDK 組合有 `WindowsBase` 衝突警告
- 說明：`Microsoft.Web.WebView2` 在此環境（.NET SDK 9 + net8 target）build 會出現 `MSB3277` 警告。
- 影響：目前不阻擋編譯與執行，但造成 build 輸出噪音，需在 CI 做警告基準管理。
- 緩解：後續評估升版 WebView2、調整 target 或分離 WPF 依賴以消除警告。
- 已嘗試但不可行：以 `ExcludeAssets=buildTransitive` 消除警告會造成 `CoreWebView2*` 型別解析失敗（無法編譯）。
- 目前採用：`Directory.Build.props` 將 `MSB3277` 轉為 message（`MSBuildWarningsAsMessages`），避免干擾日常建置輸出。

## LIM-005 `dotnet add package` 在此專案圖有間歇性 dependency graph 失敗
- 說明：此環境下 `dotnet add package` 對 App 專案可能回報「無法建立相依性關係圖檔案」。
- 影響：新增套件時需手動編輯 `.csproj`，並以 `dotnet restore` 驗證。
- 緩解：目前已採 manual `PackageReference` + restore；後續可在乾淨 SDK 環境再驗證工具鏈行為。

## LIM-006 中鍵自動捲動為最小注入模式
- 說明：為實現 WebView2 類 Chrome 中鍵自動捲動，採用使用者明確觸發後才注入 `window.scrollBy(...)` 的最小腳本；且僅允許 `http/https`。
- 影響：少數網站若攔截或覆寫滾動邏輯，體感可能與原生瀏覽器略有差異。
- 緩解：僅在網頁區中鍵啟用，並可用中鍵再次點擊或 `Esc` 立即退出；凍結切換與網頁中鍵捲動區域分離避免衝突。

## LIM-007 專案參考框架探測在平行模式會間歇性失敗
- 說明：在目前 SDK/套件組合下，`_GetProjectReferenceTargetFrameworkProperties` 於平行探測時可能出現「建置失敗但 0 錯誤」的非決定性失敗。
- 影響：`dotnet build` 在預設平行探測路徑偶發失敗，影響自動審核穩定性。
- 緩解：在 `src/App/GoodWeb.App.csproj` 設定 `<BuildInParallel>false</BuildInParallel>`，以序列化專案參考探測換取穩定建置。

## LIM-008 SharedProfile 模式預設不支援多進程共用同一 UDF
- 說明：目前 SharedProfile 以命名 mutex 鎖定 shared UDF；若另一個 GoodWeb 進程已占用，新的 Shared 環境建立會被拒絕。
- 影響：同時開多個 GoodWeb 並都使用 SharedProfile 時，後啟動進程的站點初始化可能失敗。
- 緩解：關閉另一個進程或切換至 `IsolatedPerSite`；系統會回報明確錯誤，不做隱式搶占。

## LIM-009 舊版 events.jsonl 可能缺少 operationId/phase，導致 MTTR 無法計算
- 說明：`analyze-recovery-kpi.ps1` 的 MTTR 依賴 operationId 串接 `intent -> committed`；若歷史日誌缺少這些欄位，MTTR 會回報 0。
- 影響：成功率/MTTR 指標在舊日誌樣本上可能低估或無法代表實際恢復耗時。
- 緩解：使用 schema v2 之後產生的日誌執行 KPI 分析，或先做欄位完整性過濾再比較趨勢。

## LIM-010 Linux 版目前為系統瀏覽器外掛式工作流
- 說明：Linux 版不內嵌網頁引擎；目前用來管理站點清單、生命週期狀態與工作區，實際開站透過 `xdg-open` 交給系統預設瀏覽器。
- 影響：Linux 版沒有 Windows WPF/WebView2 版的內嵌分頁、Suspend/Resume 真實程序控制、Process/Resource 診斷。
- 緩解：先共享 Core 狀態機與設定格式，後續若導入 Linux 可用的內嵌 webview shell，再把 UI 與診斷能力補齊。
