using Microsoft.Extensions.Configuration;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.IO;
using ZapLib.Utility;

namespace ZapLib.Tests
{
    [TestClass]
    public class ConfigTests
    {
        [TestCleanup]
        public void Cleanup()
        {
            Config.Reset();
        }

        [TestMethod]
        public void GetSupportsTopLevelHierarchicalAndZapLibSectionFallback()
        {
            Config.UseInMemory(new Dictionary<string, string>
            {
                { "Drive:Prefix", "/drive" },
                { "ZapLib:SilentMode", "true" },
                { "ZapLib:RetryCount", "5" },
                { "ConnectionStrings:DefaultConn", "Server=localhost;Database=Demo;" }
            });

            Assert.AreEqual("/drive", Config.Get("Drive:Prefix"));
            Assert.AreEqual("true", Config.Get("SilentMode"));
            Assert.AreEqual("true", Config.Get("ZapLib:SilentMode"));
            Assert.AreEqual(5, Config.Get<int>("RetryCount"));
            Assert.AreEqual(99, Config.Get<int>("MissingInt", 99));
            Assert.AreEqual("fallback", Config.Get("MissingKey", "fallback"));
            Assert.IsNull(Config.Get("MissingKey"));
            Assert.AreEqual("Server=localhost;Database=Demo;", Config.GetConnectionString("DefaultConn"));
        }

        [TestMethod]
        public void TopLevelKeyTakesPrecedenceOverZapLibSection()
        {
            Config.UseInMemory(new Dictionary<string, string>
            {
                { "Storage", "/top-level" },
                { "ZapLib:Storage", "/section-level" }
            });

            Assert.AreEqual("/top-level", Config.Get("Storage"));
            Assert.AreEqual("/section-level", Config.Get("ZapLib:Storage"));
        }

        [TestMethod]
        public void GetAllReturnsFlattenedKeyValues()
        {
            Config.UseInMemory(new Dictionary<string, string>
            {
                { "A:B", "1" },
                { "C", "2" }
            });

            Dictionary<string, string> all = Config.GetAll();
            Assert.AreEqual("1", all["A:B"]);
            Assert.AreEqual("2", all["C"]);
        }

        [TestMethod]
        public void UseConfigurationAndReloadReadsUpdatedJsonFile()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "ZapLibConfigTest_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            string jsonPath = Path.Combine(tempDir, "appsettings.json");

            try
            {
                File.WriteAllText(jsonPath, @"{ ""ZapLib"": { ""MyLog"": ""/logs/v1"" }, ""ConnectionStrings"": { ""Main"": ""Server=a;"" } }");

                IConfigurationRoot root = new ConfigurationBuilder()
                    .SetBasePath(tempDir)
                    .AddJsonFile("appsettings.json", optional: false, reloadOnChange: false)
                    .Build();

                Config.UseConfiguration(root);
                Assert.AreEqual("/logs/v1", Config.Get("MyLog"));
                Assert.AreEqual("Server=a;", Config.GetConnectionString("Main"));

                File.WriteAllText(jsonPath, @"{ ""ZapLib"": { ""MyLog"": ""/logs/v2"" } }");
                Config.Reload();

                Assert.AreEqual("/logs/v2", Config.Get("MyLog"));
            }
            finally
            {
                try { Directory.Delete(tempDir, true); } catch { }
            }
        }
    }
}
