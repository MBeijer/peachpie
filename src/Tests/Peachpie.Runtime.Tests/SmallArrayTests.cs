using System;
using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Pchp.Core;

namespace Peachpie.Runtime.Tests
{
    [TestClass]
    public class SmallArrayTests
    {
        [TestMethod]
        public void GrowingIndexedArraysSeparatesCollisionsAcrossDeletedAndUnusedSlots()
        {
            // These share one chain at four slots. After growth, the chain
            // heads include a deleted bucket and slots beyond the last entry.
            var source = new PhpArray(4) { [1] = "one", [5] = "five", [9] = "nine", [13] = "thirteen" };
            Assert.IsTrue(source.Remove(new IntStringKey(5)));
            var copy = source.DeepCopy();
            copy.SetItemValue(new IntStringKey(17), "copy");
            Assert.IsTrue(source[17].IsNull);
            source[17] = "original";

            foreach (var array in new[] { source, copy })
            {
                Assert.IsTrue(array[5].IsNull);
                for (int i = 0; i < 16; i++) array[32 + i] = i;
                Assert.AreEqual("one", array[1].String);
                Assert.AreEqual("nine", array[9].String);
                Assert.AreEqual("thirteen", array[13].String);
                var values = array.GetValues();
                Assert.AreEqual("one", values[0].String);
                Assert.AreEqual("nine", values[1].String);
                Assert.AreEqual("thirteen", values[2].String);
                array.AddValue("last");
                Assert.AreEqual("last", array[48].String);
            }
            Assert.AreEqual("copy", copy[17].String);
            Assert.AreEqual("original", source[17].String);
        }

        [TestMethod]
        public void IndexedGrowthAvoidsAnIntermediateAllocation()
        {
            static long Measure(int capacity)
            {
                long before = GC.GetAllocatedBytesForCurrentThread();
                for (int i = 0; i < 100; i++)
                {
                    var array = new PhpArray(capacity);
                    for (int j = 0; j < 16; j++) array[1 + j] = j;
                    GC.KeepAlive(array);
                }
                return GC.GetAllocatedBytesForCurrentThread() - before;
            }

            Measure(4);
            Measure(8);
            Assert.IsTrue(Measure(4) < Measure(8));
        }

        [TestMethod]
        public void RepackedTablesDropOldChainsBeforeIndexingAgain()
        {
            var array = new PhpArray(16) { [15] = 3, [31] = 2, [47] = 1 };
            var compare = Comparer<KeyValuePair<IntStringKey, PhpValue>>.Create((x, y) => x.Value.Long.CompareTo(y.Value.Long));
            OrderedDictionary.Sort(array.Count, new[] { array }, new[] { compare });
            Assert.AreEqual(1L, array[0].Long);
            Assert.AreEqual(3L, array[2].Long);

            var copy = array.DeepCopy();
            array[16] = 4;
            Assert.IsFalse(array.ContainsKey(new IntStringKey(15)));
            Assert.AreEqual(1L, array[0].Long);
            Assert.AreEqual(4L, array[16].Long);
            Assert.IsTrue(copy.Remove(new IntStringKey(1)));
            Assert.IsFalse(copy.ContainsKey(new IntStringKey(31)));
            Assert.IsFalse(copy.ContainsKey(new IntStringKey(16)));
            Assert.AreEqual(3L, copy[2].Long);
        }

        [TestMethod]
        public void CollidingKeysSurviveGrowthRemovalAndReuseOfSlotZero()
        {
            var table = new OrderedDictionary(3);
            for (int i = 0; i < 17; i++) table[i * 64] = i;
            Assert.IsTrue(table.Remove(0));
            Assert.IsTrue(table.Remove(8 * 64));
            Assert.IsTrue(table.Remove(16 * 64));
            table.AddFirst(32 * 64, "first");
            table[33 * 64] = "last";
            Assert.AreEqual("first", table[32 * 64].String);
            Assert.AreEqual("last", table[33 * 64].String);
            for (int i = 1; i < 16; i++)
            {
                if (i == 8) Assert.IsFalse(table.ContainsKey(i * 64));
                else Assert.AreEqual((long)i, table[i * 64].Long);
            }
            Assert.AreEqual(16, table.Count);
        }

        [TestMethod]
        public void SizedArraysCanReserveFewerBucketsThanTheHashCapacity()
        {
            static long Measure(int capacity, int count)
            {
                var before = GC.GetAllocatedBytesForCurrentThread();
                for (int i = 0; i < 100; i++)
                {
                    var array = new PhpArray(capacity);
                    for (int j = 0; j < count; j++) array.AddValue(j);
                    GC.KeepAlive(array);
                }
                return GC.GetAllocatedBytesForCurrentThread() - before;
            }

            Measure(17, 17);
            Measure(32, 17);
            Assert.IsTrue(Measure(17, 17) < Measure(32, 17));
            // Near a power of two, leave space for the next append.
            Assert.IsTrue(Measure(127, 128) <= Measure(128, 128));
        }

