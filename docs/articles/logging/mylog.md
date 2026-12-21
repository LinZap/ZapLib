# MyLog

> **v3 套件**：`ZapLib`（核心套件）

`MyLog` 是 ZapLib 內建的跨平台檔案日誌工具（Windows / Linux / macOS 皆原生支援）。多數 ZapLib 類別（`Fetch`、`SQL`、`OracleSQL`、`Mailer`…）失敗時會使用它寫入 log，你也可以直接拿來記錄應用程式事件。

## Namespace

```csharp
using ZapLib;
```

## Basic Write

```csharp
MyLog log = new MyLog();
log.Path = "./logs";
log.Write("API 呼叫開始");
// ... 業務邏輯
log.Write("API 呼叫完成");
```

**輸出檔案**：`./logs/20261221.txt`（UTF-8 編碼、內建寫入鎖避免同行程多執行緒搶檔）

```text
[14:30:01] API 呼叫開始
[14:30:03] API 呼叫完成
```

## Configurable Path

寫入路徑優先順序：

1. **物件屬性** `log.Path`
2. **設定檔** `MyLog`（含 `ZapLib:MyLog`）
3. **設定檔** `Storage`（含 `ZapLib:Storage`）

```json
{
  "ZapLib": {
    "MyLog": "./logs",
    "Storage": "./storage",
    "SilentMode": "false",
    "ForceLog": "true"
  }
}
```

> ⚠️ **目錄不存在會直接 return**，不會自動建立或 throw。請先以 `Directory.CreateDirectory(...)` 確保目錄存在。
> 🔒 **Path Traversal 防護（v3）**：若 `Name` 包含 `..` 或試圖跳出目標目錄的路徑，`MyLog` 會直接拒絕寫入／讀取。

## Custom Log Name & Silent Mode

```csharp
MyLog log = new MyLog("api-trace.log")
{
    Path = "./logs",
    SilentMode = "false"
};

bool isSilent = log.IsSilent; // v3 便利屬性
log.Write("custom name");
```

## Force Log

當正常寫入失敗（例如外部程式獨佔鎖定原檔案）且設定了 `ForceLog = "true"` 時，`MyLog` 會以 lock 保護將失敗資訊與原訊息集中附加到同目錄的單一 `.force` 檔案（例如 `20261221.force.txt`），絕不遞迴產生多個 GUID 檔。

## Read Log（逆向分頁讀取）

從最新往最舊翻頁讀取 log 內容（v3 使用 `FileShare.ReadWrite` 不阻塞寫入，並已修復 `MaxPage` 整數除法捨去問題）：

```csharp
MyLog log = new MyLog
{
    Path = "./logs",
    PageSize = 4096   // 每頁 4 KB
};

ModelLog page1 = log.Read(page: 1);

if (page1.Result)
{
    Console.WriteLine($"Total Page: {page1.MaxPage}");
    Console.WriteLine(page1.Data);
}
else
{
    Console.WriteLine("讀取失敗：" + page1.ErrMsg);
}
```

| `ModelLog` 屬性 | 說明 |
|---|---|
| `Data` | 該頁 UTF-8 純文字內容 |
| `Page` | 目前頁碼 |
| `MaxPage` | 總頁數（`Math.Ceiling` 精確計算） |
| `PageSize` | 每頁大小（bytes） |
| `Path` | 實際讀取的檔案完整路徑 |
| `Result` | 是否成功 |
| `ErrMsg` | 錯誤訊息 |

> **v3 變更**：原綁定 Windows 專用 API 的 `MyLog.Event()`（Windows 事件檢視器）已於 v3 移除，讓核心套件維持 100% 跨平台且零 Windows 專屬相依。

## See Also

* [LogExecTime](log-exec-time.md) — 紀錄執行時間
* [Global Config](../global-config.md) — `MyLog` / `Storage` / `SilentMode` / `ForceLog`
