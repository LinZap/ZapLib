# SQL - Modify (Insert / Update / Delete)

> **v3 套件**：`dotnet add package ZapLib.SqlServer`（命名空間維持 `ZapLib`）

v3 新增專用的 **`QuickExecute` / `QuickExecuteAsync`** 方法執行 `INSERT` / `UPDATE` / `DELETE` 並直接回傳受影響筆數（失敗回傳 `-1`），不再需要為了無結果集語法硬寫 `QuickQuery<object>`。

## Namespace

```csharp
using System.Data;
using ZapLib;
```

## INSERT

```csharp
await using SQL db = new SQL("DefaultConn");

int affected = await db.QuickExecuteAsync(
    "INSERT INTO Book (name, since) VALUES (@name, @since)",
    new
    {
        name  = "Clean Code",
        since = DateTime.Now
    }
);

if (affected < 0)
{
    Console.WriteLine("新增失敗：" + db.GetErrorMessage());
}
```

### INSERT + Return New ID

若需要取得剛插入的識別碼（`OUTPUT INSERTED.id`），請使用 `QuickQueryAsync<T>`：

```csharp
public class InsertResult
{
    public int id { get; set; }
}

InsertResult[] result = await db.QuickQueryAsync<InsertResult>(
    @"INSERT INTO Book (name, since)
      OUTPUT INSERTED.id
      VALUES (@name, @since)",
    new { name = "Clean Code", since = DateTime.Now }
);

int newId = result[0].id;
```

### Batch INSERT

要一次寫入數百～數百萬筆資料請使用 [Bulk Copy](bulk-copy.md)。

## UPDATE（直接取得受影響筆數）

```csharp
await using SQL db = new SQL("DefaultConn");

int affected = await db.QuickExecuteAsync(
    "UPDATE Book SET name = @name WHERE id = @id",
    new
    {
        id   = 1,
        name = "Clean Code (2nd Edition)"
    }
);

Console.WriteLine($"更新了 {affected} 筆");
```

## DELETE

```csharp
await using SQL db = new SQL("DefaultConn");

int deleted = await db.QuickExecuteAsync(
    "DELETE FROM Book WHERE id = @id",
    new { id = 99 }
);
```

## Parameter Type Mapping (`[SQLType]`)

需要精確指定 SQL 型別與長度（例如強制使用 `NVarChar(50)` 避免執行計畫快取膨脹）時，於參數 Model 加上 `[SQLType]`：

```csharp
public class InsertParam
{
    public int id { get; set; }

    [SQLType(SqlDbType.NVarChar, Size = 50)]
    public string name { get; set; }

    [SQLType(SqlDbType.Date)]
    public DateTime since { get; set; }
}

int affected = await db.QuickExecuteAsync(
    "INSERT INTO Book (id, name, since) VALUES (@id, @name, @since)",
    new InsertParam { id = 10, name = "Book A", since = DateTime.Today }
);
```

## Error Handling

* `QuickExecute` / `QuickExecuteAsync` 失敗時回傳 **`-1`**（成功時為受影響筆數 `>= 0`）
* `QuickQuery` / `QuickQueryAsync` 失敗時回傳 **`null`**
* 錯誤詳情一律可從 `db.GetErrorMessage()` 取得，並同步寫入 `MyLog`（敏感參數如 `password`/`token` 會自動遮罩為 `***`）。

## See Also

* [Basic Usage](basic-usage.md)
* [Transaction](transaction.md) — 多筆操作的原子性
* [Bulk Copy](bulk-copy.md) — 大量資料寫入
* [NoWait Execution](no-wait.md) — 背景不等待執行
