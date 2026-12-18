using System;
using System.Buffers.Binary;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Peachpie.Library.Graphics;

namespace Peachpie.Runtime.Tests
{
    [TestClass]
    public class PhpImageTests
    {
        static byte[] WebpHeader(string chunk)
        {
            var bytes = Convert.FromHexString("524946460000000057454250" + chunk);
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(4), bytes.Length - 8);
            return bytes;
        }

        [DataTestMethod]
        [DataRow("565038200A0000001000009D012A40003000", 64, 48)] // VP8
        [DataRow("5650384C050000002F3FC00B0000", 64, 48)] // VP8L
        [DataRow("565038580A00000020000000AF0400FF0000", 1200, 256)] // VP8X
        public void ReadsWebpDimensions(string chunk, int width, int height)
        {
            var bytes = WebpHeader(chunk);
            using var stream = new MemoryStream(bytes);
            Assert.AreEqual(PhpImage.ImageType.WEBP, PhpImage.DetectImageType(stream));

            var size = PhpImage.getimagesizefromstring(bytes);
            Assert.AreEqual((long)width, size[0].ToLong());
            Assert.AreEqual((long)height, size[1].ToLong());
            Assert.AreEqual(18L, size[2].ToLong());
            Assert.AreEqual($"width=\"{width}\" height=\"{height}\"", size[3].String);
            Assert.AreEqual(8L, size["bits"].ToLong());
            Assert.AreEqual("image/webp", size["mime"].String);
        }

        [DataTestMethod]
        [DataRow("565038580A00000020000000")] // truncated canvas
        [DataRow("5650384C05000000003FC00B0000")] // invalid lossless signature
        [DataRow("56503820FFFFFFFF1000009D012A40003000")] // chunk exceeds container
        [DataRow("565038200A0000001000009D012A00003000")] // zero width
        public void RejectsInvalidWebpHeaders(string chunk)
        {
            Assert.IsNull(PhpImage.getimagesizefromstring(WebpHeader(chunk)));
        }

        [TestMethod]
        public void ReadsPngWithoutGd()
        {
            var bytes = Convert.FromHexString("89504E470D0A1A0A0000000D49484452000000400000003008");
            var size = PhpImage.getimagesizefromstring(bytes);
            Assert.AreEqual(64L, size[0].ToLong());
            Assert.AreEqual(48L, size[1].ToLong());
            Assert.AreEqual("image/png", size["mime"].String);
        }
    }
}
