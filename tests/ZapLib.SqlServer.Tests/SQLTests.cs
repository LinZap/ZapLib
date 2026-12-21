using Microsoft.Data.SqlClient;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Threading.Tasks;
using ZapLib.Utility;

namespace ZapLib.SqlServer.Tests
{
    [TestClass]
    public class SQLTests
    {
        private class TypedParamModel
        {
            public int id { get; set; }

            [SQLType(SqlDbType.NVarChar, 50)]
            public string name { get; set; }

            public ExpParam tags { get; set; }
        }

        [TestInitialize]
        public void Setup()
        {
            Config.Reset();
        }

        [TestCleanup]
        public void Cleanup()
        {
            Config.Reset();
        }

        [TestMethod]
        public void BuildConnectionStringHandlesTimeoutAlwaysOnAndConnectionStringDefaults()
        {
            string csNoTimeout = "Data Source=localhost;Initial Catalog=Demo;User ID=demo;Password=demo";
            string csWithTimeout = "Data Source=localhost;Initial Catalog=Demo;User ID=demo;Password=demo;Connect Timeout=999;Encrypt=True;TrustServerCertificate=True";

            using (SQL db1 = new SQL(csNoTimeout))
            {
                Assert.AreEqual(30, db1.Timeout);
                Assert.IsFalse(db1.Encrypt);
                db1.SQLReadOnly = true;
                // EnableDBAlwaysOn is false by default -> forced ReadWrite
                string built = db1.BuildConnectionString();
                StringAssert.Contains(built, "ReadWrite");
            }

            using (SQL db2 = new SQL(csWithTimeout))
            {
                Assert.AreEqual(999, db2.Timeout);
                Assert.IsTrue(db2.Encrypt);
                Assert.IsTrue(db2.TrustServerCertificate);

                db2.Timeout = 120;
                db2.EnableDBAlwaysOn = true;
                db2.SQLReadOnly = true;
                string built = db2.BuildConnectionString();
                StringAssert.Contains(built, "120");
                StringAssert.Contains(built, "ReadOnly");
            }
        }

        [TestMethod]
        public void SQLDBReplaceSupportsBothFlatAndHierarchicalAppSettingsConfig()
        {
            (bool shouldChange, string sql)[] testCases =
            {
                (false, "Update KBH522.dbo.Aud_Answer Set fa_sid"),
                (false, "Update [AKBH52].dbo.Aud_Answer Set fa_sid"),
                (false, "Update AKBH52.dbo.Aud_Answer Set fa_sid"),
                (false, "select* from KbH522.[DbO].Aud_Answer,\n            AKbH52.[DbO].Aud_Answer"),
                (true, "Update [KBH52].dbo.Aud_Answer Set fa_sid"),
                (true, "Update kbh52.[dbo].Aud_Answer Set fa_sid"),
                (true, "Update KbH52.DBO.Aud_Answer Set fa_sid"),
                (true, "Update [KbH52   ].[DbO].Aud_Answer Set fa_sid"),
                (true, "select * from [KbH52].[DbO].Aud_Answer c,[KbH52].[DbO].Aud_Answer d"),
                (true, "Update KBH52 . dbo.Aud_Answer Set fa_sid"),
                (true, "Update[KBH52].dbo.Aud_Answer Set fa_sid"),
                (true, "Update kbh52.  [dbo].Aud_Answer Set fa_sid"),
                (true, "Update kbh52.\t[dbo].Aud_Answer Set fa_sid"),
                (true, "Update kbh52.\n\n            [dbo].Aud_Answer Set fa_sid")
            };

            // 1. Hierarchical modern appsettings.json style
            Config.UseInMemory(new Dictionary<string, string>
            {
                { "ZapLib:SQLDBReplace:Enabled", "true" },
                { "ZapLib:SQLDBReplace:Rules:KBH52", "KBH52_Replaced" }
            });

            using (SQL db = new SQL())
            {
                foreach ((bool expectedDiff, string q) in testCases)
                {
                    string replaced = db.SQLDBReplace(q);
                    Assert.AreEqual(expectedDiff, replaced != q, $"Hierarchical mode failed for: {q}");
                    if (expectedDiff) StringAssert.Contains(replaced, "KBH52_Replaced.dbo");
                }
            }

            // 2. Flat legacy-compatible style
            Config.UseInMemory(new Dictionary<string, string>
            {
                { "SQLDBReplace", "true" },
                { "SQLDBReplace:KBH52", "KBH52_Flat" }
            });

            using (SQL dbFlat = new SQL())
            {
                string replaced = dbFlat.SQLDBReplace("SELECT * FROM [KBH52].dbo.Items");
                StringAssert.Contains(replaced, "KBH52_Flat.dbo");
            }
        }

