using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;
using MimeKit.Text;
using MimeKit.Utils;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using ZapLib.Utility;

namespace ZapLib
{
    /// <summary>
    /// SMTP 郵件發送工具（底層採用 <c>MailKit</c>，同時支援 STARTTLS 與隱式 SSL <see cref="SecureSocketOptions.SslOnConnect"/>）。
    /// </summary>
    public class Mailer : IDisposable
    {
        /// <summary>SMTP 連線物件</summary>
        public SmtpClient smtp { set; get; }

        /// <summary>EMAIL 物件</summary>
        public MimeMessage mail { set; get; }

        private readonly MyLog log;
        private readonly int maxAttempts;
        private readonly int MAIL_PORT;
        private readonly string MAIL_PWD;
        private readonly string MAIL_ACT;
        private readonly string MAIL_HOST;
        private readonly List<Stream> _ownedStreams = new List<Stream>();

        /// <summary>郵件的附件列表</summary>
        public List<MimePart> AttachmentsList { get; private set; }

        /// <summary>錯誤訊息</summary>
        public string ErrMsg { get; private set; }

        /// <summary>使用連線的加密協議（Port 465 隱式 SSL 可設為 <see cref="SecureSocketOptions.SslOnConnect"/>）</summary>
        public SecureSocketOptions SecureSocketOption { get; set; }

        /// <summary>
        /// 可選的寄件者顯示地址；若未設定則使用登入帳號 <c>MAIL_ACT</c>
        /// </summary>
        public string From { get; set; }

        /// <summary>
        /// 建構子，初始化必要 SMTP 參數
        /// </summary>
        /// <param name="MAIL_HOST">SMTP Server 位置</param>
        /// <param name="MAIL_ACT">登入帳號</param>
        /// <param name="MAIL_PWD">登入密碼</param>
        /// <param name="MAIL_PORT">SMTP Server 埠號，預設 587</param>
        /// <param name="MAIL_SSL">是否啟用 TLS/SSL 加密（Port 465 自動選用 SslOnConnect，其餘選用 StartTls）</param>
        /// <param name="MAIL_RETRY">嘗試寄送次數（含首次），預設 1</param>
        public Mailer(string MAIL_HOST, string MAIL_ACT, string MAIL_PWD, int MAIL_PORT = 587, bool MAIL_SSL = true, int MAIL_RETRY = 1)
        {
            AttachmentsList = new List<MimePart>();
            log = new MyLog { SilentMode = Config.Get("SilentMode") };
            this.MAIL_HOST = MAIL_HOST;
            this.MAIL_ACT = MAIL_ACT;
            this.MAIL_PWD = MAIL_PWD;
            this.MAIL_PORT = MAIL_PORT;
            SecureSocketOption = MAIL_SSL
                ? (MAIL_PORT == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls)
                : SecureSocketOptions.Auto;
            maxAttempts = Math.Max(1, MAIL_RETRY);
            ErrMsg = string.Empty;
        }

        /// <summary>
        /// 同步送出郵件
        /// </summary>
        /// <param name="to">收件者 email，多個用逗號隔開</param>
        /// <param name="subject">信件主旨</param>
        /// <param name="body">信件內文（HTML）</param>
        /// <param name="cc">副本（不需要可傳 null）</param>
        /// <param name="bcc">密件副本（不需要可傳 null）</param>
        /// <param name="attchments">附加檔案實體路徑陣列</param>
        /// <returns>是否寄送成功</returns>
        public bool Send(string to, string subject, string body, string cc = null, string bcc = null, string[] attchments = null)
        {
            return SendAsync(to, subject, body, cc, bcc, attchments).GetAwaiter().GetResult();
        }

