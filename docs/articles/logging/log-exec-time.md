# LogExecTime

> **v3 套件**：`ZapLib`（核心套件）

`LogExecTime` 是一個極簡的計時工具 — 建立當下即開始計時，支援手動呼叫 `Log()` 或透過 **`using` 離開區塊時自動記錄耗時**（v3 新增 `IDisposable` 實作且防重複記錄）。

## Namespace

```csharp
using ZapLib;
```

## Basic Usage（v3 推薦 `using` 寫法）

```csharp
using (LogExecTime t = new LogExecTime("Heavy Calculation"))
{
    await Task.Delay(500);
}
// 離開 using 區塊時自動呼叫 Log()
```

亦可手動呼叫 `Log()`（後續即使離開 `using` 也不會重複寫兩次）：

```csharp
using LogExecTime t = new LogExecTime("Manual Step");
DoWork();
t.Log();
Console.WriteLine($"耗時：{t.DiffTime.TotalMilliseconds} ms");
```

**Log 檔輸出：**

```text
[11:40:19] [Log Exec Time] Heavy Calculation
Takes 0.502 second
```

## Enable / Disable Globally

`Log()` 是否寫檔由 `appsettings.json` 或環境變數控制：

```json
{
  "ZapLib": {
    "LogExecTime": "true",
    "MyLog": "./logs"
  }
}
```

* `"true"` → 寫入 `MyLog`
* `"false"` 或未設定 → 不寫檔，但仍會計算 `EndTime` 與 `DiffTime` 供程式讀取

## SQL Auto-Tracing

`SQL` 與 `OracleSQL` 內部皆已自動包好 `LogExecTime`，開啟 `ZapLib:LogExecTime = "true"` 即可自動追蹤每條 SQL 的耗時與 `TraceCode`（且敏感參數會經 `LogSanitizer` 自動遮罩為 `***`）。

## Properties

| 屬性 | 說明 |
|---|---|
| `Name` | 行為名稱 |
| `StartTime` | 建構當下時間 |
| `EndTime` | 呼叫 `Log()` 當下時間 |
| `DiffTime` | `EndTime - StartTime` |

## See Also

* [MyLog](mylog.md)
* [Global Config](../global-config.md)
