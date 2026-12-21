# SQL - NoWait Execution

> **v3 套件**：`dotnet add package ZapLib.SqlServer`（命名空間維持 `ZapLib`）

`QuickExecuteNoWait` / `QuickExecNoWait` 提供 fire-and-forget 背景 SQL 執行方式。呼叫端送出後立即返回，不等待 SQL 或 Stored Procedure 執行完成，也不取得回傳值。

## Namespace

```csharp
using ZapLib;
```

## Execute SQL Text

```csharp
using SQL db = new SQL("DefaultConn");
db.Timeout = 1800;

db.QuickExecuteNoWait(
    "UPDATE SomeTable SET Status = @Status WHERE Id = @Id",
    new { Status = 1, Id = 123 }
);

// 呼叫後立即繼續往下執行
```

## Execute Stored Procedure

```csharp
using SQL db = new SQL("DefaultConn");
db.Timeout = 1800;

db.QuickExecNoWait(
    "sp_LongRunningJob",
    new { JobId = 123 }
);
```

## Behavior

NoWait 會在背景任務建立完全獨立的 `SqlConnection`、`SqlCommand` 與 `SqlTransaction`（自動釋放，且會帶入當下的 `SQLDBReplaceRules`、`Timeout` 與 `TraceCode`）。它不共用目前 `SQL` 實例的 `Conn` / `Cmd` / `Tran`，因此呼叫後可繼續以同一實例執行其他查詢。

## Error Handling & Security

NoWait 屬於 best-effort fire-and-forget：

* 不回傳結果、不支援 output parameter、不讓呼叫端 await
* 背景例外不會拋回呼叫端，失敗時自動記錄至 `MyLog`（敏感參數如密碼與 Token 會經 `LogSanitizer` 自動遮罩為 `***`）
* 行程結束時不保證背景任務一定完成；若需要可靠背景任務建議搭配 `BackgroundService` / Message Queue

## Transaction

建立 `SQL` 時若傳入 `transaction: true`，NoWait 背景任務會各自開啟獨立交易（成功 commit，失敗 rollback）。

## See Also

* [Modify](modify.md)
* [Stored Procedure](stored-procedure.md)
* [Transaction](transaction.md)