        [TestMethod]
        public void SizedArraysGrowAcrossHashBoundariesWithoutLosingCollisions()
        {
            // These keys keep colliding as the six-bucket table grows.
            var source = new PhpArray(6);
            for (int i = 0; i < 6; i++) source[7 + i * 32] = i;
            source.Remove(new IntStringKey(39));
            var updated = source.DeepCopy();
            updated[71] = 100;
            Assert.AreEqual(2L, source[71].Long);
            Assert.AreEqual(100L, updated[71].Long);

            var shared = source.DeepCopy();
            foreach (var array in new[] { shared, source })
            {
                for (int i = 6; i < 18; i++)
                {
                    array[7 + i * 32] = i;
                    Assert.IsFalse(array.ContainsKey(new IntStringKey(39)));
                    for (int j = 0; j <= i; j++)
                        if (j != 1) Assert.AreEqual((long)j, array[7 + j * 32].Long);
                }
                array.AddValue("last");
                Assert.AreEqual("last", array[7 + 17 * 32 + 1].String);
            }
            Assert.AreEqual(5, updated.Count);
        }

        [TestMethod]
        public void ChainHeadsSurviveHolesUnusedSlotsAndCopyOnWrite()
        {
            var source = new PhpArray(8);
            source[7] = "seven";
            source[8] = "eight";
            source[16] = "sixteen";
            source[15] = "fifteen";

            // Slot zero indexes 8 and 16 even after deleting 7. Slot seven
            // indexes 15 even though no entry has ever occupied that slot.
            Assert.IsTrue(source.Remove(new IntStringKey(7)));
            var copy = source.DeepCopy();
            copy[8] = "changed";
            Assert.AreEqual("fifteen", copy[15].String);
            Assert.AreEqual("sixteen", copy[16].String);
            Assert.AreEqual(3, copy.Count);
            Assert.IsTrue(copy.Remove(new IntStringKey(16)));
            Assert.AreEqual("changed", copy[8].String);
            for (int i = 4; i <= 8; i++) copy[i + 32] = i;
            Assert.AreEqual("fifteen", copy[15].String);
            Assert.AreEqual("changed", copy[8].String);
            Assert.IsFalse(copy.ContainsKey(new IntStringKey(16)));
            Assert.AreEqual("eight", source[8].String);
            Assert.AreEqual("sixteen", source[16].String);
            Assert.AreEqual("fifteen", source[15].String);
        }

        [TestMethod]
        public void IndexedArraysUseTheSameStorageAsPackedArrays()
        {
            static long Measure(int capacity, int offset)
            {
                var before = GC.GetAllocatedBytesForCurrentThread();
                for (int i = 0; i < 100; i++)
                {
                    var array = new PhpArray(capacity);
                    for (int j = 0; j < capacity; j++) array[j + offset] = j;
                    GC.KeepAlive(array);
                }
                return GC.GetAllocatedBytesForCurrentThread() - before;
            }

            Measure(4, 0);
            Measure(4, 1);
            foreach (int capacity in new[] { 1, 3, 4, 6, 8, 24, 128 })
                Assert.AreEqual(Measure(capacity, 0), Measure(capacity, 1));
        }

        [TestMethod]
        public void ReorderingAndSplicingMaintainSizedArrayIndexes()
        {
            var array = new PhpArray(5) { "a", "b", "c", "d", "e" };
            array.Reverse();
            array.Shuffle(new Random(42));
            var byKey = Comparer<KeyValuePair<IntStringKey, PhpValue>>.Create((x, y) => x.Key.CompareTo(y.Key));
            array.Sort(byKey);
            for (int i = 0; i < 5; i++) Assert.AreEqual(((char)('a' + i)).ToString(), array[i].String);

            array.Prepend("prefix", "start");
            var removed = array.ReindexAndReplace(2, 3, new PhpValue[] { "x", "y" });
            Assert.AreEqual("b", removed[0].String);
            Assert.AreEqual("d", removed[2].String);
            Assert.AreEqual("start", array["prefix"].String);
            Assert.AreEqual("y", array[2].String);
            Assert.AreEqual("e", array[3].String);
            array.AddValue("last");
            Assert.AreEqual("last", array[4].String);
        }