        /// <summary>
        /// 非同步送出郵件
        /// </summary>
        /// <param name="to">收件者 email，多個用逗號隔開</param>
        /// <param name="subject">信件主旨</param>
        /// <param name="body">信件內文（HTML）</param>
        /// <param name="cc">副本（不需要可傳 null）</param>
        /// <param name="bcc">密件副本（不需要可傳 null）</param>
        /// <param name="attchments">附加檔案實體路徑陣列</param>
        /// <param name="cancellationToken">取消權杖</param>
        /// <returns>是否寄送成功</returns>
        public async Task<bool> SendAsync(
            string to,
            string subject,
            string body,
            string cc = null,
            string bcc = null,
            string[] attchments = null,
            CancellationToken cancellationToken = default)
        {
            ErrMsg = string.Empty;
            if (string.IsNullOrWhiteSpace(MAIL_HOST))
            {
                ErrMsg = "MAIL_HOST is Empty";
                return false;
            }

            try
            {
                mail = BuildMessage(to, subject, body, cc, bcc, attchments);

                using (smtp = new SmtpClient())
                {
                    await smtp.ConnectAsync(MAIL_HOST, MAIL_PORT, SecureSocketOption, cancellationToken).ConfigureAwait(false);
                    if (!string.IsNullOrWhiteSpace(MAIL_PWD))
                    {
                        await smtp.AuthenticateAsync(MAIL_ACT, MAIL_PWD, cancellationToken).ConfigureAwait(false);
                    }

                    bool sent = await SendWithRetryAsync(cancellationToken).ConfigureAwait(false);
                    if (smtp.IsConnected)
                    {
                        await smtp.DisconnectAsync(true, cancellationToken).ConfigureAwait(false);
                    }
                    return sent;
                }
            }
            catch (Exception e)
            {
                ErrMsg = e.ToString();
                log.Write($"SMTP Connect Fail, MAIL_HOST={MAIL_HOST}, MAIL_PORT={MAIL_PORT}, SecureSocketOption={SecureSocketOption}, MAIL_ACT={MAIL_ACT}");
                log.Write(e.ToString());
                return false;
            }
            finally
            {
                DisposeOwnedStreams();
                smtp = null;
            }
        }

        /// <summary>
        /// 建立 <see cref="MimeMessage"/>（不連線 SMTP），便於測試或客製化郵件內容
        /// </summary>
        public MimeMessage BuildMessage(string to, string subject, string body, string cc = null, string bcc = null, string[] attchments = null)
        {
            MimeMessage message = new MimeMessage
            {
                Subject = subject ?? string.Empty
            };

            string fromAddr = !string.IsNullOrWhiteSpace(From) ? From : MAIL_ACT;
            if (!string.IsNullOrWhiteSpace(fromAddr))
            {
                message.From.AddRange(InternetAddressList.Parse(fromAddr));
            }
            if (!string.IsNullOrWhiteSpace(to))
            {
                message.To.AddRange(InternetAddressList.Parse(to));
            }
            if (!string.IsNullOrWhiteSpace(cc))
            {
                message.Cc.AddRange(InternetAddressList.Parse(cc));
            }
            if (!string.IsNullOrWhiteSpace(bcc))
            {
                message.Bcc.AddRange(InternetAddressList.Parse(bcc));
            }

            Multipart multipart = new Multipart("mixed")
            {
                new TextPart(TextFormat.Html) { Text = body ?? string.Empty }
            };

            if (attchments != null)
            {
                foreach (string path in attchments)
                {
                    AddAttachments(path);
                }
            }

            foreach (MimePart part in AttachmentsList)
            {
                multipart.Add(part);
            }

            message.Body = multipart;
            return message;
        }

        /// <summary>
        /// 新增郵件附加檔案，回傳檔案的 Content-Id
        /// </summary>
        /// <param name="path">檔案實體路徑，如果檔案不存在則回傳 null</param>
        /// <returns>檔案的 Content-Id</returns>
        public string AddAttachments(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return null;

            string mimeType = MimeTypes.GetMimeType(path);
            FileStream stream = File.OpenRead(path);
            _ownedStreams.Add(stream);

            MimePart attach = new MimePart(mimeType)
            {
                Content = new MimeContent(stream),
                ContentDisposition = new ContentDisposition(ContentDisposition.Attachment),
                ContentTransferEncoding = ContentEncoding.Base64,
                FileName = Path.GetFileName(path),
                ContentId = MimeUtils.GenerateMessageId()
            };

            AttachmentsList.Add(attach);
            return attach.ContentId;
        }

        private async Task<bool> SendWithRetryAsync(CancellationToken cancellationToken)
        {
            for (int attempt = 1; attempt <= maxAttempts; attempt++)
            {
                try
                {
                    await smtp.SendAsync(mail, cancellationToken).ConfigureAwait(false);
                    return true;
                }
                catch (Exception e)
                {
                    ErrMsg = e.ToString();
                    log.Write($"SMTP Send Fail (attempt {attempt}/{maxAttempts}), MAIL_HOST={MAIL_HOST}, MAIL_PORT={MAIL_PORT}, SecureSocketOption={SecureSocketOption}, MAIL_ACT={MAIL_ACT}");
                    log.Write(e.ToString());
                }
            }
            return false;
        }

        private void DisposeOwnedStreams()
        {
            foreach (Stream s in _ownedStreams)
            {
                try { s.Dispose(); } catch { }
            }
            _ownedStreams.Clear();
            AttachmentsList.Clear();
        }

        /// <summary>釋放開啟的附件檔案串流與資源</summary>
        public void Dispose()
        {
            DisposeOwnedStreams();
            try { smtp?.Dispose(); } catch { }
            smtp = null;
            GC.SuppressFinalize(this);
        }
    }
}
