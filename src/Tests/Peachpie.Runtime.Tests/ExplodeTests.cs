using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Pchp.Core;
using Pchp.Library;

namespace Peachpie.Runtime.Tests
{
    [TestClass]
    public class ExplodeTests
    {
        static void Check(string separator, string input, int limit, params string[] expected)
        {
            var result = Strings.explode(separator, input, limit);
            Assert.AreEqual(expected.Length, result.Count);
            for (int i = 0; i < expected.Length; i++)
                Assert.AreEqual(expected[i], result[i].String);
        }

        [TestMethod]
        public void PreservesEmptyFieldsAndMatchesNonOverlappingSeparators()
        {
            Check("::", "::a::::b::", int.MaxValue, "", "a", "", "b", "");
            Check("aa", "aaaaa", int.MaxValue, "", "", "a");
            Check("\0", "é\0🟢", int.MaxValue, "é", "🟢");
            Check(",", null, int.MaxValue, "");
            Check(",", "", -1);
            Check(",", "one", -1);
            Check(",", "one", int.MaxValue, "one");
            Assert.ThrowsException<ArgumentException>(() => Strings.explode("", "one"));
        }

        [TestMethod]
        public void LimitsKeepTheRemainderOrDropTrailingFields()
        {
            const string input = "a::b::::c::";
            Check("::", input, 0, input);
            Check("::", input, 1, input);
            Check("::", input, 2, "a", "b::::c::");
            Check("::", input, 10, "a", "b", "", "c", "");
            Check("::", input, -2, "a", "b", "");
            Check("::", input, -5);
            Check("::", input, int.MinValue);
            Check("aa", "aaaaa", -1, "", "");
        }

        [TestMethod]
        public void UnlimitedSplitReservesTheResultWithoutGrowing()
        {
            // Empty fields require no substring allocations.
            string input = new string(',', 63);
            Strings.explode(",", input);
            var before = GC.GetAllocatedBytesForCurrentThread();
            var result = Strings.explode(",", input);
            var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            before = GC.GetAllocatedBytesForCurrentThread();
            var sized = new PhpArray(64);
            var reserved = GC.GetAllocatedBytesForCurrentThread() - before;
            GC.KeepAlive(sized);
            Assert.AreEqual(64, result.Count);
            Assert.IsTrue(allocated <= reserved);
        }
    }
}
