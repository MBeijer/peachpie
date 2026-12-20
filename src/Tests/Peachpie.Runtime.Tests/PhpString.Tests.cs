using System;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Pchp.Core;
using Pchp.Core.Text;

namespace Peachpie.Runtime.Tests
{
    [TestClass]
    public class PhpStringTest
    {
        [TestMethod]
        public void ConcatenationUsesCapacityOnlyWhenNeeded()
        {
            static long Measure(int capacity, int count)
            {
                var before = GC.GetAllocatedBytesForCurrentThread();
                for (int i = 0; i < 128; i++)
                {
                    var blob = PhpString.Blob.Create(capacity);
                    for (int j = 0; j < count; j++) blob.Add("x");
                    GC.KeepAlive(blob);
                }
                return GC.GetAllocatedBytesForCurrentThread() - before;
            }

            Measure(8, 8);
            Assert.AreEqual(Measure(0, 1), Measure(8, 1));
            Assert.IsTrue(Measure(8, 8) < Measure(0, 8));
        }

        [TestMethod]
        public void ConcatenationPreservesMixedChunksAcrossGrowthAndCopies()
        {
            var blob = PhpString.Blob.Create(3);
            blob.Add("");
            Assert.IsTrue(blob.IsEmpty);
            blob.Add("a");
            blob.Add("b");
            blob.Add("c");
            Assert.AreEqual("abc", blob.ToString());
            var copy = blob.AddRef().ReleaseOne();
            copy.Add("d");
            Assert.AreEqual("abcd", copy.ToString());
            Assert.AreEqual("abc", blob.ToString());

            var bytes = Encoding.UTF8.GetBytes("é");
            blob.Add(bytes);
            Assert.AreEqual("abcé", blob.ToString());
            Assert.AreEqual("abcÃ©", blob.ToString(Encoding.Latin1));
            bytes[1] = 0xA8;
            Assert.AreEqual("abcè", blob.ToString());
            Assert.AreEqual(5, blob.GetByteCount(Encoding.UTF8));
        }

        [TestMethod]
        public void BufferedStringReusesUtf8UntilModified()
        {
            using var ctx = Context.CreateEmpty();
            using var output = new BufferedOutput(ctx, true, System.IO.TextWriter.Null, System.IO.Stream.Null);
            output.Write("a");
            output.WriteBytes(Encoding.UTF8.GetBytes("é"));
            var value = output.GetContent();
            var text = value.ToString();
            Assert.AreEqual("aé", text);
            Assert.AreSame(text, value.ToString(ctx));
            Assert.AreEqual("aÃ©", value.ToString(Encoding.Latin1));
            var builder = new StringBuilder();
            value.EnsureWritable().GetChars(Encoding.Latin1, builder);
            Assert.AreEqual("aÃ©", builder.ToString());
            Assert.AreSame(text, value.ToString());

            value[0] = 'b';
            Assert.AreEqual("bé", value.ToString());
            value.EnsureWritable().Add("!");
            Assert.AreEqual("bé!", value.ToString());
        }

        [TestMethod]
        public void JoinedStringChecksBothOperands()
        {
            var left = new PhpString.Blob("a", "b");
            var right = new PhpString.Blob("c", "d");
            var joined = new PhpString.Blob();
            joined.Add(left);
            joined.Add(right);
            var text = joined.ToString();
            Assert.AreEqual("abcd", text);
            Assert.AreSame(text, joined.ToString());
            left.Add("!");
            Assert.AreEqual("ab!cd", joined.ToString());
            right.Add("?");
            Assert.AreEqual("ab!cd?", joined.ToString());
        }

        [TestMethod]
        public void StringConversionObservesChangesToBorrowedChunks()
        {
            var bytes = new byte[] { 65 };
            var chars = new char[] { 'b' };
            var child = new PhpString.Blob("c", "d");
            var blob = new PhpString.Blob(bytes);
            blob.Add(chars);
            blob.Add(child);
            Assert.AreEqual("Abcd", blob.ToString());
            bytes[0] = 66;
            chars[0] = 'x';
            child.Add("!");
            Assert.AreEqual("Bxcd!", blob.ToString());
        }

        [TestMethod]
        public void SubstringKeepsPhpIntegerRange()
        {
            PhpString value = "abcdef";
            Assert.AreEqual("bcdef", Pchp.Library.Strings.substr(value, 1, long.MaxValue).ToString());
            Assert.AreEqual("ef", Pchp.Library.Strings.substr(value, -2, 1L << 32).ToString());
            Assert.AreEqual("abcde", Pchp.Library.Strings.substr(value, long.MinValue, -1).ToString());
            Assert.AreEqual("", Pchp.Library.Strings.substr(value, 0, long.MinValue).ToString());
            Assert.AreEqual("", Pchp.Library.Strings.substr(value, long.MaxValue).ToString());
        }

        [TestMethod]
        public void Substring()
        {
            //
            TestSubstring(new PhpString("helo", "world"));
            TestSubstring(new PhpString(new byte[] { 65, 97 }));

            var str = new PhpString("");
            str[8] = 'x';
            TestSubstring(str);
        }

        void TestSubstring(PhpString str)
        {
            var l = str.Length;
            for (int i = 0; i < l; i++)
            {
                for (int n = 0; n < l - i; n += 3)
                {
                    TestSubstring(str, i, n);
                }
            }
        }

        void TestSubstring(PhpString str, int offset, int length)
        {
            // test it won't crash
            var newstr = str.Substring(offset, length);

            // test it returns equally long string
            Assert.AreEqual(newstr.Length, length);
        }

        [TestMethod]
        public void Reverse()
        {
            //
            TestReverse("hello", "olleh");
            TestReverse("", "");
            TestReverse(new PhpString(new byte[] { 0, 1, 2, 3 }), new PhpString(new byte[] { 3, 2, 1, 0 }));

            // complex string
            var str = new PhpString("hello");
            str.EnsureWritable().Add(new byte[] { 1, 2, 3 });
            str.EnsureWritable().Add("world");

            var reversed = new PhpString();
            reversed.EnsureWritable().Add("dlrow");
            reversed.EnsureWritable().Add(new byte[] { 3, 2, 1 });
            reversed.EnsureWritable().Add("olleh");

            TestReverse(str, reversed);
        }

        void TestReverse(PhpString str, PhpString expected)
        {
            var reversed = str.Reverse();

            Assert.AreEqual(expected.Length, reversed.Length);
            Assert.AreEqual(expected.ToString(Encoding.ASCII), reversed.ToString(Encoding.ASCII));
        }
    }
}
