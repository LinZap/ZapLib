# SQL - Bulk Copy

> **v3 套件**：`dotnet add package ZapLib.SqlServer`（命名空間維持 `ZapLib`）

當你需要將**數千～數百萬筆**資料寫進 SQL Server 時，請使用 `QuickBulkCopy` / `QuickBulkCopyAsync`。底層採用 `Microsoft.Data.SqlClient.SqlBulkCopy`，速度遠快於迴圈 `INSERT`。

## Namespace

```csharp
using System.Data;
using ZapLib;
```

## Basic Usage（Async & Sync）

```csharp
await using SQL db = new SQL("DefaultConn");
db.Timeout = 120; // 套用至 BulkCopyTimeout

DataTable dt = new DataTable();
dt.Columns.Add("name", typeof(string));
dt.Columns.Add("since", typeof(DateTime));

dt.Rows.Add("Book A", DateTime.Today);
dt.Rows.Add("Book B", DateTime.Today.AddDays(-1));
dt.Rows.Add("Book C", DateTime.Today.AddDays(-2));

// 非同步寫入（亦提供同步 db.QuickBulkCopy(dt, "Book")）
bool ok = await db.QuickBulkCopyAsync(dt, "Book");

if (!ok)
{
    Console.WriteLine("失敗：" + db.GetErrorMessage());
}
```

## Column Mapping

`QuickBulkCopy` 以 `DataTable.Columns[i].ColumnName` 對應目標資料表欄位名稱，建議欄位名稱與資料表完全一致。

## With Transaction

v3 已完整整合 `SqlBulkCopy` 交易傳遞：建立 `SQL` 時開啟 `transaction: true`，整批寫入失敗時會自動回滾，不留半截資料：

```csharp
await using SQL db = new SQL("DefaultConn", transaction: true);
bool ok = await db.QuickBulkCopyAsync(dt, "Book");
```

## With Triggers Enabled

`QuickBulkCopy` 內部啟用 `SqlBulkCopyOptions.FireTriggers`（會觸發目標表上的 trigger）。若為了極致吞吐量不想觸發 trigger，可手動 `ConnectAsync()` 後使用 `db.GetConnection()` 建立自訂 `SqlBulkCopy`：

```csharp
await using SQL db = new SQL("DefaultConn");
await db.ConnectAsync();

if (db.IsConn)
{
    using SqlBulkCopy bcp = new SqlBulkCopy(db.GetConnection());
    bcp.BulkCopyTimeout = db.Timeout;
    bcp.DestinationTableName = "Book";
    foreach (DataColumn col in dt.Columns)
        bcp.ColumnMappings.Add(col.ColumnName, col.ColumnName);
    await bcp.WriteToServerAsync(dt);
}
```

## Performance Tips

* DataTable 只放必要欄位，避免搬運無用資料
* 數百萬筆建議分批，每批約 `50,000 ~ 100,000` 筆
* 視資料量調高 `db.Timeout`（v3 會同步設定至 `SqlBulkCopy.BulkCopyTimeout`）

## See Also

* [Basic Usage](basic-usage.md)
* [Modify](modify.md)
* [Transaction](transaction.md)
