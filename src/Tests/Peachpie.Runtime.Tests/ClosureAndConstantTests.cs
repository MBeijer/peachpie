using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Pchp.Core;

namespace Peachpie.Runtime.Tests
{
    [TestClass]
    public class ClosureAndConstantTests
    {
        private static Closure Build(Context ctx, string method, PhpArray captures)
        {
            var handle = typeof(ClosureAndConstantTests).GetMethod(method).MethodHandle;
            var routine = Operators.AnonymousRoutine(method, handle);
            return Operators.BuildClosure(ctx, routine, null, default, null, PhpArray.Empty, captures);
        }

        public static long Digits(Closure self, long x, long y, long z, long w = 0)
            => 1000 * x + 100 * y + 10 * z + w;

        public static long Recurse(Closure self, long step, long remaining)
            => remaining == 0 ? 0 : step + self.__invoke(remaining - 1).Long;

        [TestMethod]
        public void CapturesPrecedeArgumentsAtTheLocalBufferBoundary()
        {
            using var ctx = Context.CreateEmpty();
            var closure = Build(ctx, nameof(Digits), new PhpArray { ["first"] = 1, ["second"] = 2 });
            Assert.AreEqual(1230L, closure.__invoke(3).Long);
            Assert.AreEqual(1234L, closure.__invoke(3, 4).Long);
            Assert.AreEqual(1250L, closure.__invoke(5).Long);
            Assert.AreEqual(6780L, Build(ctx, nameof(Digits), PhpArray.Empty).__invoke(6, 7, 8).Long);
        }

        [TestMethod]
        public void RecursiveClosureKeepsItsOwnCapturedArguments()
        {
            using var ctx = Context.CreateEmpty();
            var closure = Build(ctx, nameof(Recurse), new PhpArray { ["step"] = 3 });
            Assert.AreEqual(30L, closure.__invoke(10).Long);
        }

        [TestMethod]
        public void ConstantSlotsDistinguishMissingNullAndContextDependentValues()
        {
            using var first = Context.CreateEmpty();
            using var second = Context.CreateEmpty();
            const string local = "PEACHPIE_TEST_LOCAL_VALUE";
            Assert.IsTrue(first.DefineConstant(local, PhpValue.Null));
            Assert.IsTrue(first.TryGetConstant(local, out var value));
            Assert.IsTrue(value.IsNull);
            Assert.IsFalse(second.TryGetConstant(local, out _));
            Assert.IsTrue(second.DefineConstant(local, 27));
            int index = 0;
            Assert.AreEqual(27L, Operators.ReadConstant(second, local, ref index).Long);
            Assert.IsTrue(Operators.ReadConstant(first, local, ref index).IsNull);

            const string app = "PEACHPIE_TEST_GLOBAL_VALUE";
            Context.ConstsMap.DefineAppConstant(app, 42, false, null);
            Assert.IsTrue(second.TryGetConstant(app, out var global));
            Assert.AreEqual(42L, global.Long);
            Assert.IsFalse(second.TryGetConstant("PEACHPIE_TEST_UNDEFINED", out _));
        }
    }
}
