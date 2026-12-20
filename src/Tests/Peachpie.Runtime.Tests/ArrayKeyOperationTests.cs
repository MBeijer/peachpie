using Microsoft.VisualStudio.TestTools.UnitTesting;
using Pchp.Core;
using static Pchp.Library.Standard.Arrays;

namespace Peachpie.Runtime.Tests
{
    [TestClass]
    public class ArrayKeyOperationTests
    {
        [TestMethod]
        public void MultipleInputsPreserveOrderHolesNullValuesAndAppendIndex()
        {
            var source = new PhpArray { [41] = "drop", ["a"] = "first", [9] = "second", [3] = "third", ["A"] = "last" };
            source.Remove(new IntStringKey(41));
            var a = new PhpArray { [9] = PhpValue.Null, ["a"] = false };
            var b = new PhpArray { [3] = 0, [9] = true, ["a"] = "other" };
            var common = array_intersect_key(null, source, a, b);
            Assert.AreEqual(2, common.Count);
            var it = common.GetFastEnumerator();
            Assert.IsTrue(it.MoveNext());
            Assert.AreEqual("first", it.CurrentValue.String);
            Assert.IsTrue(it.MoveNext());
            Assert.AreEqual("second", it.CurrentValue.String);
            common.AddValue("added");
            Assert.AreEqual("added", common[10].String);
            var unique = array_diff_key(null, source, a, b);
            Assert.AreEqual(1, unique.Count);
            Assert.AreEqual("last", unique["A"].String);
            Assert.AreEqual(0, array_diff_key(null, source, source).Count);
            Assert.AreEqual(0, array_intersect_key(null, source, new PhpArray()).Count);
        }

        [TestMethod]
        public void NumericKeysCompareAsStringsInBothDirections()
        {
            var raw = new PhpArray { [new IntStringKey("1")] = "one", ["01"] = "leading" };
            var integers = new PhpArray { [1] = "number" };
            Assert.AreEqual("one", array_intersect_key(null, raw, integers)[new IntStringKey("1")].String);
            Assert.AreEqual("number", array_intersect_key(null, integers, raw)[1].String);
            var diff = array_diff_key(null, raw, integers);
            Assert.AreEqual(1, diff.Count);
            Assert.AreEqual("leading", diff["01"].String);
        }

        [TestMethod]
        public void CopiesNestedValuesAndKeepsExplicitReferences()
        {
            var source = new PhpArray { [0] = new PhpArray { [0] = 1 } };
            var alias = PhpAlias.Create(5);
            source.SetItemAlias(new IntStringKey(1), alias);
            var result = array_diff_key(null, source, new PhpArray());
            result[0].Array[0] = 2;
            result.SetItemValue(new IntStringKey(1), 6);
            Assert.AreEqual(1L, source[0].Array[0].Long);
            Assert.AreEqual(6L, alias.Value.Long);
        }
    }
}
