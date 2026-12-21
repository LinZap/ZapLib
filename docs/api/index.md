# API Reference

本區由 [DocFX](https://dotnet.github.io/docfx/) 從 ZapLib v3 全部 **5 個模組化套件**的 XML doc comments 自動產生，列出所有 public 型別、方法、屬性與擴充方法。

## 套件與命名空間對照

ZapLib v3 所有延伸套件皆維持既有的 `ZapLib` 命名空間家族，降低從 v2 升級的搬遷成本：

| Namespace | 主要型別 | 所屬套件 |
|---|---|---|
| [`ZapLib`](ZapLib.yml) | `Fetch`、`MyLog`、`LogExecTime`、`RegExp`、`ZipHelper`、`DynamicObject`、`ClassMirror` | `ZapLib`（Core） |
| [`ZapLib`](ZapLib.yml) | `SQL`、`ExpParam`、`ISQLParam`、`SQLTypeAttribute`、`ISQLTypeAttribute` | `ZapLib.SqlServer` |
| [`ZapLib`](ZapLib.yml) | `OracleSQL` | `ZapLib.Oracle` |
| [`ZapLib`](ZapLib.yml) | `Mailer` | `ZapLib.Mail` |
| [`ZapLib`](ZapLib.yml) | `ZapLibAspNetCoreExtensions`（`AddZapLib`、`RequireValidPlatform`、`UseValidPlatform`） | `ZapLib.AspNetCore` |
| [`ZapLib.Utility`](ZapLib.Utility.yml) | `Config`、`Cast`、`Mirror`、`QueryString`、`JXPath`、`DllLoader`、`MD5`、`LogSanitizer` | `ZapLib`（Core） |
| [`ZapLib.Utility.SQLString`](ZapLib.Utility.SQLString.yml) | `OrderBy`（SQL 排序白名單防注入） | `ZapLib.SqlServer` |
| [`ZapLib.Security`](ZapLib.Security.yml) | `Crypto`、`Const`、`PlatformValidator` | `ZapLib`（Core） |
| [`ZapLib.Security`](ZapLib.Security.yml) | `ValidPlatformAttribute`、`ValidPlatformEndpointFilter`、`ValidPlatformMiddleware`、`ValidPlatformOptions` | `ZapLib.AspNetCore` |
| [`ZapLib.Json`](ZapLib.Json.yml) | `JsonReader`、`IJsonTuple`、`ObjectTuple`、`ArrayTuple`、`ValueTuple` | `ZapLib`（Core） |
| [`ZapLib.Model`](ZapLib.Model.yml) | `ModelFile`、`ModelLog`、`ModelMultiPart` | `ZapLib`（Core） |

## 如何使用本區

* 左側 sidebar 可瀏覽完整型別樹
* 每個型別頁列出該型別所有 public 成員、繼承關係、實作介面與 `async` 多載
* 想看「**這個 API 怎麼用、為什麼這樣設計**」請回到 [Articles](../articles/getting-started.md) — 那才是教學區
* 從 v2 升級的類別去向與替換對照請見 [Migration Guide (v2 → v3)](../articles/migration-v3.md)

## 找不到想要的型別？

* 它可能是 `internal` 或 `private` — 本區只列公開 API
* 它可能屬於 v3 已移除的 `.NET Framework` 專屬類別（如 `ExtApiHelper`、`ApiControllerSignalR<T>`、`ImplicitMailer`）— 請見 [Migration Guide](../articles/migration-v3.md)
* 它可能是第三方相依套件型別（`HttpClient`、`SqlConnection`、`MailKit` 等）— 請查對應官方文件
