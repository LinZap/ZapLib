# Fetch - Advanced

> **v3 套件**：`ZapLib`（核心套件）

進階用法 — Header、Cookie、Proxy、平台驗證、`IHttpClientFactory` 整合與底層 `HttpClient` 控制。

## Namespace

```csharp
using ZapLib;
```

## Custom Headers

用匿名物件或 `Dictionary<string, string>` 批次設定請求 Header（v3 改為套用在 `Request.Headers`，不會汙染共用或外部注入的 `HttpClient`）：

```csharp
using Fetch f = new Fetch("https://api.example.com/data");

// 含連字號的 Header 推薦使用 Dictionary<string, string>
f.Header = new Dictionary<string, string>
{
    ["Authorization"]   = "Bearer <token>",
    ["Accept-Language"] = "zh-TW",
    ["X-Custom-Token"]  = "abc123"
};

string result = await f.GetAsync();
```

快捷屬性：

```csharp
f.ContentType = "application/xml";
f.Accept = "application/json";
```

## Cookies

`Fetch` 內部使用 `CookieContainer` 管理 Cookie，並自動附加到本次請求 Header（無需建立獨立 handler）：

```csharp
using Fetch f = new Fetch("https://example.com/profile");
f.Cookie = new
{
    sessionid = "abc123",
    csrftoken = "xyz789"
};

string result = await f.GetAsync();
```

## Proxy

```csharp
using Fetch f = new Fetch("https://api.example.com/data");
f.Proxy = "http://proxy.company.com:8080";

string result = await f.GetAsync();
```

> 設定 `Proxy` 或存取 `ClientHandler` 時，`Fetch` 會自動為本次請求切換至獨立的 `HttpClientHandler`，並於 `Dispose()` 時釋放。

## Request Encoding

預設使用 UTF-8 編碼請求 Body；若目標系統需要其他編碼可透過 `RequestEncoding` 指定：

```csharp
using Fetch f = new Fetch("https://api.example.com/data");
f.RequestEncoding = Encoding.UTF8;
```

## Platform Validation (`ValidPlatform`)

呼叫受 `[ValidPlatform]` 保護的內部服務 API 時，將 `ValidPlatform` 設為 `true`，`Fetch` 會透過 `PlatformValidator` 自動加上 `Channel-Signature`、`Channel-Authorization`、`Channel-Iv` 三個 Header：

```csharp
using Fetch f = new Fetch("https://internal-api.company.com/api/internal/purge");
f.ValidPlatform = true;

dynamic result = await f.PostAsync<dynamic>(new { command = "purge-cache" });
```

> ⚠️ v3 已移除 `Const.Key` 的預設硬編碼金鑰；使用 `ValidPlatform = true` 前請先透過 `appsettings.json`（`ZapLib:PlatformKey`）或 `Const.Key` 設定與伺服器端一致的強金鑰。詳見 [ASP.NET Core / ValidPlatform](../webapi/valid-platform.md)。

## Read Response Headers & Binary

```csharp
using Fetch f = new Fetch("https://api.example.com/export");
await f.PostAsync(new { format = "pdf" });

string contentType = f.GetResponseHeader("Content-Type");
int contentLength = f.GetResponseHeader<int>("Content-Length", defaultVal: 0);

byte[] pdf = await f.GetBinaryResponseAsync();
if (pdf != null) await File.WriteAllBytesAsync("report.pdf", pdf);
```

## Integrate with `IHttpClientFactory`

在 ASP.NET Core / Worker Service 中，直接注入受控管的 `HttpClient`：

```csharp
public class CatalogClient(IHttpClientFactory httpClientFactory)
{
    public async Task<dynamic> GetCatalogAsync(CancellationToken ct)
    {
        HttpClient client = httpClientFactory.CreateClient("Catalog");
        using Fetch f = new Fetch(client, "api/catalog");
        return await f.GetAsync<dynamic>(new { page = 1 }, ct);
    }
}
```

> 傳入外部 `HttpClient` 時，`Fetch.Dispose()` 只釋放本次 `Request` / `Response`，絕不關閉外部 `HttpClient`。

## Direct `HttpClient` / `ClientHandler` Access

```csharp
using Fetch f = new Fetch("https://api.example.com/data");

// 設 timeout
f.Client.Timeout = TimeSpan.FromSeconds(60);

// 僅於本機測試環境自訂憑證驗證（生產環境切勿停用憑證檢查！）
f.ClientHandler.ServerCertificateCustomValidationCallback =
    HttpClientHandler.DangerousAcceptAnyServerCertificateValidator;

string result = await f.GetAsync();
```

| 屬性 | 型別 | 說明 |
|---|---|---|
| `Client` | `HttpClient` | 主要客戶端物件 |
| `ClientHandler` | `HttpClientHandler` | 連線層設定（僅在存取時建立獨立 handler） |
| `Request` | `HttpRequestMessage` | 即將送出的請求 |
| `Response` | `HttpResponseMessage` | 回應物件（送出後才有值） |

## Manual Send

```csharp
using Fetch f = new Fetch("https://api.example.com/data");
f.Request.Method = HttpMethod.Get;
f.Request.Headers.Add("X-Custom", "value");

if (await f.SendAsync())
{
    string body = await f.GetResponseAsync();
    Console.WriteLine(body);
}
```

## What's Next

* [Basic Usage](basic-usage.md)
* [Call API (JSON)](call-api.md)
* [ASP.NET Core / ValidPlatform](../webapi/valid-platform.md)
