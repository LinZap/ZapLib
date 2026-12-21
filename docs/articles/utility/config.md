# Utility - Config

`Config` 靜態類別封裝 `Microsoft.Extensions.Configuration`，讓你可以用極簡的 API 讀取 `appsettings.json`、環境變數、User Secrets 或 DI 容器提供的 `IConfiguration`。

## Namespace

```csharp
using ZapLib.Utility;
```

## Bind with ASP.NET Core / Generic Host

若未主動綁定，`Config` 會自動從執行目錄載入 `appsettings.json`、`appsettings.{ENVIRONMENT}.json` 與環境變數。在 ASP.NET Core 或 Generic Host 中，建議於啟動時綁定主機的 `IConfiguration`：

```csharp
// 使用核心套件
Config.UseConfiguration(builder.Configuration);

// 若已安裝 ZapLib.AspNetCore，可一行同時綁定 Config 與 ValidPlatformOptions
builder.Services.AddZapLib(builder.Configuration);
```

## Read Settings

支援冒號 `:` 階層鍵值，找不到時會自動嘗試 `ZapLib:{key}` 區段，且**永不拋出例外**：

```csharp
string prefix = Config.Get("Drive:Prefix");            // 對應 appsettings.json 的 Drive.Prefix
string logDir = Config.Get("MyLog");                   // 頂層找不到時自動查 ZapLib:MyLog
string fallback = Config.Get("Missing", "default");    // 指定預設字串
int timeout = Config.Get<int>("ApiTimeout", 30);       // 自動轉型，失敗回傳預設值 30
string conn = Config.GetConnectionString("DefaultConn");

// 取得全部扁平化鍵值
Dictionary<string, string> all = Config.GetAll();

// 取得設定區段
IConfigurationSection section = Config.GetSection("ZapLib");
```

## Reload & Unit Testing

```csharp
// 手動重載設定（IConfigurationRoot）
Config.Reload();

// 單元測試中以記憶體字典注入設定，不依賴實體設定檔
Config.UseInMemory(new Dictionary<string, string>
{
    ["ZapLib:MyLog"] = Path.GetTempPath(),
    ["ConnectionStrings:DefaultConn"] = "Server=localhost;Database=Test;"
});

// 測試結束後重置
Config.Reset();
```

> v3 已移除舊版寫回 `App.config` / `Web.config` 的 `SetOrAdd` / `Delete` 等方法，詳見 [Migration Guide (v2 → v3)](../migration-v3.md)。
