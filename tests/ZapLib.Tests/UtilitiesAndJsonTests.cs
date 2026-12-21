using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using ZapLib.Json;
using ZapLib.Utility;

namespace ZapLib.Tests
{
    [TestClass]
    public class UtilitiesAndJsonTests
    {
        private class SampleQueryModel
        {
            public string Name { get; set; }
            public int Age { get; set; }
        }

        private class MirrorSample
        {
            public string Title { get; set; }
            public int Score { get; set; }
        }

        [TestMethod]
        public void JsonReaderParsesNestedObjectsAndLargeArraysWithoutStackOverflow()
        {
            JsonReader reader = new JsonReader();
            IJsonTuple root = reader.Parse(@"{""user"":{""name"":""Zap"",""scores"":[10,20,30]},""empty"":null}");

            Assert.AreEqual("Zap", root["user"]["name"].Value<string>());
            Assert.AreEqual(20, root["user"]["scores"][1].Value<int>());
            Assert.AreEqual("default", root["empty"].Value("default"));
            Assert.AreEqual(-1, root["missing"]["deep"][0].Value<int>(-1));
            Assert.AreEqual("fallback", root[(string)null].Value("fallback"));

            // 3,000-element array verifies iterative parsing does not blow the call stack
            StringBuilder sb = new StringBuilder("[");
            for (int i = 0; i < 3000; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(i);
            }
            sb.Append(']');

            IJsonTuple largeArray = reader.Parse(sb.ToString());
            Assert.AreEqual(2999, largeArray[2999].Value<int>());
        }

        [TestMethod]
        public void JXPathExtractsDeepValuesAndHandlesInvalidJsonSafely()
        {
            string json = @"{ ""a"": { ""items"": [ { ""id"": 101 }, { ""id"": 202 } ] } }";
            Assert.AreEqual(202, Cast.To<int>(JXPath.GetValue(json, "a/items[1]/id")));
            Assert.IsNull(JXPath.GetValue(json, "a/items[9]/id"));
            Assert.IsNull(JXPath.GetValue("{invalid-json", "a/b"));
        }

        [TestMethod]
        public void QueryStringRoundTripsValuesWithEncoding()
        {
            string qs = QueryString.Parse(new { Name = "Zap Lin", Age = 30 });
            StringAssert.Contains(qs, "Name=Zap%20Lin");
            StringAssert.Contains(qs, "Age=30");

            SampleQueryModel model = QueryString.Objectify<SampleQueryModel>(qs);
            Assert.AreEqual("Zap Lin", model.Name);
            Assert.AreEqual(30, model.Age);
        }

        [TestMethod]
        public void DynamicObjectBuildsRuntimeClassOnNet8()
        {
            DynamicObject dyn = new DynamicObject("RuntimePerson");
            dyn.CreateProperty("Name", typeof(string), "Zap");
            dyn.CreateProperty("Age", typeof(int), 28);

            object instance = dyn.CreateObject();
            Assert.IsNotNull(instance);
            Assert.AreEqual("Zap", dyn.CoreType.GetProperty("Name").GetValue(instance));
            Assert.AreEqual(28, dyn.CoreType.GetProperty("Age").GetValue(instance));

            dyn.SetProperty("Age", 29);
            Assert.AreEqual(29, dyn.CoreType.GetProperty("Age").GetValue(instance));
        }

        [TestMethod]
        public void MirrorAndClassMirrorWorkCorrectly()
        {
            MirrorSample target = new MirrorSample { Title = "Old", Score = 1 };
            Mirror.Assign(ref target, new { Title = "New", Score = "99" });
            Assert.AreEqual("New", target.Title);
            Assert.AreEqual(99, target.Score);

            ClassMirror cm = new ClassMirror(typeof(MirrorSample));
            Assert.IsNotNull(cm.Instance);
            Assert.IsNull(cm.ErrMsg);
        }

        [TestMethod]
        public void RegExpMatchesAllGroups()
        {
            RegExp rx = new RegExp(@"id=(\d+)");
            string[] result = rx.Exec("id=12 and id=34");
            CollectionAssert.AreEqual(new[] { "id=12", "12", "id=34", "34" }, result);
        }

        [TestMethod]
        public void ZipHelperHandlesNullFolderNameAndCreatesValidZipArchive()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "ZapLibZipTest_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            string srcFile = Path.Combine(tempDir, "hello.txt");
            File.WriteAllText(srcFile, "zip content v3");

            try
            {
                // Passing null foldername previously caused NullReferenceException
                ZipHelper helper = new ZipHelper(null, tempDir);
                helper.AddFile("sub/dir", srcFile, "renamed.txt");
                Assert.IsTrue(helper.Zip());
                Assert.IsTrue(File.Exists(helper.ZipDist));
                Assert.IsFalse(Directory.Exists(helper.Folder.FullName));

                using (ZipArchive archive = ZipFile.OpenRead(helper.ZipDist))
                {
                    Assert.IsTrue(archive.Entries.Any(e => e.FullName.EndsWith("sub/dir/renamed.txt") || e.FullName.EndsWith("sub\\dir\\renamed.txt")));
                }
            }
            finally
            {
                try { Directory.Delete(tempDir, true); } catch { }
            }
        }

        [TestMethod]
        public void DllLoaderLoadsValidAssemblyAndReturnsNullForMissingFile()
        {
            Assert.IsNull(DllLoader.Load(Path.Combine(Path.GetTempPath(), "nonexistent_" + Guid.NewGuid() + ".dll")));
            Assembly loaded = DllLoader.Load(typeof(RegExp).Assembly.Location);
            Assert.IsNotNull(loaded);
        }
    }
}
