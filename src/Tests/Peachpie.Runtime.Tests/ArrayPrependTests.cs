using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Pchp.Core;
using static Pchp.Library.Standard.Arrays;

namespace Peachpie.Runtime.Tests
{
    [TestClass]
    public class ArrayPrependTests
    {
        [TestMethod]
        public void NumericListsStayPackedAcrossInPlaceShiftsAndGrowth()
        {
            for (int length = 0; length <= 16; length++)
            {
                for (int added = 1; added <= 9; added++)
                {
                    var table = new OrderedDictionary();
                    var items = new PhpArray(table);
                    var prefix = new PhpValue[added];
                    for (int i = 0; i < added; i++) prefix[i] = i;
                    for (int i = 0; i < length; i++) items.Add((PhpValue)(added + i));

                    Assert.AreEqual(added + length, array_unshift(items, prefix));
                    Assert.IsTrue(table.IsPacked);
                    items.Add((PhpValue)(added + length));
                    for (int i = 0; i <= added + length; i++)
                    {
                        Assert.AreEqual((long)i, items[i].Long);
                    }
                }
            }
        }

        [TestMethod]
        public void MixedKeysAndHolesSurvivePrependingToSharedTable()
        {
            var original = new PhpArray(4) { ["a"] = "first", [17] = "drop", [-2] = "keep", ["b"] = "last" };
            original.Remove(new IntStringKey(17));
            var items = original.DeepCopy();
            items.IntrinsicEnumerator.MoveLast();
            Assert.AreEqual(5, array_unshift(items, "zero", "one"));
            Assert.AreEqual("zero", items.IntrinsicEnumerator.CurrentValue.String);
            Assert.AreEqual("one", items[1].String);
            Assert.AreEqual("first", items["a"].String);
            Assert.AreEqual("keep", items[2].String);
            Assert.AreEqual("last", items["b"].String);
            items.Add("next");
            Assert.AreEqual("next", items[3].String);
            Assert.AreEqual(3, original.Count);
            Assert.AreEqual("keep", original[-2].String);
            Assert.IsFalse(items.ContainsKey(new IntStringKey(-2)));
            Assert.IsFalse(items.ContainsKey(new IntStringKey(17)));
        }

        [TestMethod]
        public void InPlacePrependNeedsNoIndexAllocation()
        {
            var items = new PhpArray(8) { "last" };
            var prefix = new PhpValue[] { "first", "second" };
            array_unshift(items, prefix);
            var before = GC.GetAllocatedBytesForCurrentThread();
            array_unshift(items, prefix);
            Assert.AreEqual(0L, GC.GetAllocatedBytesForCurrentThread() - before);
        }
    }
}
