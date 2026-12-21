# Migration Guide: v2 → v3

本指南協助你將使用 ZapLib `v2.x`（`.NET Framework 4.7.2`）的專案升級至 **`v3.0.0`（`.NET 8.0` 模組化架構）**。

> [!IMPORTANT]
> 若你的專案仍停留在 `.NET Framework 4.7.2`，請繼續使用 `ZapLib 2.6.0`（位於 `master` 分支）。`v3.0.0` 僅支援 `.NET 8.0+`。

---

## 1. 安裝對應的模組化 NuGet 套件

v3 將單一肥大套件拆分為 5 個獨立套件，請依實際需求安裝（所有延伸套件皆維持原 `ZapLib` 命名空間，**既有的 `using ZapLib;` 幾乎不需修改**）：

| 你原本使用的類別 | v3 需要安裝的套件 |
| --- | --- |
| `Fetch`, `Config`, `Crypto`, `MyLog`, `LogExecTime`, `Cast`, `Mirror`, `JsonReader`, `JXPath`, `RegExp`, `ZipHelper`, `DynamicObject`, `ClassMirror`, `DllLoader`, `QueryString` | `ZapLib`（核心必裝） |
| `SQL`, `ExpParam`, `OrderBy`, `SQLTypeAttribute`, `ISQLParam` | `ZapLib.SqlServer` |
| `OracleSQL` | `ZapLib.Oracle` |
| `Mailer` | `ZapLib.Mail` |
| `[ValidPlatform]`（ASP.NET Core Filter / Middleware / Minimal API） | `ZapLib.AspNetCore` |

```bash
dotnet add package ZapLib
dotnet add package ZapLib.SqlServer
dotnet add package ZapLib.Oracle
dotnet add package ZapLib.Mail
dotnet add package ZapLib.AspNetCore
```

---

## 2. 設定檔遷移：`Web.config` / `App.config` → `appsettings.json`

v3 的 `Config` 底層已改接 `Microsoft.Extensions.Configuration`。

### 2.1 讀取設定

既有的 `Config.Get("Drive:Prefix")` 與 `Config.GetConnectionString("DefaultConn")` **完全不用改寫**：

```json
{
  "ConnectionStrings": {
    "DefaultConn": "Server=localhost;Database=AppDb;User Id=sa;Password=...;",
    "OracleConn": "User Id=demo;Password=...;Data Source=localhost:1521/FREEPDB1"
  },
  "Drive": {
    "Prefix": "/drive"
  },
  "ZapLib": {
    "MyLog": "./logs",
    "SilentMode": "false",
    "ForceLog": "true",
    "EnableDBAlwaysOn": "false",
    "PlatformKey": "your-strong-secret-key"
  }
}
```

> `Config.Get("MyLog")` 會優先找頂層 `MyLog`，找不到時自動回退查詢 `ZapLib:MyLog`。

### 2.2 與 ASP.NET Core / Generic Host DI 綁定

在 `Program.cs` 呼叫一次即可讓所有 ZapLib 元件共用主機設定（包含環境變數、User Secrets、Key Vault）：

```csharp
// 安裝 ZapLib.AspNetCore 時（同時綁定 Config 與 ValidPlatformOptions）
builder.Services.AddZapLib(builder.Configuration);

// 或僅使用核心 ZapLib（Console / Worker Service）
ZapLib.Utility.Config.UseConfiguration(builder.Configuration);
```

### 2.3 `SQLDBReplace` 設定格式

JSON 不允許同一個節點既是字串又是物件，v3 的 `SQL` 支援現代階層寫法（亦保留環境變數扁平寫法）：

```json
{
  "ZapLib": {
    "SQLDBReplace": {
      "Enabled": true,
      "Rules": {
        "OldProdDB": "NewUatDB",
        "OldLogDB": "NewLogDB"
      }
    }
  }
}
```

### 2.4 已移除的寫檔型 Config 方法

v3 移除 `Config.SetOrAdd`、`Config.Delete`、`Config.SetOrAddConnectionString`、`Config.DeleteConnectionString` 與 `Config.Refresh`：
- 設定檔熱重載已由 `reloadOnChange: true` 自動處理，亦可手動呼叫 `Config.Reload()`。
- 單元測試請改用 `Config.UseInMemory(new Dictionary<string, string> { ... })` 並於清理時呼叫 `Config.Reset()`。

---

## 3. 安全金鑰：`Const.Key` / `Const.GodKey` 不再提供硬編碼預設值

v3 移除原始碼中的預設金鑰與預設上帝鑰匙（兩者預設皆為 `null`）：

