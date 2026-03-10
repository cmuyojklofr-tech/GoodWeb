# DEV_MONITORING_SPEC

## 1. Log 格式
- 本地 JSONL（每行一個 JSON 事件）。
- 預設位置：`%LOCALAPPDATA%/GoodWeb/logs/`。

## 2. Event Types
- `Navigation`
- `StateTransition`
- `ProcessEvent`
- `ResourceSample`
- `Error`
- `Recovery`

## 3. 公共欄位
- `schemaVersion`（目前固定 `2.0`）
- `eventId`（每事件唯一 ID）
- `sequence`（本機寫入單調遞增序列）
- `timestamp` (ISO8601 UTC)
- `eventType`
- `siteId`
- `workspaceId`
- `correlationId`
- `urlSanitized`
- `stateFrom`
- `stateTo`
- `pid`
- `suspendFlag`
- `memoryTarget`
- `errorKind`
- `actionTaken`
- `attribution` (`per-site` / `shared` / `not-attributable` / `approximate`)

## 3.1 演進規範（Schema Evolution）
- 新欄位只能向後相容新增，不可刪除既有欄位語義。
- `schemaVersion` 提升時：
  - 必須更新本文件
  - 必須保留至少一個版本週期的兼容讀取策略
  - 變更需在 `docs/PROGRESS.md` 記錄驗收與回滾方式
- 事件寫入器（logger）是最終格式守門：
  - 若上層未填 `schemaVersion/eventId/sequence`，由 logger 自動補值。

## 4. URL Sanitization
- 預設：只記 `scheme://host/path`。
- `query`、`fragment` 預設剔除。
- 若使用者設定允許，才可改記完整 URL。

## 5. Process/Resource Sampling
- 每 `N` 秒（預設 5s）採樣。
- 指標：`WorkingSet`、`PrivateMemorySize64`、`CPU%`（best-effort）。
- SharedProfile 下若多站共享進程，標記 `shared/not-attributable`。

## 6. Diagnostics Panel 最低顯示
- state
- sanitized URL
- lastActive
- IsSuspended
- MemoryUsageTargetLevel
- pid
- lastError
- lastEventTime

## 7. Failure/Recovery 規範
- 監聽 `ProcessFailed`。
- 記錄 failure kind 與 context。
- 提供 `Reload` 或 `Recreate`。
- 每次恢復必須產生 `Recovery` 事件。

## 8. JSONL 一致化規範
- 輸出格式一律採單行 JSON（JSONL）。
- 欄位命名一律 camelCase（由 logger 序列化器統一）。
- 每行事件必須帶 `schemaVersion/eventId/sequence`，禁止混合舊格式。
- 事件順序以 `sequence` 為準（非 wall-clock）。

## 9. OTel 對接預留（不阻塞主線）
- 目前主路徑仍為本地 JSONL，OTel 為可選非阻塞擴充。
- logger 內部預留 `IOtelBridge` 契約：
  - 預設 `NoopOtelBridge`（關閉）
  - OTel 匯出失敗不得影響 JSONL 寫入成功
- 對接正式 OTel 時，需保證欄位語義與本規範一致（不得另起一套事件語義）。
