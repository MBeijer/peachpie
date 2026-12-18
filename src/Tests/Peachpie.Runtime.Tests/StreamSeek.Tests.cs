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
