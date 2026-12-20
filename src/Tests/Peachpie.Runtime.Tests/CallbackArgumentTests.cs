using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Pchp.Core;
using static Pchp.Library.Standard.Functions;

namespace Peachpie.Runtime.Tests
{
    [TestClass]
    public class CallbackArgumentTests
    {
        [TestMethod]
        public void CallerArgumentsAreCapturedBeforeFirstRead()
        {
            for (int fixedCount = 1; fixedCount <= 4; fixedCount++)
            for (int extra = 0; extra <= 5; extra++)
            {
                var alias = PhpAlias.Create(1L);
                var tail = new PhpValue[extra];
                for (int i = 0; i < extra; i++) tail[i] = fixedCount + i;

                var snapshot = new PhpArgumentSnapshot(fixedCount, tail);
                snapshot.Set(0, PhpValue.Create(alias));
                for (int i = 1; i < fixedCount; i++) snapshot.Set(i, i);
                Array.Clear(tail);
                alias.Value = 42L;

                var values = snapshot.GetArray();
                Assert.AreEqual(fixedCount + extra, values.Length);
                Assert.AreSame(alias, values[0].Alias);
                Assert.AreEqual(42L, values[0].Alias.Value.Long);
                for (int i = 1; i < values.Length; i++) Assert.AreEqual((long)i, values[i].Long);
                Assert.AreSame(values, snapshot.GetArray());
            }
        }

        [TestMethod]
        public void UnreadShortCallerArgumentsDoNotAllocate()
        {
            PhpValue[] tail = [3L, 4L];
            var snapshot = new PhpArgumentSnapshot(2, tail);
            snapshot.Set(0, 1L);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 100; i++)
            {
                snapshot = new PhpArgumentSnapshot(2, tail);
                snapshot.Set(0, i);
                snapshot.Set(1, 2L);
            }
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.AreEqual(0L, allocated);
            Assert.AreEqual(99L, snapshot.GetArray()[0].Long);
        }

        [TestMethod]
        public void ArgumentsAreSnapshotsInInsertionOrderAndKeepReferences()
        {
            using var ctx = Context.CreateEmpty();
            for (int count = 2; count <= 8; count++)
            {
                var alias = PhpAlias.Create(5L);
                var args = new PhpArray();
                args["first"] = "before";
                args[9] = "removed";
                args[7] = PhpValue.Create(alias);
                args.Remove(new IntStringKey(9));
                for (int i = 2; i < count; i++) args.Add((PhpValue)i);

                var callback = PhpCallback.Create((_, values) =>
                {
                    args["first"] = "after";
                    Assert.AreEqual("before", values[0].String);
                    Assert.AreSame(alias, values[1].Alias);
                    values[1].Alias.Value = 42L;
                    for (int i = 2; i < values.Length; i++) Assert.AreEqual((long)i, values[i].Long);
                    return values.Length;
                });

                Assert.AreEqual((long)count, call_user_func_array(ctx, callback, args).Long);
                Assert.AreEqual(42L, alias.Value.Long);
            }
        }

        [TestMethod]
        public void SmallSpanCallbacksAvoidArgumentArrayAllocations()
        {
            using var ctx = Context.CreateEmpty();
            var callback = PhpCallback.Create((_, values) => values.Length);
            var args = new PhpArray();
            for (int count = 0; count <= 4; count++)
            {
                Assert.AreEqual((long)count, call_user_func_array(ctx, callback, args).Long);
                long before = GC.GetAllocatedBytesForCurrentThread();
                for (int i = 0; i < 1000; i++) call_user_func_array(ctx, callback, args);
                Assert.AreEqual(0L, GC.GetAllocatedBytesForCurrentThread() - before);
                args.Add((PhpValue)count);
            }
        }
    }
}
