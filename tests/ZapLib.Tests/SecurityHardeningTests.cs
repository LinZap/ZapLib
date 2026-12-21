using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.IO;
using ZapLib.Utility;

namespace ZapLib.Tests
{
    [TestClass]
    public class SecurityHardeningTests
    {
        [TestMethod]
        public void LogSanitizerMasksSensitivePropertiesAndDictionaryKeys()
        {
            string objectJson = LogSanitizer.SerializeSafe(new
            {
                UserName = "alice",
                Password = "PlainPassword123!",
                ApiKey = "sk-live-secret",
                Nested = new { RefreshToken = "tok-999", Display = "ok" }
            });

            StringAssert.Contains(objectJson, "alice");
            StringAssert.Contains(objectJson, "***");
            Assert.IsFalse(objectJson.Contains("PlainPassword123!", StringComparison.Ordinal));
            Assert.IsFalse(objectJson.Contains("sk-live-secret", StringComparison.Ordinal));
            Assert.IsFalse(objectJson.Contains("tok-999", StringComparison.Ordinal));

            Dictionary<string, object> dict = new Dictionary<string, object>
            {
                ["account"] = "bob",
                ["db_pwd"] = "SecretPwd!",
                ["secretKey"] = "TopSecret"
            };
            string dictJson = LogSanitizer.SerializeSafe(dict);
            StringAssert.Contains(dictJson, "bob");
            Assert.IsFalse(dictJson.Contains("SecretPwd!", StringComparison.Ordinal));
            Assert.IsFalse(dictJson.Contains("TopSecret", StringComparison.Ordinal));
        }

        [TestMethod]
        public void MyLogBlocksPathTraversalAttempts()
        {
            string baseDir = Path.Combine(Path.GetTempPath(), "ZapLibSecLog_" + Guid.NewGuid().ToString("N"));
            string childDir = Path.Combine(baseDir, "logs");
            Directory.CreateDirectory(childDir);

            try
            {
                foreach (string badName in new[] { "..\\escaped.txt", "../escaped.txt" })
                {
                    MyLog traversal = new MyLog(badName) { Path = childDir };
                    traversal.Write("should not escape");

                    Assert.IsNull(traversal.LastWritePath);
                    Assert.IsFalse(File.Exists(Path.Combine(baseDir, "escaped.txt")));
                }
            }
            finally
            {
                try { Directory.Delete(baseDir, true); } catch { }
            }
        }

        [TestMethod]
        public void ZipHelperNeutralizesPathTraversalInFolderAndFileName()
        {
            string baseDir = Path.Combine(Path.GetTempPath(), "ZapLibSecZip_" + Guid.NewGuid().ToString("N"));
            string rootDir = Path.Combine(baseDir, "root");
            Directory.CreateDirectory(rootDir);
            string srcFile = Path.Combine(baseDir, "data.txt");
            File.WriteAllText(srcFile, "safe payload");

            try
            {
                ZipHelper helper = new ZipHelper("../../outside", rootDir);
                string rootFull = Path.GetFullPath(rootDir);
                StringAssert.StartsWith(Path.GetFullPath(helper.Folder.FullName), rootFull);

                helper.AddFile("../../sub", srcFile, "../../evil.txt");
                Assert.IsTrue(helper.Zip());
                StringAssert.StartsWith(Path.GetFullPath(helper.ZipDist), rootFull);
                Assert.IsFalse(File.Exists(Path.Combine(baseDir, "evil.txt")));
            }
            finally
            {
                try { Directory.Delete(baseDir, true); } catch { }
            }
        }

        [TestMethod]
        public void RegExpSupportsExplicitMatchTimeoutOverload()
        {
            RegExp rx = new RegExp(@"(\d+)", System.Text.RegularExpressions.RegexOptions.None, TimeSpan.FromMilliseconds(500));
            CollectionAssert.AreEqual(new[] { "123", "123" }, rx.Exec("abc 123 def"));
        }
    }
}
