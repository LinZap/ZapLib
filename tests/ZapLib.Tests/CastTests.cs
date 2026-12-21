using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using ZapLib.Utility;

namespace ZapLib.Tests
{
    [TestClass]
    public class CastTests
    {
        public enum SampleEnum
        {
            One = 1,
            Two = 2
        }

        [TestMethod]
        public void ToReturnsCustomDefaultValueOnInvalidNullOrDbNull()
        {
            Assert.AreEqual(-1, Cast.To<int>("not-a-number", -1));
            Assert.AreEqual(-1, Cast.To<int>(null, -1));
            Assert.AreEqual(-1, Cast.To<int>(DBNull.Value, -1));
            Assert.AreEqual(42, Cast.To<int>("42", -1));
            Assert.AreEqual(42, Cast.To<int>(42L, -1));
            Assert.AreEqual("fallback", Cast.To<string>(null, "fallback"));
            Assert.AreEqual(-1, Cast.To<int?>(null, -1));
            Assert.IsNull(Cast.To<int?>(null));
        }

        [TestMethod]
        public void ToHandlesNullableAndNonGenericOverloads()
        {
            DateTime now = new DateTime(2026, 12, 18, 12, 0, 0);
            DateTime? nullableResult = Cast.To<DateTime?>(now);
            Assert.AreEqual(now, nullableResult);

            object nonGenericNullable = Cast.To(now, typeof(DateTime?));
            Assert.AreEqual(now, nonGenericNullable);

            object nonGenericValue = Cast.To(nullableResult, typeof(DateTime));
            Assert.AreEqual(now, nonGenericValue);

            Assert.AreEqual(0, Cast.To("invalid", typeof(int)));
            Assert.IsNull(Cast.To("invalid", typeof(int?)));
            Assert.IsNull(Cast.To(DBNull.Value, typeof(string)));
        }

        [TestMethod]
        public void ToEnumAndCastToEnumHandleValidAndInvalidValues()
        {
            Assert.AreEqual(SampleEnum.Two, Cast.ToEnum("2", SampleEnum.One));
            Assert.AreEqual(SampleEnum.Two, Cast.ToEnum(2, SampleEnum.One));
            Assert.AreEqual(SampleEnum.One, Cast.ToEnum("999", SampleEnum.One));
            Assert.AreEqual(SampleEnum.One, Cast.ToEnum("GGG", SampleEnum.One));
            Assert.AreEqual(SampleEnum.Two, Cast.To<SampleEnum>("2", SampleEnum.One));
            Assert.AreEqual(SampleEnum.One, Cast.To<SampleEnum>("invalid", SampleEnum.One));
            Assert.AreEqual(SampleEnum.Two, Cast.To<SampleEnum?>("2"));
            Assert.IsNull(Cast.To<SampleEnum?>("invalid"));
            Assert.AreEqual(SampleEnum.Two, Cast.ToEnum("2", typeof(SampleEnum)));
        }

        [TestMethod]
        public void IsTypeAndCanBeNullWorkAsExpected()
        {
            Assert.IsTrue(Cast.CanBeNull(typeof(string)));
            Assert.IsTrue(Cast.CanBeNull(typeof(int?)));
            Assert.IsFalse(Cast.CanBeNull(typeof(int)));

            Assert.IsTrue(Cast.IsType<string>("hello"));
            Assert.IsTrue(Cast.IsType<string>(null));
            Assert.IsFalse(Cast.IsType<int>(null));
            Assert.IsTrue(Cast.IsType(123, 456));
            Assert.IsFalse(Cast.IsType(123, null));
        }
    }
}
