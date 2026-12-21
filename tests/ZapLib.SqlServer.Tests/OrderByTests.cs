using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Threading.Tasks;
using ZapLib.Utility.SQLString;

namespace ZapLib.SqlServer.Tests
{
    [TestClass]
    public class OrderByTests
    {
        [TestMethod]
        public void WhiteListFiltersColumnsAndBlocksInjection()
        {
            OrderBy.CheckSortColumn checker = OrderBy.WhiteList("name", "age", "phone");
            string res = checker("Name desc, desc asc, Age,    phone ask; DROP TABLE Users", "name desc");
            Assert.AreEqual("name desc,age,phone", res);

            // Duplicate column in single query should still be deduplicated
            Assert.AreEqual("name asc", checker("name asc, name desc"));

            // Empty or null input returns default value
            Assert.AreEqual("name desc", OrderBy.WhiteList(null)(null, "name desc"));
            Assert.AreEqual("name desc", checker("   ", "name desc"));
        }

        [TestMethod]
        public void WhiteListDelegateIsReusableAndThreadSafe()
        {
            OrderBy.CheckSortColumn checker = OrderBy.WhiteList("id", "created_at", "name");

            // Previously mutating the outer HashSet broke the 2nd invocation
            Assert.AreEqual("id desc,name asc", checker("id desc, name asc"));
            Assert.AreEqual("id desc,name asc", checker("id desc, name asc"));
            Assert.AreEqual("created_at desc", checker("created_at desc"));

            Parallel.For(0, 50, _ =>
            {
                Assert.AreEqual("id asc,name desc", checker("id asc, name desc"));
            });
        }
    }
}
