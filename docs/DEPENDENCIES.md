# DEPENDENCIES

## 目前依賴
1. `Microsoft.Web.WebView2`
- 必要性：WPF 內載入真實網站 URL 的官方引擎。
- 替代方案：無（硬性需求指定 WebView2）。
- 風險：Runtime 版本與機器環境相依；需處理初始化/失敗恢復。
- 目前觀察：在此 SDK 組合會出現 `MSB3277` (`WindowsBase`) 警告，詳見 `LIM-004`。

2. 測試依賴（`tests/Core.Tests`）
- `xunit` / `xunit.runner.visualstudio` / `Microsoft.NET.Test.Sdk` / `coverlet.collector`
- 必要性：狀態機、設定序列化、URL 去敏策略單元測試與回歸。
- 替代方案：NUnit / MSTest（未採用，無額外必要）。
- 風險：僅測 Core；UI/實機 WebView2 行為需手動 smoke 驗證。

3. `Avalonia` / `Avalonia.Desktop` / `Avalonia.Themes.Fluent`（`src/LinuxApp`）
- 必要性：提供 Linux 版桌面殼，重用現有 Core 設定與狀態機。
- 替代方案：GTK / Qt / Electron；目前未採用以避免拉高原生整合成本與前置建置依賴。
- 風險：Linux 版目前不內嵌 webview，只能開系統瀏覽器；後續若要補內嵌渲染仍需額外選型。

## 原則
- 優先使用 .NET 內建功能。
- 新增任何第三方套件前，需補充：必要性、替代、維護風險。
