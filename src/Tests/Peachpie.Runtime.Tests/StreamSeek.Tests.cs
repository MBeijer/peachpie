using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Pchp.Core;
using Pchp.Library;
using Pchp.Library.Streams;

namespace Peachpie.Runtime.Tests
{
    [TestClass]
    public class StreamSeekTests
    {
        static NativeStream Open(Context ctx)
        {
            var bytes = Enumerable.Range(0, 128).Select(i => (byte)i).ToArray();
            var stream = new NativeStream(ctx, new MemoryStream(bytes), null, StreamAccessOptions.Read, "memory", StreamContext.Default);
            stream.SetParameter(StreamParameterOptions.SetChunkSize, 16);
            return stream;
        }

        [TestMethod]
        public void BinaryContentsRespectLimitsAndLeaveTheNextByteUnread()
        {
            using var ctx = Context.CreateEmpty();
            foreach (var limit in new[] { 0, 5, 16, 33, 128, 150, -1 })
            {
                using var stream = Open(ctx);
                var bytes = Enumerable.Range(0, 128).Select(i => (byte)i).ToArray();
                var expected = limit < 0 ? bytes : bytes.Take(limit).ToArray();
                CollectionAssert.AreEqual(expected, stream.ReadBinaryContents(limit));
                Assert.AreEqual(expected.Length, stream.Tell());
                CollectionAssert.AreEqual(bytes.Skip(expected.Length).ToArray(), stream.ReadBinaryContents(-1));
                Assert.IsTrue(stream.Eof);
                Assert.AreEqual(128, stream.Tell());
                Assert.AreEqual(0, stream.ReadBinaryContents(-1).Length);
            }
        }

        [TestMethod]
        public void BinaryContentsAfterBufferedSeekSkipConsumedPrefix()
        {
            using var ctx = Context.CreateEmpty();
            using var stream = Open(ctx);
            stream.ReadBytes(115);
            Assert.IsTrue(stream.Seek(2, SeekOrigin.Current));
            CollectionAssert.AreEqual(Enumerable.Range(117, 11).Select(i => (byte)i).ToArray(), stream.ReadBinaryContents(-1));
            Assert.AreEqual(128, stream.Tell());
        }

        sealed class ShortReadStream(byte[] bytes) : MemoryStream(bytes)
        {
            public override bool CanSeek => false;
            public override int Read(byte[] buffer, int offset, int count) =>
                base.Read(buffer, offset, System.Math.Min(count, 3));
        }

        [TestMethod]
        public void NonSeekableShortReadsContinueUntilLimitOrEof()
        {
            using var ctx = Context.CreateEmpty();
            var bytes = Enumerable.Range(0, 29).Select(i => (byte)i).ToArray();
            using var stream = new NativeStream(ctx, new ShortReadStream(bytes), null, StreamAccessOptions.Read, "memory", StreamContext.Default);
            CollectionAssert.AreEqual(bytes.Take(7).ToArray(), stream.ReadBinaryContents(7));
            CollectionAssert.AreEqual(bytes.Skip(7).ToArray(), stream.ReadBinaryContents(-1));
            Assert.IsTrue(stream.Eof);
        }

        sealed class ReusingFilter : IFilter
        {
            readonly byte[] _buffer = new byte[16];
            public TextElement Filter(IEncodingProvider enc, TextElement input, bool closing)
            {
                input.AsBytes(enc.StringEncoding).CopyTo(_buffer, 0);
                return new TextElement(_buffer);
            }

            public void OnCreate() { }
            public void OnClose() { }
        }

        [TestMethod]
        public void ReturnedBytesAreIndependentOfReusableFilterBuffers()
        {
            using var ctx = Context.CreateEmpty();
            using var stream = Open(ctx);
            stream.AddFilter(new ReusingFilter(), FilterChainOptions.Read);
            var first = stream.ReadBytes(16);
            var second = stream.ReadBinaryContents(16);
            stream.ReadBytes(16);
            CollectionAssert.AreEqual(Enumerable.Range(0, 16).Select(i => (byte)i).ToArray(), first);
            CollectionAssert.AreEqual(Enumerable.Range(16, 16).Select(i => (byte)i).ToArray(), second);
        }

