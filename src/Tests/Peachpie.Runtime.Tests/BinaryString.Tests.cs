using System;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Pchp.Core;
using Pchp.Library;

namespace Peachpie.Runtime.Tests
{
    [TestClass]
    public class BinaryStringTests
    {
        [TestMethod]
        public void ByteViewUsesScratchSpaceAndFallsBackForLongerEncodings()
        {
            Span<byte> scratch = stackalloc byte[4];
            PhpString text = "😀";
            var bytes = text.AsBytes(Encoding.UTF8, scratch);
            Assert.IsTrue(bytes.Overlaps(scratch));
            CollectionAssert.AreEqual(new byte[] { 0xf0, 0x9f, 0x98, 0x80 }, bytes.ToArray());
            CollectionAssert.AreEqual(bytes.ToArray(), text.AsBytes(Encoding.UTF8, scratch[..3]).ToArray());
            Assert.IsTrue(default(PhpString).AsBytes(Encoding.UTF8, scratch).IsEmpty);
        }

        [TestMethod]
        public void UnpackReadsBinaryAndTextChunksInByteOrder()
        {
            using var ctx = Context.CreateConsole(string.Empty);
            var blob = new PhpString.Blob();
            blob.Add(new byte[] { 0xff, 0x80 });
            blob.Add("Æ");
            blob.Add(new byte[] { 0x12, 0x34 });
            var values = PhpBitConverter.unpack(ctx, "Cfirst/csecond/nnetwork/vlittle", new PhpString(blob));
            Assert.AreEqual(255L, values["first"].ToLong());
            Assert.AreEqual(-128L, values["second"].ToLong());
            Assert.AreEqual(0xc386L, values["network"].ToLong());
            Assert.AreEqual(0x3412L, values["little"].ToLong());
        }

        [TestMethod]
        public void UnpackPreservesOffsetsAfterMultibyteText()
        {
            using var ctx = Context.CreateConsole(string.Empty);
            var data = new byte[] { 2, 0xc3, 0x86, 1, 0xff };
            PhpString packed = data;
            Assert.IsTrue(packed.AsBytes(Encoding.UTF8, Span<byte>.Empty).Overlaps(data));
            var values = PhpBitConverter.unpack(ctx, "Clength/a2text/Cnext/Cpayload", packed);
            Assert.AreEqual(2L, values["length"].ToLong());
            Assert.AreEqual("Æ", values["text"].ToString(ctx));
            Assert.AreEqual(1L, values["next"].ToLong());
            Assert.AreEqual(255L, values["payload"].ToLong());
            CollectionAssert.AreEqual(data, packed.ToBytes(ctx));
            Assert.AreEqual(0xc386L, PhpBitConverter.unpack(ctx, "n", "Æ")[1].ToLong());
        }

        [TestMethod]
        public void UnpackReadsNativeNumbersAtUnalignedOffsets()
        {
            using var ctx = Context.CreateConsole(string.Empty);
            byte[] data = [0, .. BitConverter.GetBytes(-123), .. BitConverter.GetBytes(1.25f), .. BitConverter.GetBytes(-2.5)];
            var values = PhpBitConverter.unpack(ctx, "x/linteger/fsingle/ddouble", data);
            Assert.AreEqual(-123L, values["integer"].ToLong());
            Assert.AreEqual(1.25, values["single"].ToDouble());
            Assert.AreEqual(-2.5, values["double"].ToDouble());
        }
    }
}
