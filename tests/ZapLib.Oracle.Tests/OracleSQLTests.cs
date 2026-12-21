using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;
using System.Threading.Tasks;
using ZapLib.Utility;

namespace ZapLib.Oracle.Tests
{
    [TestClass]
    public class OracleSQLTests
    {
        [TestCleanup]
        public void Cleanup()
        {
            Config.Reset();
        }

        [TestMethod]
        public void ConvertParamPrefixConvertsParametersAndPreservesQuotedStringsAndEmails()
        {
            string sql = "SELECT * FROM HR_VIEW WHERE EMPN = @empn AND EMAIL = 'admin@example.com' AND NOTE = 'it''s @literal' AND DEPT = @dept_id";
            string converted = OracleSQL.ConvertParamPrefix(sql);

            Assert.AreEqual(
                "SELECT * FROM HR_VIEW WHERE EMPN = :empn AND EMAIL = 'admin@example.com' AND NOTE = 'it''s @literal' AND DEPT = :dept_id",
                converted);
        }

        [TestMethod]
        public void ConstructorResolvesNamedConnectionStringAndTimeout()
        {
            Config.UseInMemory(new Dictionary<string, string>
            {
                { "ConnectionStrings:OracleConn", "User Id=demo;Password=demo;Data Source=localhost:1521/ORCL;Connect Timeout=45" }
            });

            using (OracleSQL db = new OracleSQL("OracleConn", transaction: true))
            {
                Assert.AreEqual(45, db.Timeout);
                Assert.IsFalse(db.IsConn);
                Assert.IsNotNull(db.TraceCode);
            }
        }

        [TestMethod]
        public async Task DisposeAsyncSafelyResetsConnectionState()
        {
            await using (OracleSQL db = new OracleSQL("User Id=demo;Password=demo;Data Source=localhost:1521/ORCL"))
            {
                Assert.IsFalse(db.IsConn);
                Assert.IsNull(db.GetConnection());
            }
        }
    }
}
