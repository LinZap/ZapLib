# SQL - Transaction

> **v3 套件**：`dotnet add package ZapLib.SqlServer`（命名空間維持 `ZapLib`）

當多個 SQL 操作必須**全成功或全失敗**時，在建立 `SQL` 物件時傳入 `transaction: true` 即可啟用交易。

## Namespace

```csharp
using Microsoft.Data.SqlClient;
using ZapLib;
```

## Enable Transaction

```csharp
await using SQL db = new SQL("DefaultConn", transaction: true);
```

啟用後：

* `Connect()` / `ConnectAsync()` 會自動呼叫 `BeginTransaction`
* 單次 `QuickXxx` 方法成功會自動 `Commit`，失敗自動 `Rollback`
* `QuickBulkCopy` / `QuickBulkCopyAsync`（v3 已修復交易傳遞）同樣在交易內原子執行

## ⚠️ `QuickXxx` 為單次交易

每次呼叫 `QuickXxx` 都會各自開啟並關閉連線與交易。若需要**多條 SQL 共用同一筆交易**，請使用手動模式：

```csharp
await using SQL db = new SQL("DefaultConn", transaction: true);
await db.ConnectAsync();

if (db.IsConn)
{
    try
    {
        db.Cmd.CommandText = "INSERT INTO Orders (user_id, total) VALUES (@uid, @total)";
        db.Cmd.Parameters.Clear();
        db.Cmd.Parameters.AddWithValue("@uid", 100);
        db.Cmd.Parameters.AddWithValue("@total", 1500);
        await db.Cmd.ExecuteNonQueryAsync();

        db.Cmd.CommandText = "UPDATE Inventory SET stock = stock - 1 WHERE product_id = @pid";
        db.Cmd.Parameters.Clear();
        db.Cmd.Parameters.AddWithValue("@pid", 200);
        await db.Cmd.ExecuteNonQueryAsync();

        await db.Tran.CommitAsync();
    }
    catch (Exception ex)
    {
        await db.Tran.RollbackAsync();
        Console.WriteLine("交易失敗：" + ex.Message);
    }
}
```

> 離開 `await using` 區塊時會自動呼叫 `CloseAsync()` 釋放 `Cmd`、`Tran` 與 `Conn`。

## Async Helper Pattern

```csharp
public static async Task<bool> RunInTransactionAsync(string connName, Func<SQL, Task> work, CancellationToken ct = default)
{
    await using SQL db = new SQL(connName, transaction: true);
    await db.ConnectAsync(ct);
    if (!db.IsConn) return false;

    try
    {
        await work(db);
        await db.Tran.CommitAsync(ct);
        return true;
    }
    catch (Exception ex)
    {
        try { await db.Tran.RollbackAsync(ct); } catch { }
        new MyLog().Write("Transaction failed: " + ex);
        return false;
    }
}
```

## Bulk Copy with Transaction

```csharp
await using SQL db = new SQL("DefaultConn", transaction: true);

DataTable dt = BuildDataTable(largeData);
bool ok = await db.QuickBulkCopyAsync(dt, "TargetTable");

if (!ok)
{
    Console.WriteLine("批次寫入失敗，已自動 rollback：" + db.GetErrorMessage());
}
```

## See Also

* [Basic Usage](basic-usage.md)
* [Modify](modify.md)
* [Bulk Copy](bulk-copy.md)
