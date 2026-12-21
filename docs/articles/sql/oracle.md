# SQL - Oracle

> **v3 套件**：`dotnet add package ZapLib.Oracle`（命名空間維持 `ZapLib`）

`OracleSQL` 用於連線 Oracle 資料庫，底層採用純託管的 **`Oracle.ManagedDataAccess.Core`**（免安裝 Oracle Client、支援跨平台 `.NET 8`）。v3 已全面補齊 **Transaction**、**`QuickExecute` / `QuickExecuteAsync`**、完整原生 **`async/await`** 與 **`IDisposable` / `IAsyncDisposable`**，使用體驗與 `SQL` 一致。

## Highlights

* 純託管驅動 `Oracle.ManagedDataAccess.Core` — **部署機器免裝 Oracle Client**
* 沿用 `@name` 參數語法 — 自動轉為 Oracle `:name`（會安全跳過單引號字串常值如 `'user@example.com'`）並啟用 `BindByName`
* 支援匿名物件、POCO 與 `Dictionary<string, object>` 參數，並具備屬性反射快取與數值安全轉型（Oracle `NUMBER` 自動對應 `int`/`long`/`decimal`/`enum`）
* 敏感參數（如密碼、Token）於日誌紀錄時由 `LogSanitizer` 自動遮罩

## Namespace

```csharp
using Oracle.ManagedDataAccess.Client;
using ZapLib;
```

## Configure Connection

在 `appsettings.json` 的 `ConnectionStrings` 中加入 Oracle 連線字串：

```json
{
  "ConnectionStrings": {
    "OracleConn": "User Id=demo;Password=<password>;Data Source=localhost:1521/FREEPDB1"
  }
}
```

## Initialize

```csharp
// 以 ConnectionStrings 名稱建立（推薦搭配 await using）
await using OracleSQL db = new OracleSQL("OracleConn");

// 開啟交易
await using OracleSQL txDb = new OracleSQL("OracleConn", transaction: true);

// 或直接傳入完整連線字串
await using OracleSQL db2 = new OracleSQL(
    "User Id=demo;Password=<password>;Data Source=localhost:1521/FREEPDB1"
);
```

## Quick Query（Typed & Dynamic）

屬性比對不分大小寫：

```csharp
public class HrRow
{
    public string Empn { get; set; }
    public string Ename { get; set; }
    public DateTime HireDate { get; set; }
}

await using OracleSQL db = new OracleSQL("OracleConn");

// 強型別非同步查詢（亦提供同步 db.QuickQuery<HrRow>(...)）
HrRow[] users = await db.QuickQueryAsync<HrRow>(
    "SELECT * FROM HR_VIEW WHERE EMPN = @empn",
    new { empn = "625871" }
);

// 動態查詢
dynamic[] rows = await db.QuickDynamicQueryAsync("SELECT * FROM HR_VIEW");
```

## Modify (`QuickExecuteAsync` / `QuickExecute`)

```csharp
await using OracleSQL db = new OracleSQL("OracleConn", transaction: true);

int affected = await db.QuickExecuteAsync(
    "UPDATE HR_EMP SET STATUS = @status WHERE EMPN = @empn",
    new { status = "A", empn = "625871" }
);

if (affected < 0)
{
    Console.WriteLine("更新失敗：" + db.GetErrorMessage());
}
```

## Manual Connection & Transaction

```csharp
await using OracleSQL db = new OracleSQL("OracleConn", transaction: true);
await db.ConnectAsync();

if (db.IsConn)
{
    try
    {
        await using OracleDataReader reader = await db.QueryAsync(
            "SELECT * FROM HR_VIEW WHERE EMPN = @empn",
            new { empn = "625871" });

        HrRow[] data = await db.fetchAsync<HrRow>(reader);
        await db.Tran.CommitAsync();
    }
    catch
    {
        await db.Tran.RollbackAsync();
        throw;
    }
}
```

## Comparison vs `SQL`

| 項目 | `SQL` (`ZapLib.SqlServer`) | `OracleSQL` (`ZapLib.Oracle`) |
|---|---|---|
| 底層套件 | `Microsoft.Data.SqlClient` | `Oracle.ManagedDataAccess.Core` |
| 跨平台 / 免裝 Client | ✅ | ✅ |
| 參數語法 | `@name` | `@name`（自動轉 `:name`，跳過字串常值） |
| `QuickQuery` / `QuickDynamicQuery` / `QuickExecute`（Sync + Async） | ✅ | ✅ |
| `IDisposable` / `IAsyncDisposable` | ✅ | ✅ |
| Transaction | ✅ | ✅ |
| Bulk Copy / Stored Procedure / NoWait | ✅ | 🚧 規劃中 |

## See Also

* [SQL - Basic Usage](basic-usage.md)
* [Migration Guide (v2 → v3)](../migration-v3.md)
