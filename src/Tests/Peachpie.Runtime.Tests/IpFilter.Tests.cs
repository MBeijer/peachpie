using Microsoft.VisualStudio.TestTools.UnitTesting;
using Pchp.Core;
using static Pchp.Library.Filter;

namespace Peachpie.Runtime.Tests
{
    [TestClass]
    public class IpFilterTests
    {
        const int Both = FILTER_FLAG_IPV4 | FILTER_FLAG_IPV6;
        const int ExcludeLocal = FILTER_FLAG_NO_PRIV_RANGE | FILTER_FLAG_NO_RES_RANGE;

        [DataTestMethod]
        [DataRow("8.8.8.8", false, false, true)]
        [DataRow("0.255.255.255", false, true, false)]
        [DataRow("10.0.0.0", true, false, false)]
        [DataRow("100.64.0.1", false, false, false)]
        [DataRow("127.0.0.1", false, true, false)]
        [DataRow("169.254.255.255", false, true, false)]
        [DataRow("172.15.255.255", false, false, true)]
        [DataRow("172.16.0.0", true, false, false)]
        [DataRow("172.31.255.255", true, false, false)]
        [DataRow("172.32.0.0", false, false, true)]
        [DataRow("192.168.10.11", true, false, false)]
        [DataRow("192.0.2.1", false, false, false)]
        [DataRow("240.0.0.0", false, true, false)]
        [DataRow("255.255.255.255", false, true, false)]
        [DataRow("::", false, true, false)]
        [DataRow("::1", false, true, false)]
        [DataRow("::ffff:192.168.0.1", false, true, false)]
        [DataRow("::FFFF:C000:201", false, true, false)]
        [DataRow("FC00::", true, false, false)]
        [DataRow("fdff::ffff", true, false, false)]
        [DataRow("fe80::1", false, true, false)]
        [DataRow("febf::1", false, true, false)]
        [DataRow("fec0::1", false, false, true)]
        [DataRow("2001:DB8::1", false, false, false)]
        [DataRow("2001:4860:4860::8888", false, false, true)]
        public void AppliesRangesIndependentlyOfAddressFamily(string ip, bool isPrivate, bool reserved, bool global)
        {
            using var ctx = Context.CreateConsole(string.Empty);
            PhpValue Validate(int flags) => filter_var(ctx, ip, FILTER_VALIDATE_IP, flags);
            Assert.AreEqual(ip, Validate(Both).String);
            Assert.AreEqual(ip.Contains(':'), Validate(FILTER_FLAG_IPV4).IsFalse);
            Assert.AreEqual(!ip.Contains(':'), Validate(FILTER_FLAG_IPV6).IsFalse);
            Assert.AreEqual(isPrivate, Validate(FILTER_FLAG_NO_PRIV_RANGE).IsFalse);
            Assert.AreEqual(reserved, Validate(FILTER_FLAG_NO_RES_RANGE).IsFalse);
            Assert.AreEqual(!global, Validate(FILTER_FLAG_GLOBAL_RANGE).IsFalse);
            Assert.AreEqual(isPrivate || reserved, Validate(Both | ExcludeLocal).IsFalse);
        }

        [TestMethod]
        public void PreservesValidationFailureOptions()
        {
            using var ctx = Context.CreateConsole(string.Empty);
            foreach (var ip in new[] { "127.1", "0177.0.0.1", "0x7f000001", "127.0.0.256", "[::1]", "fe80::1%1", ":::" })
                Assert.IsTrue(filter_var(ctx, ip, FILTER_VALIDATE_IP).IsFalse, ip);

            var flags = FILTER_NULL_ON_FAILURE | ExcludeLocal;
            Assert.IsTrue(filter_var(ctx, "::1", FILTER_VALIDATE_IP, flags).IsNull);
            var options = new PhpArray { ["flags"] = flags, ["options"] = new PhpArray { ["default"] = "denied" } };
            Assert.AreEqual("denied", filter_var(ctx, "10.0.0.1", FILTER_VALIDATE_IP, options).String);
        }
    }
}
