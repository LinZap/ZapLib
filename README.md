# [ZapLib](https://www.nuget.org/packages/ZapLib/)

[![NuGet Stable](https://img.shields.io/nuget/v/ZapLib.svg?label=nuget%20stable)](https://www.nuget.org/packages/ZapLib/)
[![NuGet v3](https://img.shields.io/nuget/vpre/ZapLib.svg?label=nuget%20v3)](https://www.nuget.org/packages/ZapLib/)
[![CI](https://github.com/LinZap/ZapLib/actions/workflows/ci.yml/badge.svg?branch=v3)](https://github.com/LinZap/ZapLib/actions/workflows/ci.yml)
[![License](https://img.shields.io/badge/license-MIT-blue.svg)](https://github.com/LinZap/ZapLib/blob/v3/LICENSE.md)

Inspired by jQuery and Node.js, **ZapLib v3** is a lightweight, modular **.NET 8** C# library that helps developers accomplish common tasks with concise code — HTTP requests, SQL Server / Oracle queries, SMTP email, ASP.NET Core S2S authorization, configuration, logging, JSON access, encryption, and reflection utilities.

## 📚 Documentation

- **v3 (Beta) 文件站**：**[https://linzap.github.io/ZapLib/v3/](https://linzap.github.io/ZapLib/v3/)**
- **v2 (Stable) 文件站**：[https://linzap.github.io/ZapLib/](https://linzap.github.io/ZapLib/)

完整使用手冊：教學文件、**[v2 → v3 遷移指南](https://linzap.github.io/ZapLib/v3/articles/migration-v3.html)**、以及由 5 個模組化套件自動產生的 **[API Reference](https://linzap.github.io/ZapLib/v3/api/)**。

## Modular Packages (v3)

ZapLib v3 將大型外部相依拆分為獨立套件，你可以按需安裝，不再被迫引入不需要的資料庫驅動或舊式 Web 套件：

| Package | Description | Key Dependencies |
| --- | --- | --- |
| **[`ZapLib`](https://www.nuget.org/packages/ZapLib/)** | 核心套件：`Fetch`、`Config`、`Crypto`、`PlatformValidator`、`MyLog`、`LogExecTime`、`JsonReader`、`JXPath`、`RegExp`、`ZipHelper`、`Cast`、`Mirror`、`DynamicObject`、`ClassMirror`、`DllLoader`、`QueryString` | `Newtonsoft.Json`, `Microsoft.Extensions.Configuration.*` |
| **[`ZapLib.SqlServer`](https://www.nuget.org/packages/ZapLib.SqlServer/)** | SQL Server：`SQL`、`ExpParam`、`OrderBy`、`SQLTypeAttribute` | `ZapLib`, `Microsoft.Data.SqlClient` |
| **[`ZapLib.Oracle`](https://www.nuget.org/packages/ZapLib.Oracle/)** | Oracle：`OracleSQL`（純託管、免安裝 Oracle Client） | `ZapLib`, `Oracle.ManagedDataAccess.Core` |
| **[`ZapLib.Mail`](https://www.nuget.org/packages/ZapLib.Mail/)** | SMTP 寄信：`Mailer`（支援 STARTTLS 與 Port 465 隱式 SSL） | `ZapLib`, `MailKit` |
| **[`ZapLib.AspNetCore`](https://www.nuget.org/packages/ZapLib.AspNetCore/)** | ASP.NET Core 整合：`[ValidPlatform]` Filter、Minimal API `RequireValidPlatform()`、`ValidPlatformMiddleware`、`AddZapLib()` | `ZapLib`, `Microsoft.AspNetCore.App` |

> 所有延伸套件皆維持既有 `ZapLib` / `ZapLib.Security` / `ZapLib.Utility` 命名空間，升級後幾乎無需大幅修改 `using`。

## Installation

**.NET CLI（v3.0.0-beta1 測試版）**

```bash
# Core package
dotnet add package ZapLib --version 3.0.0-beta1

# Optional modular extensions
dotnet add package ZapLib.SqlServer --version 3.0.0-beta1
dotnet add package ZapLib.Oracle --version 3.0.0-beta1
dotnet add package ZapLib.Mail --version 3.0.0-beta1
dotnet add package ZapLib.AspNetCore --version 3.0.0-beta1
```

**Legacy .NET Framework 4.7.2**

若專案仍在 `.NET Framework 4.7.2`，請續用 v2 穩定線：

```powershell
Install-Package ZapLib -Version 2.6.0
```

## System Requirement

| ZapLib Version | Target Framework |
| --- | --- |
| **`v3.x`** | **`.NET 8.0+`**（跨平台：Windows / Linux / macOS） |
| `v2.1.0` – `v2.6.0` | `.NET Framework 4.7.2` |
| `v1.23.0` | `.NET Framework 4.7.2`（legacy） |

## Quick Start

### 1. Configuration (`appsettings.json`)

v3 的 `Config` 底層改接 `Microsoft.Extensions.Configuration`，自動載入 `appsettings.json` 與環境變數，亦可在 ASP.NET Core 的 `Program.cs` 一行綁定 DI：

```csharp
builder.Services.AddZapLib(builder.Configuration);
```

```json
{
  "ConnectionStrings": {
    "DefaultConn": "Server=localhost;Database=Demo;User Id=sa;Password=...;",
    "OracleConn": "User Id=demo;Password=...;Data Source=localhost:1521/FREEPDB1"
  },
  "ZapLib": {
    "MyLog": "./logs",
    "SilentMode": "false",
    "PlatformKey": "your-strong-shared-secret"
  }
}
```

### 2. HTTP Request (`Fetch` — Sync & Async)

```csharp
using ZapLib;

using Fetch f = new Fetch("https://httpbin.org/get");
dynamic result = await f.GetAsync<dynamic>(new { name = "ZapLib" });
Console.WriteLine(result.args.name);   // ZapLib
```

### 3. SQL Server (`ZapLib.SqlServer`)

```csharp
using ZapLib;

await using SQL db = new SQL("DefaultConn");
dynamic[] rows = await db.QuickDynamicQueryAsync("SELECT * FROM Book WHERE id = @id", new { id = 1 });
int affected = await db.QuickExecuteAsync("UPDATE Book SET title = @title WHERE id = @id", new { id = 1, title = "v3" });
```

### 4. Oracle (`ZapLib.Oracle`)

```csharp
using ZapLib;

await using OracleSQL db = new OracleSQL("OracleConn");
HR_Row[] users = await db.QuickQueryAsync<HR_Row>(
    "SELECT * FROM HR_VIEW WHERE EMPN = @empn",
    new { empn = "E0001" }
);
```

### 5. ASP.NET Core `[ValidPlatform]` (`ZapLib.AspNetCore`)

```csharp
using ZapLib;
using ZapLib.Security;

// MVC Controller
[HttpPost("sync")]
[ValidPlatform]
public IActionResult Sync([FromBody] SyncRequest req) => Ok(new { ok = true });

// Minimal API
app.MapPost("/api/sync", (SyncRequest req) => Results.Ok(new { ok = true }))
   .RequireValidPlatform();
```

## Feature Highlights

| Module | Package | Purpose | Docs |
| --- | --- | --- | --- |
| `Fetch` | `ZapLib` | HTTP 封裝（Sync/Async、JSON、檔案上傳、`IHttpClientFactory`） | [📖](https://linzap.github.io/ZapLib/v3/articles/fetch/basic-usage.html) |
| `SQL` | `ZapLib.SqlServer` | SQL Server 查詢、Modify、Transaction、Bulk Copy、SP、NoWait | [📖](https://linzap.github.io/ZapLib/v3/articles/sql/basic-usage.html) |
| `ExpParam` / `OrderBy` | `ZapLib.SqlServer` | 參數化 `IN` 子句展開與 `ORDER BY` 白名單防注入 | [📖](https://linzap.github.io/ZapLib/v3/articles/sql/order-by.html) |
| `OracleSQL` | `ZapLib.Oracle` | Oracle 純託管連線、交易與 `@param` 自動轉 `:param` | [📖](https://linzap.github.io/ZapLib/v3/articles/sql/oracle.html) |
| `[ValidPlatform]` | `ZapLib.AspNetCore` | S2S 平台簽章驗證（MVC Filter / Minimal API / Middleware） | [📖](https://linzap.github.io/ZapLib/v3/articles/webapi/valid-platform.html) |
| `Mailer` | `ZapLib.Mail` | SMTP 寄信（Sync/Async、STARTTLS、Port 465 隱式 SSL、CID 附件） | [📖](https://linzap.github.io/ZapLib/v3/articles/mailer.html) |
| `Config` | `ZapLib` | `IConfiguration` 整合（`appsettings.json`、環境變數、記憶體測試） | [📖](https://linzap.github.io/ZapLib/v3/articles/utility/config.html) |
| `MyLog` / `LogExecTime` | `ZapLib` | 跨平台檔案日誌（翻頁讀取、ForceLog、執行時間追蹤） | [📖](https://linzap.github.io/ZapLib/v3/articles/logging/mylog.html) |
| `Crypto` / `MD5` | `ZapLib` | AES-CBC + HMAC-SHA256 加解密、MD5 雜湊與常數時間比對 | [📖](https://linzap.github.io/ZapLib/v3/articles/security/crypto.html) |
| `JsonReader` / `JXPath` | `ZapLib` | 安全的深層 JSON 結構遍歷與路徑取值 | [📖](https://linzap.github.io/ZapLib/v3/articles/json-reader.html) |
| `RegExp` | `ZapLib` | jQuery 風格正規表達式封裝（內建 ReDoS 超時保護） | [📖](https://linzap.github.io/ZapLib/v3/articles/regexp.html) |
| `ZipHelper` | `ZapLib` | 跨平台 Zip 壓縮與解壓縮（含 Zip Slip 防護） | [📖](https://linzap.github.io/ZapLib/v3/articles/utility/zip-helper.html) |
| `Cast` / `Mirror` / `QueryString` | `ZapLib` | 容錯型別轉換、反射工具與 QueryString 編解碼 | [📖](https://linzap.github.io/ZapLib/v3/articles/utility/cast.html) |
| `DynamicObject` / `ClassMirror` / `DllLoader` | `ZapLib` | 執行期動態建構型別、實體化與載入組件 | [📖](https://linzap.github.io/ZapLib/v3/articles/dynamic-object.html) |

## Changelog & Migration

- 完整改版紀錄：[CHANGELOG.md](https://github.com/LinZap/ZapLib/blob/v3/CHANGELOG.md)（[文件站版本](https://linzap.github.io/ZapLib/v3/articles/changelog.html)）
- v2 → v3 升級指南：[Migration Guide](https://linzap.github.io/ZapLib/v3/articles/migration-v3.html)

## License

ZapLib is released under the **MIT License**.

```
Copyright (C) 2018-2026 ZapLin

Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the "Software"), to deal in the Software without restriction, including without limitation the rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, and to permit persons to whom the Software is furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
```
