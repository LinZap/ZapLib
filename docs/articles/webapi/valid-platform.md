# ASP.NET Core - ValidPlatform

`[ValidPlatform]`（套件：`ZapLib.AspNetCore`）是專為 ASP.NET Core 設計的 S2S 平台驗證過濾器，支援 **MVC Controller (`IAsyncAuthorizationFilter`)**、**Minimal API (`IEndpointFilter`)** 與 **Middleware** 三種掛載方式。

> [!WARNING]
> v3 已移除 `Const.Key` 與 `Const.GodKey` 的預設硬編碼金鑰，使用前請務必透過 `appsettings.json`、`ValidPlatformOptions` 或 `Const.Key` 設定強金鑰。

## Install

```bash
dotnet add package ZapLib.AspNetCore
```

## Setup (`Program.cs`)

```csharp
// 方式 1：從 appsettings.json 讀取 ZapLib:PlatformKey（並同步綁定 Config）
builder.Services.AddZapLib(builder.Configuration);

// 方式 2：透過 DI Options 明確設定
builder.Services.AddZapLibPlatformAuth(options =>
{
    options.Key = builder.Configuration["Security:S2SKey"];
    // options.GodKey = ...; // 選填，預設 null 表示停用
});
```

## How It Works

驗證機制基於三個 HTTP Header（由核心的 `PlatformValidator` 實作）：

| Header | 內容 |
|---|---|
| `Channel-Signature` | `MD5(request.Body)` |
| `Channel-Iv` | AES 初始化向量（Base64 16-byte IV） |
| `Channel-Authorization` | `AES-CBC + HMAC-SHA256(Signature, IV, Key)` |

過濾器在讀取 Request Body 前會自動執行 `Request.EnableBuffering()`，讀完後將 `Request.Body.Position` 重置為 `0`，完全不影響後續 Controller `[FromBody]` Model Binding。

## Usage

### 1. MVC Controller

```csharp
using Microsoft.AspNetCore.Mvc;
using ZapLib.Security;

[ApiController]
[Route("api/internal")]
public class InternalController : ControllerBase
{
    [HttpPost("purge")]
    [ValidPlatform]
    public IActionResult PurgeCache([FromBody] PurgeRequest req)
    {
        return Ok(new { ok = true, target = req.Target });
    }
}
```

### 2. Minimal API

```csharp
app.MapPost("/api/internal/purge", (PurgeRequest req) => Results.Ok(new { ok = true }))
   .RequireValidPlatform();
```

### 3. Middleware

```csharp
app.MapWhen(ctx => ctx.Request.Path.StartsWithSegments("/internal"), branch =>
{
    branch.UseValidPlatform();
    branch.UseRouting();
    branch.UseEndpoints(endpoints => endpoints.MapControllers());
});
```

驗證失敗時皆回傳 `401 Unauthorized`：

```json
{ "error": "Request is not valid, please check [ValidPlatform]" }
```

## Client (`Fetch`)

呼叫端只需設定 `ValidPlatform = true`（並確保已配置相同金鑰）：

```csharp
using ZapLib;

using Fetch f = new Fetch("https://internal-api.company.com/api/internal/purge");
f.ValidPlatform = true;

dynamic result = await f.PostAsync<dynamic>(new { target = "catalog" });
```
