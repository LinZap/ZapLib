# SQL - Stored Procedure

> **v3 套件**：`dotnet add package ZapLib.SqlServer`（命名空間維持 `ZapLib`）

呼叫 SQL Server 預存程序（Stored Procedure，SP），並將 OUTPUT 參數自動綁定到 C# Model。

## Namespace

```csharp
using System.Data;
using Microsoft.Data.SqlClient;
using ZapLib;
```

## `QuickExecAsync<T>` / `QuickExec<T>`

`QuickExecAsync<T>`（同步版 `QuickExec<T>`）會自動開連線、綁定輸入參數與輸出 Model 屬性、執行 SP、讀回 OUTPUT 值並關閉連線：

### Example SP

```sql
CREATE PROCEDURE dbo.CreateOrder
    @userId   INT,
    @amount   MONEY,
    @orderId  INT          OUTPUT,
    @status   NVARCHAR(20) OUTPUT
AS
BEGIN
    INSERT INTO Orders (user_id, amount) VALUES (@userId, @amount);
    SET @orderId = SCOPE_IDENTITY();
    SET @status = 'created';
END
```

### 對應的 OUTPUT Model

使用 `[SQLType]` 指定字串類 OUTPUT 參數長度最為穩健：

```csharp
public class CreateOrderResult
{
    public int orderId { get; set; }

    [SQLType(SqlDbType.NVarChar, Size = 20)]
    public string status { get; set; }
}
```

### 呼叫

```csharp
await using SQL db = new SQL("DefaultConn");

CreateOrderResult result = await db.QuickExecAsync<CreateOrderResult>(
    "dbo.CreateOrder",
    new
    {
        userId = 100,
        amount = 1500
    }
);

if (result != null)
{
    Console.WriteLine($"新訂單 ID: {result.orderId}, 狀態: {result.status}");
}
else
{
    Console.WriteLine("SP 執行失敗：" + db.GetErrorMessage());
}
```

## INPUT-Only 或回傳結果集的 SP

* **無 OUTPUT 參數**：傳入空類別 `QuickExecAsync<EmptyResult>("dbo.PurgeOldOrders", new { days = 90 })`，或使用 [NoWait](no-wait.md) 的 `QuickExecNoWait`。
* **回傳 SELECT 結果集**：使用 `QuickQueryAsync<T>("EXEC dbo.PurgeOldOrders @days = @days", new { days = 90 })`。

## Multiple Result Sets（手動模式）

若 SP 同時回傳多個結果集與 OUTPUT 參數，請搭配 `await using` 使用手動模式：

```csharp
await using SQL db = new SQL("DefaultConn");
await db.ConnectAsync();

if (db.IsConn)
{
    db.Cmd.CommandText = "dbo.ComplexReport";
    db.Cmd.CommandType = CommandType.StoredProcedure;
    db.Cmd.Parameters.Clear();
    db.Cmd.Parameters.AddWithValue("@year", 2026);

    SqlParameter totalParam = new SqlParameter("@total", SqlDbType.Int) { Direction = ParameterDirection.Output };
    db.Cmd.Parameters.Add(totalParam);

    await using (SqlDataReader reader = await db.Cmd.ExecuteReaderAsync())
    {
        while (await reader.ReadAsync()) { /* 第一個結果集 */ }
        await reader.NextResultAsync();
        while (await reader.ReadAsync()) { /* 第二個結果集 */ }
    }

    int total = (int)totalParam.Value;
}
```

> **v3 變更**：v2 已標記 `[Obsolete]` 的 `Exec<T>` 已於 v3 移除，請一律改用 `QuickExec<T>` / `QuickExecAsync<T>`。

## See Also

* [Basic Usage](basic-usage.md)
* [Query](query.md)
* [NoWait Execution](no-wait.md)
