# Fetch - Basic Usage

> **v3 套件**：`ZapLib`（核心套件）

`Fetch` 是 ZapLib 的 HTTP 客戶端封裝，將 .NET 原生的 `HttpClient` + `HttpRequestMessage` + `HttpResponseMessage` 封裝為簡潔易用的單一物件。v3 預設**共享具備連線池生命週期控管的 `SocketsHttpHandler`**（避免 Socket Exhaustion），同時提供完整的同步與原生 `async/await` 方法。

## Namespace

```csharp
using ZapLib;
```

## HTTP GET（Async 與 Sync）

從一個 URL 抓回字串內容（推薦使用 `async/await` 搭配 `using`）：

```csharp
using Fetch f = new Fetch("https://httpbin.org/get");

// Query String
var qs = new
{
    search_query = "柴犬",
    page = 1
};

// 非同步發出請求（亦提供同步 f.Get(qs)）
string result = await f.GetAsync(qs);
Console.WriteLine(result);
```

> 所有 HTTP 動詞皆同時提供同步與非同步版本（支援 `CancellationToken`）：
> `Get` / `GetAsync`、`Post` / `PostAsync`、`Put` / `PutAsync`、`Patch` / `PatchAsync`、`Delete` / `DeleteAsync`、`GetBinary` / `GetBinaryAsync`、`Send` / `SendAsync`。

## HTTPS / TLS

在 `.NET 8.0` 中，TLS 1.2 / 1.3 已由作業系統與 runtime 自動協商，**不再需要** v2 時期的 `ServicePointManager.SecurityProtocol` 或 `TLS12` 設定。

## Download Resource

下載二進位資源（圖片、PDF、壓縮檔…）：

```csharp
using Fetch f = new Fetch("https://example.com/sample.png");

// 取得二進位資料（亦提供同步 f.GetBinary()）
byte[] img = await f.GetBinaryAsync();

if (img != null)
{
    await File.WriteAllBytesAsync("sample.png", img);
}
```

> `f.MaxDownloadSize` 控制串流複製緩衝區大小（單位：byte，預設 `81920`）。

## Fallback — 失敗處理

所有非 `2xx` 或網路異常的回應，`Fetch` 一律記 log 並回傳 `null`（或 `default(T)`）。**這是刻意的設計**，讓你可以用最少的判斷處理錯誤：

```csharp
using Fetch f = new Fetch("https://httpbin.org/patch");
string result = await f.GetAsync();

if (result == null)
{
    Console.WriteLine($"失敗: {f.StatusCode} 原因: {await f.GetResponseAsync()}");
}
else
{
    Console.WriteLine(result);
}
```

可用屬性與方法：

| 成員 | 說明 |
|---|---|
| `StatusCode` | HTTP 狀態碼（送出請求前為 `0`） |
| `GetResponse()` / `GetResponseAsync()` | 取得回應純文字內容（未送出前安全回傳 `null`） |
| `GetBinaryResponse()` / `GetBinaryResponseAsync()` | 取得回應位元組陣列（未送出前安全回傳 `null`） |
| `GetResponseHeaders()` | 取得所有回應 Header |
| `GetResponseHeader(key)` / `GetResponseHeader<T>(key, defaultVal)` | 取得指定名稱的 Header（自動檢查一般與 Content Header） |

## One Instance, One Request & Connection Pooling

⚠️ **每個 `Fetch` 物件只能發送一次請求**（重複呼叫會拋出 `InvalidOperationException`）：

```csharp
// ❌ 不行
using Fetch f = new Fetch("https://api.example.com/users");
await f.GetAsync();
await f.GetAsync();   // 拋出 InvalidOperationException

// ✅ 對（底層自動共用 SocketsHttpHandler 連線池，不會耗盡 Socket）
using (Fetch f1 = new Fetch("https://api.example.com/users"))
    await f1.GetAsync();

using (Fetch f2 = new Fetch("https://api.example.com/users"))
    await f2.GetAsync();
```

在 ASP.NET Core / Worker 服務中，更可直接注入 `IHttpClientFactory` 產生的 `HttpClient`（`Fetch.Dispose()` 不會誤釋放外部 `HttpClient`，也不會汙染其 `BaseAddress` 或 `DefaultRequestHeaders`）：

```csharp
HttpClient client = httpClientFactory.CreateClient("ExternalApi");
using Fetch f = new Fetch(client, "v1/users");
string json = await f.GetAsync(new { active = true });
```

## Dispose

`Fetch` 實作 `IDisposable`，建議一律搭配 `using` 釋放 `Request`、`Response` 與自有資源：

```csharp
using Fetch f = new Fetch("https://api.example.com/data");
string result = await f.GetAsync();
```

## What's Next

* [Call API (JSON)](call-api.md) — 直接反序列化為強型別 Model 或 `dynamic`
* [Advanced](advanced.md) — Header、Cookie、Proxy、檔案上傳、`IHttpClientFactory` 與平台驗證
