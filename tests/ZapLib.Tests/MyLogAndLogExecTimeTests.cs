using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using ZapLib.Model;
using ZapLib.Utility;

namespace ZapLib.Tests
{
    [TestClass]
    public class MyLogAndLogExecTimeTests
    {
        private string _tempDir;

        [TestInitialize]
        public void Setup()
        {
            Config.Reset();
            _tempDir = Path.Combine(Path.GetTempPath(), "ZapLibLogTest_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
        }

        [TestCleanup]
        public void Cleanup()
        {
            Config.Reset();
            try { if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, true); } catch { }
        }

        [TestMethod]
        public void WriteCreatesLogFileAndRespectsSilentMode()
        {
            MyLog log = new MyLog("app.log") { Path = _tempDir };
            log.Write("hello v3");

            Assert.AreEqual(Path.Combine(_tempDir, "app.log"), log.LastWritePath);
            StringAssert.Contains(File.ReadAllText(log.LastWritePath), "hello v3");

            MyLog silentLog = new MyLog("silent.log") { Path = _tempDir, SilentMode = "true" };
            Assert.IsTrue(silentLog.IsSilent);
            silentLog.Write("should not be written");
            Assert.IsNull(silentLog.LastWritePath);
            Assert.IsFalse(File.Exists(Path.Combine(_tempDir, "silent.log")));
        }

        [TestMethod]
        public void ForceLogWritesSingleFallbackFileWhenOriginalFileLocked()
        {
            Config.UseInMemory(new Dictionary<string, string> { { "ForceLog", "true" } });

            string name = "system-error.log";
            string originalPath = Path.Combine(_tempDir, name);
            string forcePath = Path.Combine(_tempDir, "system-error.force.log");
            File.WriteAllText(originalPath, "locked");

            using (FileStream stream = new FileStream(originalPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                MyLog log = new MyLog(name) { Path = _tempDir };
                log.Write("first force message");
                log.Write("second force message");

                Assert.AreEqual(forcePath, log.LastWritePath);
                Assert.IsTrue(File.Exists(forcePath));

                string forceContent = File.ReadAllText(forcePath);
                StringAssert.Contains(forceContent, "[ForceLog]");
                StringAssert.Contains(forceContent, "OriginalPath: " + originalPath);
                StringAssert.Contains(forceContent, "first force message");
                StringAssert.Contains(forceContent, "second force message");
                Assert.AreEqual(0, Directory.GetFiles(_tempDir, "system-error.log-*").Length);
            }
        }

        [TestMethod]
        public void ForceLogDisabledDoesNotCreateFallbackFile()
        {
            Config.UseInMemory(new Dictionary<string, string>());

            string name = "system-error.log";
            string originalPath = Path.Combine(_tempDir, name);
            string forcePath = Path.Combine(_tempDir, "system-error.force.log");
            File.WriteAllText(originalPath, "locked");

            using (FileStream stream = new FileStream(originalPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                MyLog log = new MyLog(name) { Path = _tempDir };
                log.Write("no force message");

                Assert.IsNull(log.LastWritePath);
                Assert.IsFalse(File.Exists(forcePath));
            }
        }

        [TestMethod]
        public void ReadCalculatesExactCeilingMaxPageAndReadsPagesFromEnd()
        {
            string filePath = Path.Combine(_tempDir, "paged.log");
            // 25 bytes (UTF-8 without BOM), PageSize = 10 => MaxPage should be Ceiling(25/10.0) = 3
            File.WriteAllText(filePath, "0123456789abcdefghij12345", new UTF8Encoding(false));

            MyLog log = new MyLog("paged.log") { Path = _tempDir, PageSize = 10 };

            ModelLog p1 = log.Read(1);
            Assert.IsTrue(p1.Result);
            Assert.AreEqual(3, p1.MaxPage);
            Assert.AreEqual("fghij12345", p1.Data);

            ModelLog p2 = log.Read(2);
            Assert.IsTrue(p2.Result);
            Assert.AreEqual("56789abcde", p2.Data);

            ModelLog p3 = log.Read(3);
            Assert.IsTrue(p3.Result);
            Assert.AreEqual("01234", p3.Data);

            ModelLog p4 = log.Read(4);
            Assert.IsFalse(p4.Result);
            Assert.IsNotNull(p4.ErrMsg);
        }

        [TestMethod]
        public void ReadMissingFileReturnsGracefulError()
        {
            MyLog log = new MyLog("does-not-exist.log") { Path = _tempDir };
            ModelLog res = log.Read(1);
            Assert.IsFalse(res.Result);
            Assert.AreEqual("Can not find log file", res.ErrMsg);
        }

        [TestMethod]
        public void LogExecTimeSupportsUsingAndLogsOnlyOnceWhenEnabled()
        {
            Config.UseInMemory(new Dictionary<string, string>
            {
                { "ZapLib:LogExecTime", "true" },
                { "ZapLib:MyLog", _tempDir }
            });

            using (LogExecTime timer = new LogExecTime("SampleOp"))
            {
                // Auto log on dispose
            }

            string todayFile = Path.Combine(_tempDir, DateTime.Now.ToString("yyyyMMdd") + ".txt");
            Assert.IsTrue(File.Exists(todayFile));
            string content = File.ReadAllText(todayFile);
            StringAssert.Contains(content, "[Log Exec Time] SampleOp");

            // Manual Log() followed by Dispose() should not write twice
            int beforeCount = content.Split("[Log Exec Time] SampleOp").Length - 1;
            using (LogExecTime timer2 = new LogExecTime("ManualOnce"))
            {
                timer2.Log();
            }
            string contentAfter = File.ReadAllText(todayFile);
            Assert.AreEqual(1, contentAfter.Split("[Log Exec Time] ManualOnce").Length - 1);
            Assert.AreEqual(1, beforeCount);
        }
    }
}