        [TestMethod]
        public void RelativeSeeksUseTheLogicalReadPosition()
        {
            using var ctx = Context.CreateConsole(string.Empty);
            using var stream = Open(ctx);
            Assert.AreEqual(5, PhpPath.fread(ctx, stream, 5).Length);
            Assert.AreEqual(0, PhpPath.fseek(stream, 64, PhpStreams.SEEK_CUR));
            Assert.AreEqual(69, PhpPath.ftell(stream));
            Assert.AreEqual(69, (int)PhpPath.fgetc(ctx, stream).ToBytes(ctx)[0]);
            Assert.AreEqual(0, PhpPath.fseek(stream, -41, PhpStreams.SEEK_CUR));
            Assert.AreEqual(29, PhpPath.ftell(stream));
            Assert.AreEqual(29, (int)PhpPath.fgetc(ctx, stream).ToBytes(ctx)[0]);
        }

        [TestMethod]
        public void SeekWithinPartiallyConsumedBufferKeepsUnreadBytes()
        {
            using var ctx = Context.CreateConsole(string.Empty);
            using var stream = Open(ctx);
            Assert.AreEqual(12, PhpPath.fread(ctx, stream, 12).Length);
            Assert.AreEqual(0, PhpPath.fseek(stream, 0, PhpStreams.SEEK_CUR));
            Assert.AreEqual(0, PhpPath.fseek(stream, 3, PhpStreams.SEEK_CUR));
            Assert.AreEqual(16L, stream.RawStream.Position);
            Assert.AreEqual(15, (int)PhpPath.fgetc(ctx, stream).ToBytes(ctx)[0]);
            Assert.AreEqual(0, PhpPath.fseek(stream, -4, PhpStreams.SEEK_CUR));
            Assert.AreEqual(12, (int)PhpPath.fgetc(ctx, stream).ToBytes(ctx)[0]);
        }

        [TestMethod]
        public void FailedRelativeSeekPreservesBufferedData()
        {
            using var ctx = Context.CreateConsole(string.Empty);
            using var stream = Open(ctx);
            PhpPath.fread(ctx, stream, 5);
            Assert.AreEqual(-1, PhpPath.fseek(stream, -6, PhpStreams.SEEK_CUR));
            Assert.AreEqual(-1, PhpPath.fseek(stream, -1, PhpStreams.SEEK_SET));
            Assert.AreEqual(5, PhpPath.ftell(stream));
            Assert.AreEqual(5, (int)PhpPath.fgetc(ctx, stream).ToBytes(ctx)[0]);
        }

        [TestMethod]
        public void ReadPastEndReportsEofUntilRepositioned()
        {
            using var ctx = Context.CreateConsole(string.Empty);
            using var stream = Open(ctx);
            PhpPath.fread(ctx, stream, 5);
            Assert.AreEqual(0, PhpPath.fseek(stream, 1, PhpStreams.SEEK_END));
            Assert.AreEqual(129, PhpPath.ftell(stream));
            Assert.IsFalse(PhpPath.feof(stream));
            PhpPath.fgetc(ctx, stream);
            Assert.IsTrue(PhpPath.feof(stream));
            Assert.AreEqual(0, PhpPath.fseek(stream, 2, PhpStreams.SEEK_END));
            Assert.IsFalse(PhpPath.feof(stream));
            Assert.IsTrue(PhpPath.rewind(stream));
            Assert.IsFalse(PhpPath.feof(stream));
            Assert.AreEqual(0, (int)PhpPath.fgetc(ctx, stream).ToBytes(ctx)[0]);
        }
    }
}
