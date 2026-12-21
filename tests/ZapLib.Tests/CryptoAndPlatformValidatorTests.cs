using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using ZapLib.Security;
using ZapLib.Utility;

namespace ZapLib.Tests
{
    [TestClass]
    public class CryptoAndPlatformValidatorTests
    {
        [TestInitialize]
        public void Setup()
        {
            Const.Reset();
            Config.Reset();
        }

        [TestCleanup]
        public void Cleanup()
        {
            Const.Reset();
            Config.Reset();
        }

        [TestMethod]
        public void EncryptionThrowsWhenNoKeyIsConfigured()
        {
            Assert.IsNull(Const.Key);
            Assert.IsNull(Const.GodKey);

            Crypto crypto = new Crypto(Encoding.UTF8);
            Assert.ThrowsException<CryptographicException>(() => crypto.AESEncryption("secret"));
        }

        [TestMethod]
        public void AESEncryptionRoundTripAndRandomIV()
        {
            Const.Key = "UnitTestSecretKey_2026!";

            Crypto c1 = new Crypto(Encoding.UTF8);
            Crypto c2 = new Crypto(Encoding.UTF8);

            string plain = "你好我是 ZapLib v3";
            string cipher1 = c1.AESEncryption(plain);
            string cipher2 = c2.AESEncryption(plain);

            Assert.AreNotEqual(c1.IV, c2.IV);
            Assert.AreNotEqual(cipher1, cipher2);
            Assert.AreEqual(plain, c1.AESDecryption(cipher1, c1.IV));
            Assert.AreEqual(plain, c2.AESDecryption(cipher2, c2.IV));
        }

        [TestMethod]
        public void ExplicitKeyWorksWithoutGlobalConstKey()
        {
            Crypto crypto = new Crypto("ExplicitPerServiceKey!", Encoding.UTF8);
            string cipher = crypto.AESEncryption("hello world");
            Assert.AreEqual("hello world", crypto.AESDecryption(cipher, crypto.IV));

            Crypto wrongKeyCrypto = new Crypto("WrongKey!", Encoding.UTF8);
            Assert.ThrowsException<CryptographicException>(() => wrongKeyCrypto.AESDecryption(cipher, crypto.IV));
        }

        [TestMethod]
        public void AESDecryptionRejectsTamperedPayload()
        {
            Const.Key = "UnitTestSecretKey_2026!";
            Crypto c = new Crypto(Encoding.UTF8);
            string cipher = c.AESEncryption("safe message");
            byte[] payload = Convert.FromBase64String(cipher);
            payload[0] ^= 1;
            string tampered = Convert.ToBase64String(payload);

            Assert.ThrowsException<CryptographicException>(() => c.AESDecryption(tampered, c.IV));
        }

        [TestMethod]
        public void ConstKeyCanBeLoadedFromConfig()
        {
            Config.UseInMemory(new Dictionary<string, string>
            {
                { "ZapLib:PlatformKey", "ConfigKey_123456" }
            });

            Assert.AreEqual("ConfigKey_123456", Const.Key);
            Crypto c = new Crypto(Encoding.UTF8);
            string cipher = c.AESEncryption("from-config");
            Assert.AreEqual("from-config", c.AESDecryption(cipher, c.IV));
        }

        [TestMethod]
        public void Md5MatchesDotNetSystemMd5()
        {
            Crypto c = new Crypto(Encoding.UTF8);
            string[] inputs = { "", "Tom", "ZapLib v3 on .NET 8 繁體中文測試" };
            foreach (string input in inputs)
            {
                string actual = c.Md5(input);
                string expected = Convert.ToBase64String(System.Security.Cryptography.MD5.HashData(Encoding.UTF8.GetBytes(input)));
                Assert.AreEqual(expected, actual);
            }
        }

        [TestMethod]
        public void RandomStringGeneratesExpectedLengthAndHandlesNonPositive()
        {
            Crypto c = new Crypto();
            Assert.AreEqual(string.Empty, c.RandomString(0));
            Assert.AreEqual(string.Empty, c.RandomString(-5));

            string s1 = c.RandomString(32);
            string s2 = c.RandomString(32);
            Assert.AreEqual(32, s1.Length);
            Assert.AreNotEqual(s1, s2);
        }

        [TestMethod]
        public void PlatformValidatorValidatesSignatureTamperingAndGodKey()
        {
            Const.Key = "S2S_Test_Key_999";
            string content = JsonConvert.SerializeObject(new { name = "Zap" });
            Dictionary<string, string> headers = PlatformValidator.CreateHeaders(content);

            Assert.IsTrue(PlatformValidator.IsValid(
                content,
                headers[PlatformValidator.IvHeader],
                headers[PlatformValidator.AuthorizationHeader],
                headers[PlatformValidator.SignatureHeader]));

            // 竄改內容應失敗
            string tampered = JsonConvert.SerializeObject(new { name = "Mallory" });
            Assert.IsFalse(PlatformValidator.IsValid(
                tampered,
                headers[PlatformValidator.IvHeader],
                headers[PlatformValidator.AuthorizationHeader],
                headers[PlatformValidator.SignatureHeader]));

            // 未設定 GodKey 時任意字串不得放行
            Assert.IsFalse(PlatformValidator.IsValid(tampered, "", "any-token", ""));

            // 顯式設定 GodKey 後可放行
            Const.GodKey = "EmergencyBypassKey!";
            Assert.IsTrue(PlatformValidator.IsValid(tampered, "", "EmergencyBypassKey!", ""));
            Assert.IsFalse(PlatformValidator.IsValid(tampered, "", "WrongBypassKey!", ""));
        }
    }
}
