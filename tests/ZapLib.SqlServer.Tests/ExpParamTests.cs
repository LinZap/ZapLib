using Microsoft.Data.SqlClient;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Data;

namespace ZapLib.SqlServer.Tests
{
    [TestClass]
    public class ExpParamTests
    {
        [TestMethod]
        public void ReplaceSqlExpandsParenthesizedParamWithoutAffectingPrefixCollisions()
        {
            List<string> expanded = new List<string> { "@sid0", "@sid1", "@sid2" };
            ExpParam p = new ExpParam(new[] { 10, 20, 30 });

            string sql1 = "select * from Table where my_sid = @sid_only and sid in(@sid)";
            Assert.AreEqual("select * from Table where my_sid = @sid_only and sid in(@sid0,@sid1,@sid2) ", p.ReplaceSql(sql1, "sid", expanded));

            string sql2 = "select * from Table where my_sid = @sid_only and sid in(@sid    ) and ao_sid = @sid_ao_sid";
            Assert.AreEqual("select * from Table where my_sid = @sid_only and sid in(@sid0,@sid1,@sid2)  and ao_sid = @sid_ao_sid", p.ReplaceSql(sql2, "sid", expanded));

            string sql3 = "select * from (select * from object where oid in (@sid)) as c";
            Assert.AreEqual("select * from (select * from object where oid in (@sid0,@sid1,@sid2) ) as c", p.ReplaceSql(sql3, "sid", expanded));
        }

        [TestMethod]
        public void CustomParamProcessingBindsAllElementsAndRespectsSqlTypeAttribute()
        {
            using (SqlCommand cmd = new SqlCommand("SELECT * FROM Users WHERE Id IN (@ids)"))
            {
                ExpParam param = new ExpParam(new[] { 1, 2, 3 });
                SQLTypeAttribute attr = new SQLTypeAttribute(SqlDbType.Int);

                param.CustomParamProcessing(cmd, "ids", attr);

                Assert.AreEqual("SELECT * FROM Users WHERE Id IN (@ids0,@ids1,@ids2) ", cmd.CommandText);
                Assert.AreEqual(3, cmd.Parameters.Count);
                Assert.AreEqual(1, cmd.Parameters["@ids0"].Value);
                Assert.AreEqual(SqlDbType.Int, cmd.Parameters["@ids0"].SqlDbType);
                Assert.AreEqual(3, cmd.Parameters["@ids2"].Value);
            }
        }

        [TestMethod]
        public void CustomParamProcessingEmptyCollectionBindsDbNull()
        {
            using (SqlCommand cmd = new SqlCommand("SELECT * FROM Users WHERE Id IN (@ids)"))
            {
                ExpParam param = new ExpParam(Array.Empty<int>());
                param.CustomParamProcessing(cmd, "ids", new SQLTypeAttribute(SqlDbType.Int));

                Assert.AreEqual(1, cmd.Parameters.Count);
                Assert.AreEqual(DBNull.Value, cmd.Parameters["@ids"].Value);
                Assert.AreEqual(SqlDbType.Int, cmd.Parameters["@ids"].SqlDbType);
            }
        }
    }
}
