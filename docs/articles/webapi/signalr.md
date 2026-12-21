# ApiControllerSignalR (Removed in v3)

> [!WARNING]
> **`ApiControllerSignalR<T>`（綁定 .NET Framework SignalR 2 `GlobalHost` 與 OWIN）已於 ZapLib `v3.0.0` 移除。**

在 ASP.NET Core SignalR 中，請直接使用內建相依注入取得 `IHubContext<THub>`，且 v3 不再引入任何 OWIN / SignalR 2 相依（也不再需要 `owin:AutomaticAppStartup=false`）。

完整升級說明請見 [Migration Guide (v2 → v3)](../migration-v3.md)。
