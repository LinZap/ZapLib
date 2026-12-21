# Getting Started

歡迎使用 **ZapLib v3**（`.NET 8.0+`）。本頁帶你在 5 分鐘內安裝套件、設定 `appsettings.json` 並跑出第一個範例。

## 1. Install

核心套件 `ZapLib` 包含 `Fetch`、`Config`、`Crypto`、`MyLog`、`Cast`、`Mirror`、`JsonReader`、`JXPath`、`ZipHelper`、`RegExp` 等常用工具；資料庫、郵件與 ASP.NET Core 整合採獨立模組按需安裝：

```bash
# 核心套件
dotnet add package ZapLib

# 依需求加裝
dotnet add package ZapLib.SqlServer
dotnet add package ZapLib.Oracle
dotnet add package ZapLib.Mail
dotnet add package ZapLib.AspNetCore
```

> 從 v2（`.NET Framework 4.7.2`）升級請參考 [Migration Guide: v2 → v3](migration-v3.md)。

## 2. Hello World

新建一個 `.NET 8` Console 專案，加入：

```csharp
using System;
using ZapLib;

using Fetch f = new Fetch("https://httpbin.org/get");
dynamic result = await f.GetAsync<dynamic>(new { name = "ZapLib" });
Console.WriteLine(result.args.name);   // ZapLib
```

## 3. 在 ASP.NET Core 中整合

於 `Program.cs` 註冊一行即可讓所有 ZapLib 模組共享 `IConfiguration`（包含 `appsettings.json`、環境變數與 User Secrets）：

```csharp
builder.Services.AddZapLib(builder.Configuration);
```

## 4. 接下來

依使用情境挑選下一站：

* 從 v2 升級 → [Migration Guide (v2 → v3)](migration-v3.md)
* 了解全域設定 → [Global Config](global-config.md)
* 呼叫 HTTP API → [Fetch / Basic Usage](fetch/basic-usage.md)
* 查 SQL Server → [SQL / Basic Usage](sql/basic-usage.md)
* 查 Oracle → [SQL / Oracle](sql/oracle.md)
* ASP.NET Core S2S 驗證 → [ASP.NET Core / ValidPlatform](webapi/valid-platform.md)
