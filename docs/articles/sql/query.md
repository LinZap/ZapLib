# SQL - Query

> **v3 套件**：`dotnet add package ZapLib.SqlServer`（命名空間維持 `ZapLib`）

進階查詢用法 — 手動連線、`SqlDataReader` 串流讀取、AlwaysOn 唯讀路由與 `TraceCode`。

## Namespace

```csharp
using Microsoft.Data.SqlClient;
using ZapLib;
```

## Quick vs Manual

| 方法 | 連線 | 適用情境 |
|---|---|---|
| `QuickQuery<T>` / `QuickQueryAsync<T>` | 自動開關 | 95% 的情境 — 強型別一次性查詢 |
| `QuickDynamicQuery` / `QuickDynamicQueryAsync` | 自動開關 | 不想宣告 Model 的一次性查詢 |
| `ConnectAsync()` + `QueryAsync()` | 手動 | 同一連線連續多次查詢、串流讀取大量資料、多步驟交易 |

## `QuickQueryAsync<T>` 詳解

```csharp
public Task<T[]> QuickQueryAsync<T>(
    string sql,
    object param = null,
    bool isfetchall = true,
    CancellationToken cancellationToken = default)
```

### `isfetchall` 參數

預設 `true` 取出全部資料；設為 `false` 時讀完第一筆即停止：

```csharp
await using SQL db = new SQL("DefaultConn");

ModelUser[] u = await db.QuickQueryAsync<ModelUser>(
    "SELECT * FROM Users WHERE email = @email",
    new { email = "alice@example.com" },
    isfetchall: false
);

bool exists = u != null && u.Length > 0;
```

### 欄位與屬性對應（v3 反射快取 + 安全轉型）

* **不分大小寫**：`EMAIL`、`email`、`Email` 皆對應 `Email`
* **屬性快取**：v3 以 `ConcurrentDictionary` 快取目標型別可寫屬性，大幅減少重複反射開銷
* **自動安全轉型**：`DBNull` 自動轉 `null`，且數值/列舉型別差異會經 `Cast.To` 安全轉換

## Manual Query（`ConnectAsync` → `QueryAsync` → `DisposeAsync`）

需要串流讀取巨量資料或共用同一條連線時，搭配 `await using` 自動釋放連線：

```csharp
await using SQL db = new SQL("DefaultConn");
await db.ConnectAsync();

if (db.IsConn)
{
    await using SqlDataReader reader = await db.QueryAsync(
        "SELECT id, name FROM BigTable WHERE created_at >= @from",
        new { from = DateTime.Today.AddDays(-30) });

    while (await reader.ReadAsync())
    {
        int id = reader.GetInt32(0);
        string name = reader.GetString(1);
        ProcessRow(id, name);
    }
}
```

> 手動模式下**錯誤會直接 throw**，需依需求自行 `try/catch`；離開 `await using` 區塊時會自動呼叫 `CloseAsync()` 釋放資源。

## Manual Fetch to Model

拿到 `SqlDataReader` 後可直接呼叫 `fetchAsync<T>()` / `fetch<T>()` 或 `dynamicFetchAsync()` / `dynamicFetch()`：

```csharp
await using SQL db = new SQL("DefaultConn");
await db.ConnectAsync();

if (db.IsConn)
{
    await using SqlDataReader reader = await db.QueryAsync("SELECT * FROM Users");
    ModelUser[] users = await db.fetchAsync<ModelUser>(reader);
}
```

## DB Always-On Read-Only Routing

若環境啟用 SQL Server AlwaysOn，想讓唯讀查詢自動路由到 ReadOnly Secondary：

```json
{
  "ZapLib": {
    "EnableDBAlwaysOn": "true"
  }
}
```

```csharp
await using SQL db = new SQL("DefaultConn");
db.SQLReadOnly = true;

// 若不想在 secondary 查無資料時自動切回主庫重查，可將 EnableReadOnlyFallback 設為 false
// db.EnableReadOnlyFallback = false;

ModelUser[] users = await db.QuickQueryAsync<ModelUser>("SELECT * FROM Users");
```

> **Fallback 機制**：預設 `EnableReadOnlyFallback = true`，當 secondary 回傳 0 筆資料時會自動切回 ReadWrite primary 重查一次，避免剛寫入尚未同步的讀取誤差。

## Trace Code

每個 `SQL` 實例皆有獨立的 `TraceCode`（GUID），寫入 `MyLog` 的執行時間與錯誤訊息都會帶上此代碼方便追蹤：

```csharp
await using SQL db = new SQL("DefaultConn");
Console.WriteLine($"TraceCode: {db.TraceCode}");
```

## See Also

* [Basic Usage](basic-usage.md)
* [Modify](modify.md) — `QuickExecute` / Insert / Update / Delete
* [OrderBy](order-by.md) — 動態排序白名單防注入
* [Transaction](transaction.md)
