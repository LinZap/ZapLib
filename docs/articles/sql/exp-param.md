# SQL - ExpParam (IN Clause Expansion)

> **v3 套件**：`dotnet add package ZapLib.SqlServer`（命名空間維持 `ZapLib`）

ADO.NET 的 `SqlCommand.Parameters` 無法直接將陣列展開至 `IN (...)` 子句。`ExpParam` 會自動將括號內的單一參數 `(@ids)` 展開為參數化語法 `(@ids0,@ids1,@ids2)` 並安全綁定每個元素，完全防堵 SQL Injection。

## Namespace

```csharp
using System.Data;
using ZapLib;
```

## Basic Usage

```csharp
await using SQL db = new SQL("DefaultConn");

int[] ids = new[] { 1, 5, 10 };

ModelBook[] books = await db.QuickQueryAsync<ModelBook>(
    "SELECT * FROM Book WHERE id IN (@ids)",
    new
    {
        ids = new ExpParam(ids)
    }
);
// 實際送出：SELECT * FROM Book WHERE id IN (@ids0,@ids1,@ids2)
```

## 支援任何 `IEnumerable`

支援 `int[]`、`List<string>`、`HashSet<Guid>` 等任何 `IEnumerable`（亦可用於 `Dictionary<string, object>` 參數中）：

```csharp
List<string> names = new List<string> { "Alice", "Bob", "Carol" };

ModelUser[] users = await db.QuickQueryAsync<ModelUser>(
    "SELECT * FROM Users WHERE name IN (@names)",
    new { names = new ExpParam(names) }
);
```

## Empty Collection

傳入空集合時，`ExpParam` 會綁定單一 `DBNull.Value`（`IN (NULL)` 恆為 false，回傳 0 筆資料），不會造成 SQL 語法錯誤。

## With `[SQLType]` Hint

```csharp
public class QueryParam
{
    [SQLType(SqlDbType.NVarChar, Size = 50)]
    public ExpParam names { get; set; }
}

ModelUser[] users = await db.QuickQueryAsync<ModelUser>(
    "SELECT * FROM Users WHERE name IN (@names)",
    new QueryParam { names = new ExpParam(new[] { "Alice", "Bob" }) }
);
```

## Pattern Rules & Limits

* 必須為括號包住的參數格式：`IN (@paramName)`（括號內可含空白），且不影響同前綴的其他參數（如 `@ids_extra`）。
* 建議元素數量控制在 SQL Server 單一查詢參數上限（2,100 個）以內；超大批量請改用 [Bulk Copy](bulk-copy.md) 寫入暫存表後 `JOIN`。

## See Also

* [Basic Usage](basic-usage.md)
* [OrderBy (Whitelist)](order-by.md)
* [Modify](modify.md)
