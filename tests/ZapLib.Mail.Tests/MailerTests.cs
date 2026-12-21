using MailKit.Security;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MimeKit;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ZapLib.Utility;

namespace ZapLib.Mail.Tests
{
    [TestClass]
    public class MailerTests
    {
        private string _tempDir;

        [TestInitialize]
        public void Setup()
        {
            Config.Reset();
            _tempDir = Path.Combine(Path.GetTempPath(), "ZapLibMailTest_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
        }

        [TestCleanup]
        public void Cleanup()
        {
            Config.Reset();
            try { if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, true); } catch { }
        }

        [TestMethod]
        public void ConstructorSelectsAppropriateSecureSocketOptionForPort465And587()
        {
            using (Mailer startTls = new Mailer("smtp.example.com", "user@example.com", "pwd", 587, true))
            {
                Assert.AreEqual(SecureSocketOptions.StartTls, startTls.SecureSocketOption);
            }

            using (Mailer implicitSsl = new Mailer("smtp.example.com", "user@example.com", "pwd", 465, true))
            {
                Assert.AreEqual(SecureSocketOptions.SslOnConnect, implicitSsl.SecureSocketOption);
            }

            using (Mailer noSsl = new Mailer("smtp.example.com", "user@example.com", "pwd", 25, false))
            {
                Assert.AreEqual(SecureSocketOptions.Auto, noSsl.SecureSocketOption);
            }
        }

        [TestMethod]
        public void BuildMessageIncludesRecipientsAttachmentsAndDisposesStreamsCleanly()
        {
            string attachmentPath = Path.Combine(_tempDir, "report.txt");
            File.WriteAllText(attachmentPath, "hello attachment");

            using (Mailer mailer = new Mailer("smtp.example.com", "sender@example.com", "secret"))
            {
                Assert.IsNull(mailer.AddAttachments(Path.Combine(_tempDir, "missing.txt")));

                MimeMessage msg = mailer.BuildMessage(
                    to: "a@example.com,b@example.com",
                    subject: "ZapLib v3 Report",
                    body: "<h1>OK</h1>",
                    cc: "cc@example.com",
                    bcc: "bcc@example.com",
                    attchments: new[] { attachmentPath });

                Assert.AreEqual("ZapLib v3 Report", msg.Subject);
                Assert.AreEqual(1, msg.From.Count);
                Assert.AreEqual(2, msg.To.Count);
                Assert.AreEqual(1, msg.Cc.Count);
                Assert.AreEqual(1, msg.Bcc.Count);

                Multipart multi = msg.Body as Multipart;
                Assert.IsNotNull(multi);
                Assert.AreEqual(2, multi.Count);
                MimePart attachPart = multi[1] as MimePart;
                Assert.IsNotNull(attachPart);
                Assert.AreEqual("report.txt", attachPart.FileName);
                Assert.AreEqual("text/plain", attachPart.ContentType.MimeType);
            }

            // Stream must be disposed so the file can be deleted immediately
            File.Delete(attachmentPath);
            Assert.IsFalse(File.Exists(attachmentPath));
        }

        [TestMethod]
        public async Task SendAsyncFailsFastOnEmptyHostAndNeverLogsPlaintextPassword()
        {
            Config.UseInMemory(new Dictionary<string, string>
            {
                { "ZapLib:MyLog", _tempDir }
            });

            using (Mailer emptyHost = new Mailer("", "sender@example.com", "pwd"))
            {
                Assert.IsFalse(await emptyHost.SendAsync("to@example.com", "s", "b"));
                Assert.AreEqual("MAIL_HOST is Empty", emptyHost.ErrMsg);
            }

            const string secretPassword = "SuperSecretSmtpPassword_NeverLogThis!";
            using (Mailer badServer = new Mailer("127.0.0.1", "sender@example.com", secretPassword, MAIL_PORT: 1, MAIL_SSL: false))
            {
                bool sent = await badServer.SendAsync("to@example.com", "subj", "body");
                Assert.IsFalse(sent);
                Assert.IsFalse(string.IsNullOrEmpty(badServer.ErrMsg));
            }

            string[] logFiles = Directory.GetFiles(_tempDir, "*.txt");
            Assert.IsTrue(logFiles.Length > 0);
            string logContent = string.Join("\n", logFiles.Select(File.ReadAllText));
            StringAssert.Contains(logContent, "SMTP Connect Fail");
            Assert.IsFalse(logContent.Contains(secretPassword), "SMTP password must never be written to log files.");
        }
    }
}
