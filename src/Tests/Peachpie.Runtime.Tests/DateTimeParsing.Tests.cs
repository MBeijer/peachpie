using Microsoft.VisualStudio.TestTools.UnitTesting;
using Pchp.Core;
using Pchp.Library.DateTime;

namespace Peachpie.Runtime.Tests
{
    [TestClass]
    public class DateTimeParsingTests
    {
        [DataTestMethod]
        [DataRow("@0", 0L)]
        [DataRow("@-0", 0L)]
        [DataRow("@0000123", 123L)]
        [DataRow("@00000000000000000000000000001", 1L)]
        [DataRow("@-0000123", -123L)]
        [DataRow("@-1", -1L)]
        [DataRow("@2147483648", 2147483648L)]
        [DataRow("@0 +1 day", 86400L)]
        public void UnixTimestampsUseUtcRegardlessOfSuppliedZone(string input, long seconds)
        {
            using var ctx = Context.CreateConsole(string.Empty);
            var zone = new DateTimeZone(ctx, "America/New_York");
            var date = new DateTime(ctx, input, zone);
            var immutable = new DateTimeImmutable(ctx, input, zone);

            Assert.AreEqual(seconds, date.getTimestamp());
            Assert.AreEqual(seconds, immutable.getTimestamp());
            Assert.AreEqual("+00:00", date.format("P"));
            Assert.AreEqual("+00:00", immutable.format("P"));
        }

        [DataTestMethod]
        [DataRow("@")]
        [DataRow("@-")]
        [DataRow("@+0")]
        [DataRow("@invalid")]
        public void UnixTimestampsRequireDigits(string input)
        {
            using var ctx = Context.CreateConsole(string.Empty);
            var zone = new DateTimeZone(ctx, "UTC");
            Assert.ThrowsException<Pchp.Library.Spl.Exception>(() => new DateTime(ctx, input, zone));
        }
    }
}
