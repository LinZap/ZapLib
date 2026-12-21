# ZapLib v3 (beta)

> [!NOTE]
> 你目前正在閱讀 **ZapLib `v3.0.0-beta1`（.NET 8.0+）** 文件站。若專案仍使用 `.NET Framework 4.7.2`（`v2.6.0`），請前往 **[v2 穩定版文件站](https://linzap.github.io/ZapLib/)**。

> 受 jQuery 與 Node.js 啟發，**ZapLib v3** 是一個輕量、模組化的 **.NET 8** 跨平台 C# 工具庫，協助開發者用最少的程式碼完成常見開發任務 — HTTP 請求、SQL Server / Oracle 查詢、SMTP 寄信、ASP.NET Core S2S 驗證、設定、日誌、JSON 與反射工具。

[![NuGet](https://img.shields.io/nuget/v/ZapLib.svg)](https://www.nuget.org/packages/ZapLib/)
[![License](https://img.shields.io/badge/license-MIT-blue.svg)](https://github.com/LinZap/ZapLib/blob/master/LICENSE.md)

## Install (v3 — .NET 8+)

ZapLib v3 拆分為 5 個模組化 NuGet 套件，依需求安裝：

```bash
dotnet add package ZapLib              # 核心（Fetch, Config, Crypto, MyLog, Cast, Mirror, JSON...）
dotnet add package ZapLib.SqlServer    # SQL Server（Microsoft.Data.SqlClient）
dotnet add package ZapLib.Oracle       # Oracle（Oracle.ManagedDataAccess.Core）
dotnet add package ZapLib.Mail         # SMTP Mailer（MailKit）
dotnet add package ZapLib.AspNetCore   # ASP.NET Core [ValidPlatform] 與 DI 整合
```

> 若仍在 `.NET Framework 4.7.2`，請安裝 `ZapLib` `2.6.0`；從 v2 升級請見 **[Migration Guide: v2 → v3](articles/migration-v3.md)**。

## System Requirement

| ZapLib 版本 | 目標框架 |
| --- | --- |
| **`v3.x`** | **`.NET 8.0+`**（跨平台：Windows / Linux / macOS） |
| `v2.1.0` – `v2.6.0` | `.NET Framework 4.7.2` |
| `v1.23.0` | `.NET Framework 4.7.2`（legacy） |

## Hello, ZapLib v3

三行程式碼呼叫 HTTP API 並取回 JSON（同步與原生 `async/await` 皆支援）：

```csharp
using ZapLib;

using Fetch f = new Fetch("https://httpbin.org/get");
dynamic result = await f.GetAsync<dynamic>(new { name = "ZapLib" });

Console.WriteLine(result.args.name);   // ZapLib
```

或者用 3 行查 SQL Server（支援 `await using` 自動釋放連線）：

```csharp
using ZapLib;

await using SQL db = new SQL("DefaultConn");
dynamic[] rows = await db.QuickDynamicQueryAsync("SELECT * FROM Book WHERE id = @id", new { id = 1 });

Console.WriteLine(rows[0].name);
```

## 如何閱讀本站

本文件分成兩大區塊：

* **[Articles](articles/getting-started.md)** — 主題式教學、**[v2 → v3 遷移指南](articles/migration-v3.md)**、設定與各模組真實情境範例
* **[API Reference](api/)** — 由 5 個 v3 套件 XML doc comments 自動產生的完整型別 / 方法 / 屬性字典

## License

ZapLib 以 [MIT License](https://github.com/LinZap/ZapLib/blob/master/LICENSE.md) 釋出。
文件部分以創用 CC 姓名標示-非商業性-相同方式分享 3.0 台灣 授權條款釋出。
