# Utility - QueryString

`QueryString` 是兩個方向的 URL query string 工具：**物件序列化成字串**、**字串反序列化回物件**。

## Namespace

```csharp
using ZapLib.Utility;
```

## Parse — Object → Query String

把任意物件變成 URL query string：

```csharp
var data = new
{
    keyword = "ZapLib",
    page = 2,
    sort = "since desc"
};

string qs = QueryString.Parse(data);
Console.WriteLine(qs);
```

**輸出：**

```
keyword=ZapLib&page=2&sort=since%20desc
```

### URL Encoding 行為

v3 統一採用標準 `Uri.EscapeDataString` 進行鍵值百分號編碼，不再依賴舊版 .NET Framework 的 `Uri.EscapeUriString` 或 `aspnet:DontUsePercentUUrlEncoding` 設定。

### Null / Empty 自動忽略

```csharp
var data = new
{
    a = "yes",
    b = (string)null,
    c = "",
    d = "  "
};

string qs = QueryString.Parse(data);
// → "a=yes"
// b, c, d 都被忽略
```

## Objectify<T> — Query String → Object

```csharp
public class SearchParam
{
    public string keyword { get; set; }
    public int page { get; set; }
    public string sort { get; set; }
}

string qs = "keyword=ZapLib&page=2&sort=since%20desc";
SearchParam p = QueryString.Objectify<SearchParam>(qs);

Console.WriteLine(p.keyword);  // ZapLib
Console.WriteLine(p.page);     // 2
Console.WriteLine(p.sort);     // since desc
```

> **欄位名稱比對不分大小寫**（透過 `Mirror.AssignValue`）。
>
> **型別自動轉換**：query 中的 `"2"` 會自動轉成 `int 2`，轉不過則保留屬性原值。

### 處理 URL Encoding

`Objectify<T>` 內部會先 `WebUtility.UrlDecode`，所以你**不需要**先手動解碼：

```csharp
string qs = "name=%E6%9F%B4%E7%8A%AC";   // "柴犬"
var p = QueryString.Objectify<MyModel>(qs);
// p.name = "柴犬"
```

## Real-World Patterns

### Fetch with Query String

`Fetch.Get()` 的 `qs` 參數內部就是用 `QueryString.Parse`：

```csharp
Fetch f = new Fetch("https://api.example.com/search");
string result = f.Get(new
{
    keyword = "ZapLib",
    page = 1,
    limit = 20
});
// 實際請求：GET https://api.example.com/search?keyword=ZapLib&page=1&limit=20
```

詳見 [Fetch / Basic Usage](../fetch/basic-usage.md)。

### 手動解析 Query String → 強型別物件

```csharp
[HttpGet("search")]
public IActionResult Search()
{
    string qs = Request.QueryString.Value?.TrimStart('?') ?? string.Empty;
    SearchParam param = QueryString.Objectify<SearchParam>(qs);
    return Ok(param);
}
```

> ASP.NET Core 已內建 `[FromQuery]` Model Binding，這個寫法適合需要手動解析外部傳入查詢字串的情境。

### Object Round-Trip

```csharp
var original = new { id = 1, name = "ZapLib", active = "true" };

string qs = QueryString.Parse(original);
// "id=1&name=ZapLib&active=true"

dynamic restored = QueryString.Objectify<dynamic>(qs);
// 注意：dynamic 用 Objectify 會回 ExpandoObject 嗎？
// 答：不會。請定義具體 class 才能成功 Objectify
```

⚠️ **限制**：`Objectify<T>` 只支援**有公開無參建構子**的 class。`dynamic` / `ExpandoObject` 不支援。

## See Also

* [Fetch / Basic Usage](../fetch/basic-usage.md)
* [Cast](cast.md) — 內部的型別轉換引擎
* [Mirror](mirror.md) — 內部的反射引擎
