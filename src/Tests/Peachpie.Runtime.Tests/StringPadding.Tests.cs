using Microsoft.VisualStudio.TestTools.UnitTesting;
using Pchp.Core;
using Pchp.Library;

namespace Peachpie.Runtime.Tests
{
    [TestClass]
    public class StringPaddingTests
    {
        [TestMethod]
        public void PaddingPreservesBinaryDataAndCountsBytes()
        {
            using var ctx = Context.CreateConsole(string.Empty);
            byte[] data = { 192, 168, 0, 1 };
            byte[] pad = { 0, 255 };
            var left = Strings.str_pad(ctx, data, 7, pad, Strings.PaddingType.Left);
            CollectionAssert.AreEqual(new byte[] { 0, 255, 0, 192, 168, 0, 1 }, left.ToBytes(ctx));
            var both = Strings.str_pad(ctx, data, 9, pad, Strings.PaddingType.Both);
            CollectionAssert.AreEqual(new byte[] { 0, 255, 192, 168, 0, 1, 0, 255, 0 }, both.ToBytes(ctx));
            Assert.AreEqual("é ", Strings.str_pad(ctx, "é", 3).ToString(ctx));
            Assert.AreEqual("x", Strings.str_pad(ctx, "x", 1, "").ToString(ctx));
            Assert.ThrowsException<Pchp.Library.Spl.ValueError>(() => Strings.str_pad(ctx, "x", 2, ""));
        }
    }
}
