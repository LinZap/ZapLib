# Mailer

> **v3 套件**：`dotnet add package ZapLib.Mail`（命名空間維持 `ZapLib`）

`Mailer` 是 ZapLib 對 SMTP 寄信的封裝，底層採用 [MailKit](https://github.com/jstedfast/MailKit)。v3 同時支援 STARTTLS、Port 465 隱式 SSL（自動選用 `SecureSocketOptions.SslOnConnect`，取代已移除的 `ImplicitMailer`）、同步 `Send()` 與原生非同步 **`SendAsync()`**，並實作 **`IDisposable`** 自動釋放附件串流。

## Namespace

```csharp
using MailKit.Security;
using ZapLib;
```

## Send a Simple Mail（Async & Sync）

```csharp
using Mailer mailer = new Mailer(
    MAIL_HOST: "smtp.gmail.com",
    MAIL_ACT:  "sender@gmail.com",
    MAIL_PWD:  "your-app-password",
    MAIL_PORT: 587,
    MAIL_SSL:  true
);

// 非同步寄信（亦提供同步 mailer.Send(...)）
bool ok = await mailer.SendAsync(
    to:      "alice@example.com",
    subject: "Hello from ZapLib v3",
    body:    "<h1>Hello!</h1><p>This is a test mail.</p>"
);

if (!ok)
{
    Console.WriteLine("寄信失敗：" + mailer.ErrMsg);
}
```

> **Port 465 隱式 SSL**：傳入 `MAIL_PORT: 465, MAIL_SSL: true` 時，v3 會自動設定 `SecureSocketOption = SecureSocketOptions.SslOnConnect`，無需舊版 `ImplicitMailer`。

## Multiple Recipients & Custom `From`

`to`、`cc`、`bcc` 皆接受逗號分隔的多位收件人；若寄件者顯示位址與 SMTP 登入帳號不同，可設定 `mailer.From`：

```csharp
using Mailer mailer = new Mailer("smtp.example.com", "smtp-login-user", "secret", 587, true);
mailer.From = "No-Reply <noreply@example.com>";

await mailer.SendAsync(
    to:      "alice@example.com, bob@example.com",
    subject: "週報",
    body:    "<p>本週進度…</p>",
    cc:      "manager@example.com",
    bcc:     "audit@example.com"
);
```

## With Attachments & Inline Images (CID)

```csharp
using Mailer mailer = new Mailer("smtp.example.com", "noreply@example.com", "pwd");

// 1. 內嵌圖片（回傳 Content-Id）
string cid = mailer.AddAttachments(Path.Combine("images", "logo.png"));
string body = $"<p>歡迎使用 ZapLib v3！</p><img src='cid:{cid}' />";

// 2. 同時透過 attchments 參數帶入一般附件
bool ok = await mailer.SendAsync(
    to:         "user@example.com",
    subject:    "報表通知",
    body:       body,
    attchments: new[] { Path.Combine("reports", "summary.pdf") }
);
// 寄送完成或離開 using 時，所有附件 FileStream 自動釋放不鎖檔
```

> 不存在的附件路徑會靜默忽略並回傳 `null`；v3 改用 `MimeKit.MimeTypes.GetMimeType` 判斷 MIME 類型（100% 跨平台，不依賴 `System.Web`）。

## Retry & Security

* `MAIL_RETRY` 控制總嘗試次數（預設 `1`，設為 `3` 代表最多嘗試 3 次；v3 已修復重試成功時仍誤回 `false` 的 Bug）。
* **安全性強化**：連線或寄信失敗寫入 `MyLog` 時，v3 **絕不記錄明文密碼 `MAIL_PWD`**。

## Configuration Summary

| 建構子參數 | 預設 | 說明 |
|---|---|---|
| `MAIL_HOST` | — | SMTP Server 位址（必填） |
| `MAIL_ACT` | — | 登入帳號（未設 `From` 時亦為寄件者） |
| `MAIL_PWD` | — | 登入密碼（空白則跳過認證，適合內部無認證 Relay） |
| `MAIL_PORT` | `587` | SMTP 埠號 |
| `MAIL_SSL` | `true` | 啟用加密（Port 465 自動 `SslOnConnect`，其餘 `StartTls`；`false` 為 `Auto`） |
| `MAIL_RETRY` | `1` | 最大嘗試次數（最小為 `1`） |

## See Also

* [Migration Guide (v2 → v3)](migration-v3.md)
* [Implicit Mailer (Removed in v3)](implicit-mailer.md)
