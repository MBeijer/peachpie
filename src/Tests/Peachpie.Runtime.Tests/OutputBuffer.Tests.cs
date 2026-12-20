using System.Collections.Generic;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Pchp.Core;
using Pchp.Library;

namespace Peachpie.Runtime.Tests
{
    [TestClass]
    public class OutputBufferTests
    {
        [TestMethod]
        public void MixedWritesKeepTheirOrderAcrossFlushes()
        {
            using var ctx = Context.CreateConsole(string.Empty);
            Output.ob_start(ctx);
            Output.ob_start(ctx);
            ctx.Output.Write("a");
            ctx.BufferedOutput.WriteBytes(new byte[] { 255, 0 });
            Output.ob_flush(ctx);
            ctx.Output.Write("b");
            ctx.BufferedOutput.WriteBytes(new byte[] { 128 });
            Output.ob_end_flush(ctx);
            ctx.BufferedOutput.WriteBytes(new byte[] { 1 });
            ctx.Output.Write("c");
            CollectionAssert.AreEqual(new byte[] { 97, 255, 0, 98, 128, 1, 99 }, Output.ob_get_clean(ctx).ToBytes(ctx));
        }

        [TestMethod]
        public void HandlerReceivesStartOnceAndSeparateCleanFlushAndFinalPhases()
        {
            using var ctx = Context.CreateConsole(string.Empty);
            using var sink = new StringWriter();
            ctx.Output = sink;
            var calls = new List<(string, long)>();
            Output.ob_start(ctx, PhpCallback.Create((context, args) =>
            {
                calls.Add((args[0].ToString(context), args[1].ToLong()));
                return "0";
            }));

            ctx.Output.Write("discard");
            Output.ob_clean(ctx);
            ctx.Output.Write("flush");
            Output.ob_flush(ctx);
            ctx.Output.Write("last");
            Assert.AreEqual("last", Output.ob_get_flush(ctx).ToString(ctx));

            CollectionAssert.AreEqual(new[] { ("discard", 3L), ("flush", 4L), ("last", 8L) }, calls);
            Assert.AreEqual("00", sink.ToString());
            Assert.AreEqual(0, Output.ob_get_level(ctx));
        }

        [TestMethod]
        public void GetCleanInvokesHandlerOnceAndDiscardsItsReturnValue()
        {
            using var ctx = Context.CreateConsole(string.Empty);
            Output.ob_start(ctx);
            int calls = 0;
            Output.ob_start(ctx, PhpCallback.Create((context, args) =>
            {
                calls++;
                Assert.AreEqual(11L, args[1].ToLong());
                Assert.AreEqual("inner", args[0].ToString(context));
                return "filtered";
            }), 0, Output.PHP_OUTPUT_HANDLER_REMOVABLE);
            ctx.Output.Write("inner");
            Output.ob_flush(ctx);
            Output.ob_clean(ctx);
            Assert.AreEqual("inner", Output.ob_get_clean(ctx).ToString(ctx));
            Assert.AreEqual(1, calls);
            Assert.AreEqual("", Output.ob_get_clean(ctx).ToString(ctx));
        }

        [TestMethod]
        public void ShutdownFinalizesProtectedBuffersFromInsideOut()
        {
            using var ctx = Context.CreateConsole(string.Empty);
            using var sink = new StringWriter();
            ctx.Output = sink;
            Output.ob_start(ctx);
            ctx.Output.Write("outer");
            Output.ob_start(ctx, PhpCallback.Create((context, args) =>
            {
                Assert.AreEqual(9L, args[1].ToLong());
                return "[" + args[0].ToString(context) + "]";
            }), 0, 0);
            ctx.Output.Write("inner");
            Assert.IsTrue(Output.ob_get_clean(ctx).IsDefault);
            Assert.IsTrue(Output.ob_get_flush(ctx).IsDefault);
            Assert.IsFalse(Output.ob_end_clean(ctx));
            Assert.IsFalse(Output.ob_end_flush(ctx));
            ctx.BufferedOutput.FlushAll();
            Assert.AreEqual("outer[inner]", sink.ToString());
        }

        [TestMethod]
        public void ReturningFalsePassesThroughOriginalBytesAndDisablesHandler()
        {
            using var ctx = Context.CreateConsole(string.Empty);
            Output.ob_start(ctx);
            int calls = 0;
            Output.ob_start(ctx, PhpCallback.Create((_, args) =>
            {
                calls++;
                Assert.AreEqual(5L, args[1].ToLong());
                return PhpValue.False;
            }));
            ctx.BufferedOutput.WriteBytes(new byte[] { 255, 0 });
            Output.ob_flush(ctx);
            ctx.BufferedOutput.WriteBytes(new byte[] { 128 });
            Assert.IsTrue(Output.ob_end_flush(ctx));
            Assert.AreEqual(1, calls);
            CollectionAssert.AreEqual(new byte[] { 255, 0, 128 }, Output.ob_get_clean(ctx).ToBytes(ctx));
        }

        [TestMethod]
        public void TextSnapshotsSurviveFurtherWritesAndNestedBufferTransfers()
        {
            using var ctx = Context.CreateConsole(string.Empty);
            Output.ob_start(ctx);
            ctx.Output.Write("a");
            var snapshot = Output.ob_get_contents(ctx);
            Output.ob_start(ctx);
            var text = new string('é', 70000);
            ctx.Output.Write(text);
            Output.ob_flush(ctx);
            ctx.Output.Write('b');
            Assert.IsTrue(Output.ob_end_flush(ctx));
            ctx.Output.Write('c');
            Assert.AreEqual("a", snapshot.ToString(ctx));
            Assert.AreEqual("a" + text + "bc", Output.ob_get_clean(ctx).ToString(ctx));
        }
    }
}