- **使用 `Crypto.AESEncryption` / `Fetch.ValidPlatform` / `[ValidPlatform]` 前**，請擇一配置：
  1. 在 `appsettings.json` 或環境變數設定 `ZapLib:PlatformKey`（推薦，搭配 `builder.Services.AddZapLib(builder.Configuration)`）。
  2. 在應用程式啟動時顯式指派 `Const.Key = "...";`。
  3. 個別服務加解密可直接用 `new Crypto("per-service-key", Encoding.UTF8)`。
- 若舊專案仍使用已在 v2.6 移除的 `Crypto.DESEncryption` / `DESDecryption`，請全面改用 `AESEncryption` / `AESDecryption`。

---

## 4. 移除的類別與替代方案

| v2 API / 類別 | 狀態 | v3 替代方案 |
| --- | --- | --- |
| `SQL.Connet()` | 已移除 | `SQL.Connect()` / `SQL.ConnectAsync()` |
| `SQL.BuildconnString()` | 已移除 | `SQL.BuildConnectionString()` |
| `SQL.Exec<T>()` | 已移除 | `SQL.QuickExec<T>()` / `SQL.QuickExecAsync<T>()` |
| `OracleSQL.Connet()` | 已移除 | `OracleSQL.Connect()` / `OracleSQL.ConnectAsync()` |
| `Fetch.SetRequestContnet()` | 已移除 | `Fetch.SetRequestContent()` |
| `ImplicitMailer`（`AIM`） | 已移除 | 使用 `ZapLib.Mail` 的 `Mailer`（Port `465` + `MAIL_SSL: true` 會自動選用 `SecureSocketOptions.SslOnConnect`） |
| `ExtApiHelper` | 已移除 | 直接使用 ASP.NET Core 內建 `ControllerBase`、`IActionResult`、`Results`、`Request.Headers`、`Request.Query`、`Request.Cookies`、`Response.Cookies` |
| `ApiControllerSignalR<T>` | 已移除 | 直接使用 ASP.NET Core SignalR DI 注入 `IHubContext<THub>`（不再需要 `owin:AutomaticAppStartup=false`） |
| `MyLog.Event()` | 已移除 | v3 為跨平台純 .NET 8，請改用 `MyLog.Write()` 或 ASP.NET Core `ILogger` |
| `ValidPlatformAttribute.IsVaild()` | 已重新命名 | `ValidPlatformAttribute.IsValid()` 或核心的 `PlatformValidator.IsValid()` |

---

## 5. 推薦採用的 v3 現代化寫法

### 資源釋放（`using` / `await using`）與原生 Async

```csharp
// SQL Server（新增 QuickExecute / Async / IDisposable）
await using SQL db = new SQL("DefaultConn");
User[] users = await db.QuickQueryAsync<User>("SELECT * FROM Users WHERE Id = @id", new { id = 1 });
int affected = await db.QuickExecuteAsync("UPDATE Users SET Active = 1 WHERE Id = @id", new { id = 1 });

// Fetch（整合 IHttpClientFactory）
using Fetch f = new Fetch(httpClientFactory.CreateClient(), "https://api.example.com/items");
dynamic data = await f.GetAsync<dynamic>(new { page = 1 });

// LogExecTime（支援 using 自動記錄）
using LogExecTime timer = new LogExecTime("BatchSync");
```

### ASP.NET Core `[ValidPlatform]`

```csharp
// Program.cs
builder.Services.AddZapLib(builder.Configuration);

// Controller
[HttpPost("notify")]
[ValidPlatform]
public IActionResult Notify([FromBody] NotifyPayload body) => Ok(new { ok = true });

// Minimal API
app.MapPost("/api/notify", (NotifyPayload body) => Results.Ok(new { ok = true }))
   .RequireValidPlatform();
```

---

## 6. 注意行為修正（Bug Fixes）

升級至 v3 時，請特別注意以下原本的 Bug 已被修正：

- **`Cast.To<T>(obj, def_val)`**：轉換失敗、傳入 `null` 或 `DBNull.Value` 時，現在會正確回傳你指定的 `def_val`（舊版誤回傳 `default(T)`，例如 `0`）。
- **`OrderBy.WhiteList(...)`**：回傳的委派現在可安全重複呼叫與多執行緒並行使用（舊版會在呼叫一次後清除內部白名單）。
- **`MyLog.Read(page)`**：修正 `MaxPage` 整數除法無條件捨去的問題。
- **`Mailer`**：失敗日誌不再輸出明文密碼 `MAIL_PWD`，並修復重試成功仍回傳 `false` 的問題。
