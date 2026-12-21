# Global Config

ZapLib v3 各模組透過 `ZapLib.Utility.Config`（底層為 `Microsoft.Extensions.Configuration`）讀取 `appsettings.json`、環境對應設定檔或環境變數，作為**全域行為控制**。

> 所有設定都是**選填**；可以放在 `appsettings.json` 的頂層，或集中放在 `"ZapLib": { ... }` 區段下（頂層鍵值優先於 `ZapLib` 區段）。

## Quick Reference

| Key | 使用者 | 預設值 | 說明 |
|---|---|---|---|
| `SilentMode` | `MyLog`, `SQL`, `OracleSQL`, `Fetch`, `Mailer` | `false` | 全域關閉 ZapLib 內建 log |
| `ForceLog` | `MyLog` | `false` | 原始 log 寫入失敗時，集中寫入 `{fileName}.force{ext}` fallback 檔 |
| `MyLog` | `MyLog` | — | Log 儲存路徑（優先於 `Storage`） |
| `Storage` | `MyLog` | — | 通用儲存路徑（`MyLog` 未指定時的 fallback） |
| `LogExecTime` | `LogExecTime` | `false` | 紀錄 SQL / 操作執行時間到 log |
| `PlatformKey` | `Const.Key` / `Crypto` / `ValidPlatform` | `null` | S2S 平台驗證與 `Crypto` 預設金鑰（v3 不再內建硬編碼金鑰） |
| `PlatformGodKey` | `Const.GodKey` / `ValidPlatform` | `null` | 平台驗證上帝鑰匙（未設定時停用） |
| `DBHost` / `DBName` / `DBAct` / `DBPwd` | `SQL()` 無參數建構子 | — | 預設 SQL Server 連線資訊 |
| `EnableDBAlwaysOn` | `SQL` | `false` | 啟用 AlwaysOn ReadOnly 路由 |
| `SQLDBReplace:Enabled` / `SQLDBReplace:Rules:*` | `SQL` | `false` | 啟用 SQL DB Name 動態替換與規則清單 |

## `appsettings.json` 完整範例

```json
{
  "ConnectionStrings": {
    "DefaultConn": "Server=localhost;Database=MyDatabase;User ID=sa;Password=...;",
    "OracleConn": "User Id=demo;Password=...;Data Source=localhost:1521/FREEPDB1"
  },
  "ZapLib": {
    "MyLog": "./logs",
    "SilentMode": "false",
    "ForceLog": "true",
    "LogExecTime": "false",
    "PlatformKey": "your-strong-secret-key",
    "EnableDBAlwaysOn": "false",
    "SQLDBReplace": {
      "Enabled": true,
      "Rules": {
        "prod_db": "dev_db",
        "prod_log": "dev_log"
      }
    }
  }
}
```

## ASP.NET Core / Generic Host 綁定

```csharp
// ASP.NET Core（需安裝 ZapLib.AspNetCore）
builder.Services.AddZapLib(builder.Configuration);

// Console / Worker Service
ZapLib.Utility.Config.UseConfiguration(builder.Configuration);
```

## See Also

* [Utility / Config](utility/config.md) — `Config` 完整 API 說明
* [Migration Guide (v2 → v3)](migration-v3.md) — 從 `Web.config` 升級至 `appsettings.json`