        [TestMethod]
        public void SetParaInputMatchesWholeParameterNamesAndSupportsDictionaries()
        {
            using (SqlCommand cmd = new SqlCommand("SELECT * FROM Items WHERE id_list = @id_list AND name = @NAME AND tag IN (@tags)"))
            {
                TypedParamModel model = new TypedParamModel
                {
                    id = 999, // Should NOT match @id_list!
                    name = "Zap",
                    tags = new ExpParam(new[] { "a", "b" })
                };

                SQL.SetParaInput(cmd, model);

                Assert.IsFalse(cmd.Parameters.Contains("@id"), "Parameter @id must not match @id_list");
                Assert.IsTrue(cmd.Parameters.Contains("@name"));
                Assert.AreEqual(SqlDbType.NVarChar, cmd.Parameters["@name"].SqlDbType);
                Assert.AreEqual(50, cmd.Parameters["@name"].Size);
                Assert.IsTrue(cmd.Parameters.Contains("@tags0"));
                Assert.IsTrue(cmd.Parameters.Contains("@tags1"));
            }

            using (SqlCommand dictCmd = new SqlCommand("SELECT * FROM Users WHERE code = @code"))
            {
                Dictionary<string, object> dict = new Dictionary<string, object>
                {
                    { "code", "A01" },
                    { "unused", "skip" }
                };

                SQL.SetParaInput(dictCmd, dict);
                Assert.AreEqual(1, dictCmd.Parameters.Count);
                Assert.AreEqual("A01", dictCmd.Parameters["@code"].Value);
            }
        }

        [TestMethod]
        public void QuickExecuteNoWaitAndQuickExecNoWaitReturnImmediatelyWithoutOpeningCurrentConnection()
        {
            using (SQL db = new SQL("Data Source=invalid-host-v3;Initial Catalog=invalid-db;User ID=x;Password=x;Connect Timeout=1"))
            {
                db.Timeout = 1;

                Stopwatch sw = Stopwatch.StartNew();
                db.QuickExecuteNoWait("SELECT @Value", new { Value = 1 });
                db.QuickExecNoWait("sp_LongRunningJob", new { JobId = 123 });
                sw.Stop();

                Assert.IsNull(db.GetConnection());
                Assert.IsFalse(db.IsConn);
                Assert.IsTrue(sw.ElapsedMilliseconds < 500, "NoWait methods should return immediately.");
            }
        }

        [TestMethod]
        public void CredentialConstructorEscapesSemicolonPasswordAgainstConnectionStringInjection()
        {
            string trickyPassword = "P@ss;Integrated Security=true;word";
            using (SQL db = new SQL("localhost", "AppDb", "appuser", trickyPassword))
            {
                string built = db.BuildConnectionString();
                SqlConnectionStringBuilder parsed = new SqlConnectionStringBuilder(built);
                Assert.AreEqual(trickyPassword, parsed.Password);
                Assert.IsFalse(parsed.IntegratedSecurity, "Injected connection string attribute must not take effect.");
            }
        }

        [TestMethod]
        public async Task DisposeAndDisposeAsyncAreSafeWithoutActiveConnection()
        {
            SQL db1 = new SQL("Data Source=localhost;Initial Catalog=Demo;User ID=demo;Password=demo");
            db1.Dispose();
            Assert.IsFalse(db1.IsConn);
            Assert.IsNull(db1.GetConnection());

            await using (SQL db2 = new SQL("Data Source=localhost;Initial Catalog=Demo;User ID=demo;Password=demo"))
            {
                Assert.IsFalse(db2.IsConn);
            }
        }
    }
}
