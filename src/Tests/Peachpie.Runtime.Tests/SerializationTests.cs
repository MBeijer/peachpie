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
        public void RepeatedTextArraysReuseOnlyImmutableDataWithinTheContext()
        {
            using var ctx = Context.CreateEmpty();
            const string data = "a:2:{i:8;a:1:{s:3:\"key\";s:6:\"åtext\";}i:1;i:-42;}";
            PhpArray Load(Context context) => PhpSerialization.unserialize(context, default, data).Array;

            var first = Load(ctx);
            first[8].Array["key"] = "changed";
            var second = Load(ctx);
            var text = second[8].Array["key"].String;
            Assert.AreEqual("åtext", text);
            second[8].Array.Clear();
            second.Remove(new IntStringKey(1));
            var third = Load(ctx);
            Assert.AreSame(text, third[8].Array["key"].String);
            Assert.AreEqual(-42L, third[1].Long);
            third[8].Array["key"] = "another change";
            var fourth = Load(ctx);
            Assert.AreSame(text, fourth[8].Array["key"].String);
            fourth.AddValue("last");
            Assert.AreEqual("last", fourth[9].String);
            Assert.AreEqual(2, third.Count);

            using var other = Context.CreateEmpty();
            Assert.AreNotSame(text, Load(other)[8].Array["key"].String);
        }

        [TestMethod]
        public void RepeatedObjectsAndReferencesKeepTheirOwnIdentities()
        {
            using var ctx = Context.CreateEmpty();
            if (ctx.GetDeclaredType(nameof(stdClass)) == null) ctx.DeclareType<stdClass>();
            const string data = "a:2:{i:0;O:8:\"stdClass\":0:{}i:1;r:2;}";
            const string cycle = "a:2:{i:0;s:9:\"somevalue\";i:1;R:1;}";
            const string single = "a:1:{s:6:\"object\";O:8:\"stdClass\":0:{}}";
            object previousSingle = null;
            object previous = null;
            for (int i = 0; i < 5; i++)
            {
                var instance = PhpSerialization.unserialize(ctx, default, single).Array["object"].AsObject();
                Assert.AreNotSame(previousSingle, instance);
                previousSingle = instance;
                var objects = PhpSerialization.unserialize(ctx, default, data).Array;
                Assert.AreNotSame(previous, objects[0].AsObject());
                Assert.AreSame(objects[0].AsObject(), objects[1].GetValue().AsObject());
                previous = objects[0].AsObject();
                var root = PhpSerialization.unserialize(ctx, default, cycle).Array;
                Assert.AreSame(root, root[1].GetValue().Array);
            }
        }

        [TestMethod]
        public void RepeatedBinaryAndDeepInputsRemainIndependent()
        {
            using var ctx = Context.CreateEmpty();
            var bytes = Encoding.UTF8.GetBytes("a:1:{s:5:\"title\";s:8:\"original\";}");
            var deep = "i:7;";
            for (int i = 0; i < 40; i++) deep = "a:1:{i:0;" + deep + "}";

            for (int i = 0; i < 4; i++)
            {
                var binary = PhpSerialization.unserialize(ctx, default, new PhpString(bytes)).Array;
                Assert.AreEqual("original", binary["title"].String);
                var nested = PhpSerialization.unserialize(ctx, default, deep).Array;
                for (int j = 1; j < 40; j++) nested = nested[0].Array;
                Assert.AreEqual(7L, nested[0].Long);
                nested[0] = 8;
            }

            bytes[^4] = (byte)'X';
            Assert.AreEqual("originaX", PhpSerialization.unserialize(ctx, default, new PhpString(bytes)).Array["title"].String);
        }

        [TestMethod]
        public void NumericFieldsConsumeExactlyOneRequiredDelimiter()
        {
            using var ctx = Context.CreateEmpty();
            var array = Read(ctx, "a:+2:{i:+0;i:-9223372036854775808;i:1;s:+1:\"x\";}");
            Assert.AreEqual(long.MinValue, array[0].Long);
            Assert.AreEqual("x", array[1].String);
            foreach (var data in new[] { "i:1:", "i:2", "i:+;", "s:1;\"x\";", "a:0;{}", "a:4294967296:{}",
                         "a:1:{i:0;R:1:}", "O:8:\"stdClass\":4294967296:{}" })
            {
                Assert.IsFalse(PhpSerialization.PhpSerializer.Instance.TryDeserialize(ctx, Encoding.UTF8.GetBytes(data), out _), data);
            }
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
