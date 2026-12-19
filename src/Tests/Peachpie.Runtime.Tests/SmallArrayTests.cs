using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Pchp.Core;

namespace Peachpie.Runtime.Tests
{
    [TestClass]
    public class SmallArrayTests
    {
        [TestMethod]
        public void SmallArraysGrowFromPackedToMixedAndKeepInsertionOrder()
        {
            for (int capacity = 0; capacity <= 8; capacity++)
            {
                var array = new PhpArray(capacity);
                array.Add("first");
                array["name"] = "second";
                for (int i = 1; i <= 32; i++)
                {
                    array.Add((PhpValue)i);
                }

                Assert.AreEqual(34, array.Count);
                Assert.AreEqual("first", array[0].String);
                Assert.AreEqual("second", array["name"].String);
                int index = 0;
                foreach (var pair in array)
                {
                    if (index >= 2)
                    {
                        Assert.AreEqual(index - 1L, pair.Key.Integer);
                        Assert.AreEqual(index - 1L, pair.Value.Long);
                    }
                    index++;
                }
                Assert.AreEqual(array.Count, index);
            }
        }

        [TestMethod]
        public void CopyPreservesCollisionsAndDeletedSlotsAndSeparatesNestedWrites()
        {
            var array = new PhpArray(1);
            array[8] = "first";
            array[16] = "removed";
            array[24] = "last";
            array["nested"] = new PhpArray(1) { "original" };
            array.Remove(new IntStringKey(16));

            var copy = array.DeepCopy();
            ((PhpArray)copy.EnsureItemArray(new IntStringKey("nested")))[0] = "changed";
            Assert.AreEqual("original", array["nested"].Array[0].String);
            Assert.AreEqual("changed", copy["nested"].Array[0].String);
            Assert.AreEqual("first", copy[8].String);
            Assert.AreEqual("last", copy[24].String);
            Assert.IsTrue(copy[16].IsNull);
            copy.Add("appended");
            Assert.AreEqual("appended", copy[25].String);
            Assert.AreEqual(4, copy.Count);
            Assert.AreEqual(3, array.Count);
        }

        [TestMethod]
        public void SingleEntryArraysAllocateLessThanEightEntryArrays()
        {
            static long Measure(int capacity)
            {
                long before = GC.GetAllocatedBytesForCurrentThread();
                for (int i = 0; i < 100; i++)
                {
                    GC.KeepAlive(new PhpArray(capacity) { "value" });
                }
                return GC.GetAllocatedBytesForCurrentThread() - before;
            }

            Measure(1);
            Assert.IsTrue(Measure(1) < Measure(8));
        }
    }
}