        [TestMethod]
        public void SetOperationsCompactSparseInputAndSupportSubsequentGrowth()
        {
            static int Key(int i) => i * 16 + 7;
            var input = new PhpArray(64);
            for (int i = 0; i < 30; i++) input[Key(i)] = i;
            for (int i = 1; i < 25; i++) input.Remove(new IntStringKey(Key(i)));

            var byKey = Comparer<KeyValuePair<IntStringKey, PhpValue>>.Create((x, y) => x.Key.CompareTo(y.Key));
            var result = input.SetOperation(SetOperations.Difference, new[] { new PhpArray { [Key(25)] = 25 } }, byKey);
            Assert.AreEqual(5, result.Count);
            Assert.IsFalse(result.ContainsKey(new IntStringKey(Key(25))));
            Assert.AreEqual(25L, input[Key(25)].Long);
            result["next"] = "value";
            result.AddValue(30);
            Assert.AreEqual(0L, result[Key(0)].Long);
            Assert.AreEqual(29L, result[Key(29)].Long);
            Assert.AreEqual(30L, result[Key(29) + 1].Long);
            Assert.AreEqual("value", result["next"].String);
        }

        [TestMethod]
        public void EmptyLiteralsAndSharedRangesDetachBeforeWriting()
        {
            var first = PhpArray.NewEmpty();
            var other = first.DeepCopy();
            first.AddRange(new[] { "one", "two" });
            other.GetItemRef(new IntStringKey("key")) = "value";
            var copy = first.DeepCopy();
            copy.AddRange(new PhpValue[] { "three" });
            Assert.AreEqual(2, first.Count);
            Assert.AreEqual("three", copy[2].String);
            Assert.AreEqual(1, other.Count);
            Assert.AreEqual("value", other["key"].String);
            Assert.AreEqual(0, PhpArray.Empty.Count);
            Assert.AreEqual(0, PhpArray.NewEmpty().Count);
        }

        [TestMethod]
        public void ConcurrentEmptyLiteralsDoNotShareWrites()
        {
            System.Threading.Tasks.Parallel.For(0, 1000, i =>
            {
                var array = PhpArray.NewEmpty();
                array.AddValue(i);
                array["key"] = i;
                Assert.AreEqual(2, array.Count);
                Assert.AreEqual((long)i, array[0].Long);
                Assert.AreEqual((long)i, array["key"].Long);
            });
            Assert.AreEqual(0, PhpArray.Empty.Count);
        }

        [TestMethod]
        public void AppendAfterUnsettingLastKeyKeepsTheGapAcrossCopies()
        {
            foreach (int length in new[] { 1, 2, 4, 17 })
            {
                var source = PhpArray.NewEmpty();
                for (int i = 0; i < length; i++) source.AddValue(i);
                Assert.IsTrue(source.Remove(new IntStringKey(length - 1)));
                var copy = source.DeepCopy();
                copy.AddValue("copy");
                source.AddValue("source");

                Assert.IsFalse(copy.ContainsKey(length - 1));
                Assert.IsFalse(source.ContainsKey(length - 1));
                Assert.AreEqual("copy", copy[length].String);
                Assert.AreEqual("source", source[length].String);
                Assert.AreEqual(length, copy.Count);
                Assert.AreEqual(length, source.Count);
            }
        }

        [TestMethod]
        public void FirstKeyedWriteToSharedEmptyTracksNextIndex()
        {
            var empty = PhpArray.NewEmpty();
            var copy = empty.DeepCopy();
            copy.SetItemValue(new IntStringKey(8), "first");
            copy.AddValue("next");
            empty.SetItemValue(new IntStringKey("name"), "value");
            empty.AddValue("zero");

            Assert.AreEqual("first", copy[8].String);
            Assert.AreEqual("next", copy[9].String);
            Assert.AreEqual("value", empty["name"].String);
            Assert.AreEqual("zero", empty[0].String);
            Assert.AreEqual(2, copy.Count);
            Assert.AreEqual(2, empty.Count);
            Assert.AreEqual(0, PhpArray.Empty.Count);
        }

        [TestMethod]
        public void GrowingSharedTableRehashesCollisionsAndPreservesHoles()
        {
            var original = new PhpArray(4) { [8] = "one", [16] = "drop", [24] = "three", ["nested"] = new PhpArray { "old" } };
            original.Remove(new IntStringKey(16));
            var copy = original.DeepCopy();
            copy.SetItemValue(new IntStringKey("added"), "four");
            copy.AddValue("five");
            ((PhpArray)copy.EnsureItemArray(new IntStringKey("nested")))[0] = "new";

            Assert.AreEqual("one", copy[8].String);
            Assert.AreEqual("three", copy[24].String);
            Assert.IsFalse(copy.ContainsKey(new IntStringKey(16)));
            Assert.AreEqual("four", copy["added"].String);
            Assert.AreEqual("five", copy[25].String);
            Assert.AreEqual("old", original["nested"].Array[0].String);
            Assert.AreEqual(3, original.Count);
            Assert.AreEqual(5, copy.Count);
        }

