# ExtApiHelper (Removed in v3)

> [!WARNING]
> **`ExtApiHelper`（綁定 .NET Framework ASP.NET Web API 2 `ApiController`）已於 ZapLib `v3.0.0` 移除。**

在 ASP.NET Core（.NET 8+）中，原 `ExtApiHelper` 的常用功能皆已由框架原生提供：
- 回應格式：`ControllerBase.Ok(...)`、`BadRequest(...)`、`NotFound()`、`File(...)`、`Results.Json(...)`
- Header / Query / Cookie：`Request.Headers`、`Request.Query`、`Request.Cookies`、`Response.Cookies.Append(...)`
- 用戶端 IP：`HttpContext.Connection.RemoteIpAddress`

完整升級對照請見 [Migration Guide (v2 → v3)](../migration-v3.md)。
