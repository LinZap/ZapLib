# [ZapLib](https://www.nuget.org/packages/ZapLib/)

[![NuGet](https://img.shields.io/nuget/v/ZapLib.svg)](https://www.nuget.org/packages/ZapLib/)
[![License](https://img.shields.io/badge/license-MIT-blue.svg)](https://github.com/LinZap/ZapLib/blob/master/LICENSE.md)

Inspired by jQuery and Node.js, **ZapLib v3** is a lightweight, modular **.NET 8** C# library that helps developers accomplish common tasks with concise code — HTTP requests, SQL Server / Oracle queries, SMTP email, ASP.NET Core S2S authorization, configuration, logging, JSON access, encryption, and reflection utilities.

## 📚 Documentation

- **v3 (Beta) 文件站**：**[https://linzap.github.io/ZapLib/v3/](https://linzap.github.io/ZapLib/v3/)**
- **v2 (Stable) 文件站**：[https://linzap.github.io/ZapLib/](https://linzap.github.io/ZapLib/)

完整使用手冊：教學文件、**[v2 → v3 遷移指南](docs/articles/migration-v3.md)**、以及由 5 個模組化套件自動產生的 API Reference。

## Modular Packages (v3)

ZapLib v3 將大型外部相依拆分為獨立套件，你可以按需安裝，不再被迫引入不需要的資料庫驅動或舊式 Web 套件：

| Package | Description | Key Dependencies |
| --- | --- | --- |
| **`ZapLib`** | 核心套件：`Fetch`、`Config`、`Crypto`、`PlatformValidator`、`MyLog`、`LogExecTime`、`JsonReader`、`JXPath`、`RegExp`、`ZipHelper`、`Cast`、`Mirror`、`DynamicObject`、`ClassMirror`、`DllLoader`、`QueryString` | `Newtonsoft.Json`, `Microsoft.Extensions.Configuration.*` |
| **`ZapLib.SqlServer`** | SQL Server：`SQL`、`ExpParam`、`OrderBy`、`SQLTypeAttribute` | `ZapLib`, `Microsoft.Data.SqlClient` |
| **`ZapLib.Oracle`** | Oracle：`OracleSQL`（純託管、免安裝 Oracle Client） | `ZapLib`, `Oracle.ManagedDataAccess.Core` |
| **`ZapLib.Mail`** | SMTP 寄信：`Mailer`（支援 STARTTLS 與 Port 465 隱式 SSL） | `ZapLib`, `MailKit` |
| **`ZapLib.AspNetCore`** | ASP.NET Core 整合：`[ValidPlatform]` Filter、Minimal API `RequireValidPlatform()`、`ValidPlatformMiddleware`、`AddZapLib()` | `ZapLib`, `Microsoft.AspNetCore.App` |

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
    new { empn = "625871" }
);
```

### 5. ASP.NET Core `[ValidPlatform]` (`ZapLib.AspNetCore`)

```csharp
using ZapLib.Security;

// MVC Controller
[HttpPost("sync")]
[ValidPlatform]
public IActionResult Sync([FromBody] SyncRequest req) => Ok(new { ok = true });

// Minimal API
app.MapPost("/api/sync", (SyncRequest req) => Results.Ok(new { ok = true }))
   .RequireValidPlatform();
```

## Changelog & Migration

- 完整改版紀錄：[CHANGELOG.md](CHANGELOG.md)
- v2 → v3 升級指南：[docs/articles/migration-v3.md](docs/articles/migration-v3.md)

## License

ZapLib is released under the **MIT License**.

```
Copyright (C) 2018-2026 ZapLin

Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the "Software"), to deal in the Software without restriction, including without limitation the rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, and to permit persons to whom the Software is furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
```