        [TestMethod]
        public void SharedPackedWritesKeepNumericKeysAndReferencesIndependent()
        {
            var original = new PhpArray(2) { "a", "b" };
            var appended = original.DeepCopy();
            appended.AddValue("c");
            Assert.AreEqual("c", appended[2].String);

            var keyed = original.DeepCopy();
            keyed["1"] = "changed";
            keyed["2"] = "new";
            Assert.AreEqual(3, keyed.Count);
            Assert.AreEqual("changed", keyed[1].String);
            Assert.AreEqual("new", keyed[2].String);

            var byRef = original.DeepCopy();
            byRef.GetItemRef(new IntStringKey(0)) = "updated";
            var extended = original.DeepCopy();
            extended.GetItemRef(new IntStringKey(8)) = "extra";
            Assert.AreEqual("updated", byRef[0].String);
            Assert.AreEqual("extra", extended[8].String);
            Assert.AreEqual("a", original[0].String);
            Assert.AreEqual("b", original[1].String);
            Assert.AreEqual(2, original.Count);
        }

        [TestMethod]
        public void MissingRemovalKeepsSharedTableAndClearDropsOnlyOneOwner()
        {
            var table = new OrderedDictionary();
            var original = new PhpArray(table) { ["present"] = PhpValue.Null, [10] = "ten" };
            var copy = original.DeepCopy();
            Assert.IsFalse(copy.Remove(new IntStringKey("missing")));
            Assert.IsTrue(table.IsShared);
            copy.Clear();
            Assert.IsFalse(table.IsShared);
            copy.AddValue("reset");
            Assert.AreEqual("reset", copy[0].String);
            Assert.AreEqual("ten", original[10].String);
            var second = original.DeepCopy();
            Assert.IsTrue(second.Remove(new IntStringKey("present")));
            Assert.IsTrue(original.ContainsKey(new IntStringKey("present")));
            Assert.AreEqual(1, second.Count);
        }

        [TestMethod]
        public void IdenticalScalarAssignmentsKeepSharedStorageUntilARealWrite()
        {
            var table = new OrderedDictionary();
            var original = new PhpArray(table) { true, 42, 0.0, "text", PhpValue.Null };
            var copy = original.DeepCopy();
            for (int i = 0; i < original.Count; i++)
                copy.SetItemValue(new IntStringKey(i), original[i]);

            Assert.IsTrue(table.IsShared);
            copy.SetItemValue(new IntStringKey(2), -0.0);
            Assert.IsFalse(table.IsShared);
            Assert.IsTrue(double.IsNegative(copy[2].Double));
            Assert.IsFalse(double.IsNegative(original[2].Double));
        }

        [TestMethod]
        public void SharedAssignmentsDistinguishMissingKeysTypesAndAliases()
        {
            var key = new IntStringKey("value");
            var original = new PhpArray { ["value"] = 1 };
            var copy = original.DeepCopy();
            copy.SetItemValue(key, true);
            Assert.AreEqual(PhpTypeCode.Boolean, copy[key].TypeCode);
            Assert.AreEqual(PhpTypeCode.Long, original[key].TypeCode);

            var added = original.DeepCopy();
            added.SetItemValue(new IntStringKey("missing"), PhpValue.Null);
            Assert.AreEqual(2, added.Count);
            Assert.AreEqual(1, original.Count);

            var alias = PhpAlias.Create(1);
            original.SetItemAlias(key, alias);
            var referenced = original.DeepCopy();
            referenced.SetItemValue(key, 1);
            referenced.SetItemValue(key, 2);
            Assert.AreEqual(2L, alias.Value.Long);
            Assert.AreEqual(2L, original[key].ToLong());
        }

