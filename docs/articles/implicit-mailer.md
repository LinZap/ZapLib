# Implicit Mailer (Removed in v3)

> [!WARNING]
> **`ImplicitMailer` 與舊依賴 `AIM` 已於 ZapLib `v3.0.0` 移除。**

請改用 `ZapLib.Mail` 套件中的 [`Mailer`](mailer.md)：在 v3 中，只要傳入 `MAIL_PORT: 465` 與 `MAIL_SSL: true`，`Mailer` 會自動選用 MailKit 原生的 `SecureSocketOptions.SslOnConnect`（隱式 SSL）。

```csharp
using ZapLib;

using Mailer mailer = new Mailer("smtp.example.com", "sender@example.com", "password", MAIL_PORT: 465, MAIL_SSL: true);
bool ok = await mailer.SendAsync("to@example.com", "Subject", "<p>Body</p>");
```

完整升級說明請見 [Migration Guide (v2 → v3)](migration-v3.md)。
