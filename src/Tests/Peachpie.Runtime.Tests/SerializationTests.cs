using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Pchp.Core;
using Pchp.Library;

namespace Peachpie.Runtime.Tests
{
    [TestClass]
    public class SerializationTests
    {
        static PhpArray Read(Context ctx, string data)
        {
            Assert.IsTrue(PhpSerialization.PhpSerializer.Instance.TryDeserialize(ctx, Encoding.UTF8.GetBytes(data), out var value));
            return value.Array;
        }

        [TestMethod]
        public void StringsUseByteLengthsAndPreserveEmbeddedNulls()
        {
            using var ctx = Context.CreateConsole(string.Empty);
            const string data = "a:3:{i:0;s:0:\"\";i:1;s:3:\"åx\";i:2;s:3:\"a\0b\";}";
            foreach (var root in new[] { Read(ctx, data), PhpSerialization.unserialize(ctx, default, new PhpString(data)).Array })
            {
                Assert.AreEqual(string.Empty, root[0].String);
                Assert.AreEqual("åx", root[1].String);
                Assert.AreEqual("a\0b", root[2].String);
            }
        }

        [TestMethod]
        public void InvalidStringLengthsAndMissingQuotesFailDeserialization()
        {
            using var ctx = Context.CreateConsole(string.Empty);
            foreach (var data in new[] { "s:4:\"x\";", "s:1:\"x", "s:4294967296:\"\";", "s:-1:\"\";", "s:1:\"xy\";" })
            {
                Assert.IsFalse(PhpSerialization.PhpSerializer.Instance.TryDeserialize(ctx, Encoding.UTF8.GetBytes(data), out _), data);
            }
        }

        [TestMethod]
        public void ReferencesToAnUnfinishedParentSurviveSequenceGrowth()
        {
            using var ctx = Context.CreateConsole(string.Empty);
            var root = Read(ctx, "a:5:{i:0;a:1:{i:0;R:1;}i:1;a:0:{}i:2;a:0:{}i:3;a:0:{}i:4;R:1;}");
            var parent = root[0].Array[0];
            Assert.AreSame(root, parent.GetValue().Array);
            Assert.AreSame(parent.Alias, root[4].Alias);
        }

        [TestMethod]
        public void RepeatedReferencesShareTheCompletedValue()
        {
            using var ctx = Context.CreateConsole(string.Empty);
            var root = Read(ctx, "a:4:{i:0;a:1:{i:0;i:42;}i:1;R:2;i:2;R:2;i:3;R:3;}");
            Assert.AreSame(root[0].Array, root[1].GetValue().Array);
            Assert.AreSame(root[1].Alias, root[2].Alias);
            Assert.AreSame(root[1].Alias, root[3].Alias);
            Assert.AreEqual(42L, root[3].GetValue().Array[0].ToLong());
        }

        [TestMethod]
        public void ObjectReferencePreservesIdentity()
        {
            using var ctx = Context.CreateConsole(string.Empty);
            if (ctx.GetDeclaredType(nameof(stdClass)) == null) ctx.DeclareType<stdClass>();
            var root = Read(ctx, "a:2:{i:0;O:8:\"stdClass\":0:{}i:1;r:2;}");
            Assert.IsInstanceOfType(root[0].AsObject(), typeof(stdClass));
            Assert.AreSame(root[0].AsObject(), root[1].GetValue().AsObject());
        }

        [TestMethod]
        public void InvalidReferenceNumbersFailDeserialization()
        {
            using var ctx = Context.CreateConsole(string.Empty);
            foreach (var number in new[] { "0", "-1", "2", "4294967297" })
            {
                var data = Encoding.ASCII.GetBytes("a:1:{i:0;R:" + number + ";}");
                Assert.IsFalse(PhpSerialization.PhpSerializer.Instance.TryDeserialize(ctx, data, out _), number);
            }
        }
    }
}