        [TestMethod]
        public void SharedUpdatesReuseTheCorrectSlotAcrossHolesAndCollisions()
        {
            var source = new PhpArray(4) { [8] = "first", [16] = "drop", [24] = "last", [32] = "head" };
            source.Remove(new IntStringKey(16));
            var updated = source.DeepCopy();
            updated.SetItemValue(new IntStringKey(24), "changed");
            Assert.AreEqual("first", updated[8].String);
            Assert.IsFalse(updated.ContainsKey(new IntStringKey(16)));
            Assert.AreEqual("changed", updated[24].String);
            Assert.AreEqual("head", updated[32].String);
            Assert.AreEqual("last", source[24].String);
            Assert.AreEqual(3, updated.Count);

            var packed = new PhpArray { "zero" };
            var extended = packed.DeepCopy();
            extended.SetItemValue(new IntStringKey(1L << 32), "large");
            extended.AddValue("next");
            Assert.AreEqual("zero", extended[0].String);
            Assert.AreEqual("large", extended[new IntStringKey(1L << 32)].String);
            Assert.AreEqual("next", extended[new IntStringKey((1L << 32) + 1)].String);
            Assert.AreEqual(1, packed.Count);
        }

        [TestMethod]
        public void FullSharedAppendAllocatesNoMoreThanAnAlreadyReservedCopy()
        {
            static long Measure(PhpArray source)
            {
                long before = GC.GetAllocatedBytesForCurrentThread();
                for (int i = 0; i < 100; i++)
                {
                    var copy = source.DeepCopy();
                    copy.AddValue("next");
                    GC.KeepAlive(copy);
                }
                return GC.GetAllocatedBytesForCurrentThread() - before;
            }

            var full = new PhpArray(4) { "a", "b", "c", "d" };
            var reserved = new PhpArray(8) { "a", "b", "c", "d" };
            Measure(full);
            Measure(reserved);
            Assert.IsTrue(Measure(full) <= Measure(reserved));
        }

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
        public void EmptyArraysRemainIndependentAfterCopyClearAndSplice()
        {
            var array = new PhpArray();
            var copy = array.DeepCopy();
            Assert.IsTrue(copy["missing"].IsNull);
            copy[17] = "keyed";
            copy.Add("next");
            Assert.AreEqual("next", copy[18].String);
            Assert.AreEqual(0, array.Count);

            array.Prepend("name", "first");
            Assert.AreEqual("first", array["name"].String);
            array.Clear();
            array.Add("reset");
            Assert.AreEqual("reset", array[0].String);

            var removed = array.ReindexAndReplace(0, 1, Array.Empty<PhpValue>());
            Assert.AreEqual(1, removed.Count);
            Assert.AreEqual(0, array.Count);
            Assert.IsTrue(array["name"].IsNull);
            array["new"] = "value";
            Assert.AreEqual("value", array["new"].String);
            Assert.AreEqual(2, copy.Count);
        }

        [TestMethod]
        public void ShortListsAndMapsAllocateLessThanFourSlotsOnFirstWrite()
        {
            static long Measure(Func<PhpArray> create, bool keyed)
            {
                var before = GC.GetAllocatedBytesForCurrentThread();
                for (int i = 0; i < 100; i++)
                {
                    var list = create();
                    if (keyed)
                    {
                        list["a"] = i;
                        list["b"] = i + 1;
                    }
                    else
                    {
                        list.AddValue(i);
                        list.AddValue(i + 1);
                    }
                    GC.KeepAlive(list);
                }
                return GC.GetAllocatedBytesForCurrentThread() - before;
            }

            foreach (bool keyed in new[] { false, true })
            {
                Measure(PhpArray.NewEmpty, keyed);
                long reserved = Measure(() => new PhpArray(4), keyed);
                Assert.IsTrue(Measure(PhpArray.NewEmpty, keyed) < reserved);
                Assert.IsTrue(Measure(() => new PhpArray(), keyed) < reserved);
            }
        }

        [TestMethod]
        public void ShortListsPreserveKeysAndCopiesWhenGrowing()
        {
            foreach (var list in new[] { PhpArray.NewEmpty(), new PhpArray() })
            {
                list.AddValue("first");
                list.AddValue("second");
                var copy = list.DeepCopy();
                copy.AddValue("third");
                list["key"] = "named";
                list.AddValue("last");

                Assert.AreEqual("first", list[0].String);
                Assert.AreEqual("second", list[1].String);
                Assert.AreEqual("last", list[2].String);
                Assert.AreEqual("named", list["key"].String);
                Assert.AreEqual(3, copy.Count);
                Assert.AreEqual("third", copy[2].String);
                Assert.IsTrue(copy["key"].IsNull);
            }
        }

        [TestMethod]
        public void EmptyArraysDeferBucketAllocationUntilFirstWrite()
        {
            static long Measure(int capacity)
            {
                long before = GC.GetAllocatedBytesForCurrentThread();
                for (int i = 0; i < 100; i++)
                {
                    GC.KeepAlive(new PhpArray(capacity));
                }
                return GC.GetAllocatedBytesForCurrentThread() - before;
            }

            Measure(0);
            Assert.IsTrue(Measure(0) < Measure(1));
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
