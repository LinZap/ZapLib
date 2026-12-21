# Fetch - Call API (JSON)

> **v3 套件**：`ZapLib`（核心套件）

呼叫 RESTful API 時，90% 的情境是「送 JSON、收 JSON」。`Fetch` 對這個情境提供同步與非同步泛型多載 — `Get<T>` / `GetAsync<T>`、`Post<T>` / `PostAsync<T>`、`Put<T>` / `PutAsync<T>`、`Delete<T>` / `DeleteAsync<T>`、`Patch<T>` / `PatchAsync<T>` — 自動處理 JSON 序列化、`Accept` Header 與反序列化到你的 Model。

## Namespace

```csharp
using ZapLib;
```

## GET → Strongly-Typed Model

定義 Model：

```csharp
public class HttpBinResponse
{
    public Dictionary<string, string> args { get; set; }
    public Dictionary<string, string> headers { get; set; }
    public string url { get; set; }
}
```

呼叫並直接拿到綁定好的物件：

```csharp
using Fetch f = new Fetch("https://httpbin.org/get");

HttpBinResponse data = await f.GetAsync<HttpBinResponse>(new { keyword = "ZapLib", lang = "zh-tw" });

Console.WriteLine(data.url);
Console.WriteLine(data.args["keyword"]);
```

> `Accept` Header 會自動設為 `application/json`，回傳會用 [Newtonsoft.Json](https://www.newtonsoft.com/json) 反序列化。

## GET → Dynamic

不想宣告 Model？直接拿 `dynamic`：

```csharp
using Fetch f = new Fetch("https://httpbin.org/get");

dynamic data = await f.GetAsync<dynamic>(new { name = "ZapLib" });

Console.WriteLine(data.args.name);    // ZapLib
Console.WriteLine(data.url);          // https://httpbin.org/get?name=ZapLib
```

## POST JSON

POST 一個物件，body 會自動序列化成 JSON 並設定 `Content-Type: application/json`：

```csharp
using Fetch f = new Fetch("https://httpbin.org/post");

var payload = new
{
    title  = "新文章",
    author = "ZapLin",
    tags   = new[] { "csharp", "zaplib" }
};

dynamic result = await f.PostAsync<dynamic>(payload);
Console.WriteLine(result.json.title);   // 新文章
```

## POST Form (`x-www-form-urlencoded`)

要送傳統表單而不是 JSON？把 `ContentType` 設成 `application/x-www-form-urlencoded`：

```csharp
using Fetch f = new Fetch("https://httpbin.org/post");
f.ContentType = "application/x-www-form-urlencoded";

dynamic result = await f.PostAsync<dynamic>(new
{
    username = "linzap",
    mode = "standard"
});

Console.WriteLine(result.form.username);
```

## PUT / DELETE / PATCH

所有 HTTP 動詞皆同時支援同步與非同步、回字串或回 `T`（支援 `CancellationToken`）：

```csharp
using (Fetch f1 = new Fetch("https://api.example.com/users/1"))
{
    dynamic updated = await f1.PutAsync<dynamic>(new { name = "ZapLin" }, cancellationToken: ct);
}

using (Fetch f2 = new Fetch("https://api.example.com/users/1"))
{
    string text = await f2.DeleteAsync(cancellationToken: ct);
}

using (Fetch f3 = new Fetch("https://api.example.com/users/1"))
{
    dynamic patched = await f3.PatchAsync<dynamic>(new { email = "new@example.com" }, cancellationToken: ct);
}
```

## Upload File (`multipart/form-data`)

第三個參數 `files` 接受匿名物件或字典，**屬性值是本機檔案路徑**。`Fetch` 會自動把 `ContentType` 切到 `multipart/form-data`，並於 `Dispose()` 時正確釋放檔案串流：

```csharp
using Fetch f = new Fetch("https://httpbin.org/post");

dynamic result = await f.PostAsync<dynamic>(
    data:  new { description = "我的大頭貼" },
    qs:    null,
    files: new { avatar = Path.Combine("photos", "me.jpg") }
);

Console.WriteLine(result.files.avatar);
```

> ⚠️ 本機檔案不存在時會被靜默忽略（不會 throw）。請務必先用 `File.Exists()` 驗證。

## Error Handling

JSON 系列方法在失敗時回傳 `default(T)` — 即 `null`（reference type）或 `0` / `false`（value type）：

```csharp
using Fetch f = new Fetch("https://httpbin.org/status/500");
HttpBinResponse data = await f.GetAsync<HttpBinResponse>();

if (data == null)
{
    Console.WriteLine($"Status: {f.StatusCode}");
    Console.WriteLine($"Body: {await f.GetResponseAsync()}");
}
```

> 若伺服器回 `200` 但內容不是合法 JSON，會丟出 `JsonReaderException`；這時請改用 `GetAsync()` 取得原始字串自行檢查。

## What's Next

* [Basic Usage](basic-usage.md) — 純字串、二進位下載、連線池說明
* [Advanced](advanced.md) — Header、Cookie、Proxy、`IHttpClientFactory`、平台驗證
