# Utility - ZipHelper

`ZipHelper` 把「在記憶體中拼出檔案結構 → 壓縮成 zip」這個流程包成 3 步驟：**`new ZipHelper` → `AddFile` → `Zip`**。底層用 .NET 內建的 `System.IO.Compression.ZipFile`。

## Namespace

```csharp
using ZapLib;
```

## Basic Usage

```csharp
ZipHelper zip = new ZipHelper(
    foldername: "backup-20260520",
    root: @"D:\tmp"
);

// 加檔案 — 第一個參數是 zip 中的相對路徑
zip.AddFile("", @"C:\data\config.xml");
zip.AddFile("reports", @"C:\data\2026-q1.pdf");
zip.AddFile("reports", @"C:\data\2026-q2.pdf");
zip.AddFile("images/icons", @"C:\data\logo.png");

if (zip.Zip())
{
    Console.WriteLine("壓縮成功：" + zip.ZipDist);
}
else
{
    foreach (var err in zip.ErrorLogs) Console.WriteLine(err);
}
```

**輸出**：`D:\tmp\backup-20260520.zip`

**內部結構**：

```
backup-20260520.zip
├── config.xml
├── reports/
│   ├── 2026-q1.pdf
│   └── 2026-q2.pdf
└── images/
    └── icons/
        └── logo.png
```

## How It Works

1. 建構子在 `root` 下**建立一個暫存資料夾**（名稱 = `foldername`）
2. 每次 `AddFile` 把檔案路徑記下來，必要時建立子目錄
3. `Zip()` 把暫存資料夾**整包壓縮**成 `.zip`，再**刪除暫存資料夾**
4. 最終 zip 路徑可從 `ZipDist` 取得

> **重要副作用**：建構子會**立即建立資料夾**。如果你 `new ZipHelper(...)` 後沒呼叫 `Zip()`，暫存資料夾會留在硬碟上 — 記得 `RemoveTmp()` 手動清除。

## Rename File in Zip

第三個參數可改檔名：

```csharp
zip.AddFile("docs", @"C:\data\readme.txt", newfilename: "README.md");
// zip 內：docs/README.md
```

## Path Sanitization & Zip Slip 防護（v3）

`ZipHelper` 不僅過濾子目錄中的 `.` 與 `..`，v3 更進一步對 `foldername` 與 `newfilename` 做單段檔名淨化與**基準目錄邊界驗證**（`Path.GetFullPath` 嚴格比對），徹底防堵目錄穿越與 Zip Slip 攻擊；同時支援跨平台路徑（`Path.Combine`），傳入 `foldername: null` 時會安全自動產生 GUID 目錄名：

```csharp
zip.AddFile("../../escape", Path.Combine("data", "sample.txt"), newfilename: "../../renamed.txt");
// 任何路徑穿越都會被淨化，檔案絕不會寫出至 Root 目錄之外
```

## Collision Handling

* **暫存資料夾名稱衝突** → 自動加上 GUID 後綴
* **最終 zip 檔名衝突** → 自動加上 GUID 後綴

```csharp
ZipHelper zip = new ZipHelper("backup", @"D:\tmp");
// 如果 D:\tmp\backup 已存在 → 實際資料夾叫 "backup-{guid}"
// 如果 D:\tmp\backup.zip 已存在 → 實際 zip 叫 "backup-{guid}.zip"
```

## Compression Level

固定使用 `CompressionLevel.Fastest` — 速度優先、壓縮比稍低。

如果需要更高壓縮比，請直接用 `System.IO.Compression.ZipFile`：

```csharp
ZipFile.CreateFromDirectory(srcDir, destZip, CompressionLevel.Optimal, true);
```

## Error Handling

`Zip()` 失敗時回 `false`，所有錯誤累積在 `ErrorLogs`：

```csharp
if (!zip.Zip())
{
    foreach (var err in zip.ErrorLogs)
    {
        Console.WriteLine(err);
    }
}
```

常見原因：

* `AddFile` 給的來源檔案不存在
* 目的地磁碟沒空間
* 沒有目的地的寫入權限
* `root` 路徑不存在

## Real-World Pattern: ASP.NET Core 動態打包下載

```csharp
[HttpPost("download")]
public async Task<IActionResult> DownloadReports([FromBody] int[] reportIds)
{
    await using SQL db = new SQL("DefaultConn");
    ZipHelper zip = new ZipHelper($"reports-{DateTime.Now:yyyyMMddHHmmss}", Path.GetTempPath());

    ModelReport[] reports = await db.QuickQueryAsync<ModelReport>(
        "SELECT * FROM Reports WHERE id IN (@ids)",
        new { ids = new ExpParam(reportIds) }
    );

    foreach (ModelReport r in reports ?? Array.Empty<ModelReport>())
    {
        zip.AddFile("", r.FilePath);
    }

    if (!zip.Zip())
    {
        return StatusCode(500, new { error = string.Join("\n", zip.ErrorLogs) });
    }

    return PhysicalFile(zip.ZipDist, "application/zip", Path.GetFileName(zip.ZipDist));
}
```

> 記得另寫一個 cleanup job 定期刪 temp 目錄下的 zip。

## See Also

* [System.IO.Compression.ZipFile (Microsoft Docs)](https://learn.microsoft.com/dotnet/api/system.io.compression.zipfile)
