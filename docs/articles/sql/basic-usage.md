# SQL - Basic Usage

> **v3 套件**：`dotnet add package ZapLib.SqlServer`（命名空間維持 `ZapLib`）

`SQL` 類別封裝了 SQL Server 的常見操作（底層採用 **`Microsoft.Data.SqlClient`**）— 查詢、寫入、預存程序、Bulk Copy、Transaction、NoWait 背景執行 — 並提供 `QuickXxx` 同步與原生 `async/await` 方法，同時實作 `IDisposable` 與 `IAsyncDisposable`。

## Namespace

```csharp
using ZapLib;
```

## Initialize

`SQL` 提供三種建構子，均支援選填 `transaction: true`：

### 1. 從 `appsettings.json` 的 `ConnectionStrings` 或完整連線字串（推薦）

```json
{
  "ConnectionStrings": {
    "DefaultConn": "Server=localhost;Database=MyDatabase;User ID=sa;Password=<password>;Encrypt=True;TrustServerCertificate=True;"
  }
}
```

```csharp
// 以名稱（推薦搭配 await using / using）
await using SQL db = new SQL("DefaultConn");

// 或直接傳入完整連線字串
await using SQL db2 = new SQL("Server=localhost;Database=MyDatabase;User ID=sa;Password=<password>;");
```

### 2. 直接傳入連線資訊（安全防連線字串注入）

v3 內部改用 `SqlConnectionStringBuilder` 組合參數，即使密碼含分號 `;` 或引號也能安全跳脫：

```csharp
await using SQL db = new SQL(
    dbHost: "localhost",
    dbName: "MyDatabase",
    dbAct:  "sa",
    dbPwd:  "P@ss;word!"
);
```

### 3. 從設定檔自動讀取 `DBHost` / `DBName` / `DBAct` / `DBPwd`

```json
{
  "ZapLib": {
    "DBHost": "localhost",
    "DBName": "MyDatabase",
    "DBAct":  "sa",
    "DBPwd":  "<password>"
  }
}
```

```csharp
await using SQL db = new SQL();
```

## Sample Schema

以下章節的範例都以 `Book` 表為例：

| id | name | since |
| -- | ----------- | ------------------- |
| 1 | 程式設計寶典 | 1999-01-01 00:00:00 |
| 2 | 大家都來寫程式 | 1999-01-01 00:00:00 |

### Declare Data Model

屬性名稱與欄位不分大小寫對應（v3 內部快取屬性反射並自動安全轉型）：

```csharp
public class ModelBook
{
    public int id { get; set; }
    public string name { get; set; }
    public DateTime since { get; set; }
}
```

## Get All Data（Async & Sync）

`QuickQueryAsync<T>` / `QuickQuery<T>` 會自動開連線、執行、綁定成 `T[]`、最後於 `finally` 釋放連線：

```csharp
await using SQL db = new SQL("DefaultConn");

ModelBook[] books = await db.QuickQueryAsync<ModelBook>("SELECT * FROM Book");
// 同步版本：ModelBook[] books = db.QuickQuery<ModelBook>("SELECT * FROM Book");

foreach (var book in books)
{
    Console.WriteLine($"{book.id} {book.name} {book.since:yyyy-MM-dd}");
}
```

## Get One Row

只想取第一筆？將 `isfetchall` 設為 `false`：

```csharp
ModelBook[] result = await db.QuickQueryAsync<ModelBook>("SELECT * FROM Book", isfetchall: false);
ModelBook book = result?.FirstOrDefault();
```

## Parameterized Query（支援匿名物件、POCO 與 Dictionary）

**絕對不要用字串拼接 SQL**。`param` 支援匿名物件、POCO，以及 v3 新增的 `Dictionary<string, object>`：

```csharp
ModelBook[] books = await db.QuickQueryAsync<ModelBook>(
    "SELECT * FROM Book WHERE id = @id AND since >= @from",
    new
    {
        id   = 1,
        from = new DateTime(1999, 1, 1)
    }
);

// 動態條件也支援 Dictionary<string, object>
var dictParams = new Dictionary<string, object>
{
    ["id"] = 1,
    ["from"] = new DateTime(1999, 1, 1)
};
ModelBook[] books2 = await db.QuickQueryAsync<ModelBook>(
    "SELECT * FROM Book WHERE id = @id AND since >= @from",
    dictParams
);
```

> **資安防護**：v3 在日誌記錄 SQL 參數時會透過 `LogSanitizer` 自動遮罩 `password` / `pwd` / `secret` / `token` / `apiKey` 等敏感欄位為 `***`。

## IN Clause with Arrays

使用 `ExpParam` 安全展開 `IN (@ids)` 陣列參數，詳見 [SQL / ExpParam](exp-param.md)：

```csharp
int[] ids = new[] { 1, 5, 10 };

ModelBook[] books = await db.QuickQueryAsync<ModelBook>(
    "SELECT * FROM Book WHERE id IN (@ids)",
    new { ids = new ExpParam(ids) }
);
```

## Get Without Model — Dynamic

```csharp
dynamic[] rows = await db.QuickDynamicQueryAsync("SELECT id, name FROM Book");

foreach (var row in rows)
{
    Console.WriteLine($"{row.id} {row.name}");
}
```

## Error Handling

`QuickQuery*` 失敗時不會拋出例外，而是記錄日誌並回傳 `null`（`QuickExecute*` 回傳 `-1`）；可從 `GetErrorMessage()` 取得完整錯誤：

```csharp
ModelBook[] books = await db.QuickQueryAsync<ModelBook>("SELECT * FROM NotExistTable");

if (books == null)
{
    Console.WriteLine("查詢失敗：" + db.GetErrorMessage());
}
```

## Connection Options

`SQL` 建構時會自動讀取連線字串中既有的選項作為初始值，並可在連線前以屬性覆蓋：

| 屬性 | 預設 | 說明 |
|---|---|---|
| `Timeout` | `30` | 連線與命令逾時秒數 |
| `Encrypt` | `false` | 是否加密傳輸（若連線字串已有指定則沿用該值） |
| `TrustServerCertificate` | `false` | 是否信任伺服器憑證 |
| `MultiSubnetFailover` | `false` | 跨子網路可用性群組 |
| `ApplicationIntent` | `"ReadWrite"` | 工作負載類型 |
| `EnableDBAlwaysOn` | `false` | 啟用 AlwaysOn 唯讀路由總開關 |
| `EnableReadOnlyFallback` | `true` | AlwaysOn 唯讀查無資料時是否自動切主庫重查 |

## What's Next

* [Query](query.md) — 手動 `SqlDataReader`、AlwaysOn 唯讀路由與 `TraceCode`
* [Modify](modify.md) — `QuickExecute` / `QuickExecuteAsync` 與 Insert / Update / Delete
* [Transaction](transaction.md) — 交易控制
* [Bulk Copy](bulk-copy.md) — 大量資料寫入
* [Stored Procedure](stored-procedure.md) — 呼叫預存程序
* [ExpParam](exp-param.md) — `IN (...)` 陣列展開
* [OrderBy](order-by.md) — 排序欄位白名單防注入
* [Oracle](oracle.md) — 連線 Oracle 資料庫
