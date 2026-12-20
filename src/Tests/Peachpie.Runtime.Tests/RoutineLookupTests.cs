using System;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Pchp.Core;
using Pchp.Core.Reflection;

namespace Peachpie.Runtime.Tests
{
    [TestClass]
    public class RoutineLookupTests
    {
        [TestMethod]
        public void FunctionSlotsResolveInTheCallingContext()
        {
            const string name = @"LookupTests\Fetch";
            using var first = Context.CreateEmpty();
            using var second = Context.CreateEmpty();
            Assert.IsNull(first.GetDeclaredFunction(name));
            first.DeclareFunction(name, (Func<int>)(() => 12));
            var routine = first.GetDeclaredFunction(name);
            Assert.IsNotNull(routine);
            Assert.AreSame(routine, first.GetDeclaredFunction(@"\" + name));
            Assert.AreSame(routine, first.GetDeclaredFunction(@"\lookuptests\FETCH"));
            Assert.IsNull(first.GetDeclaredFunction(@"\\LookupTests\Fetch"));
            Assert.IsNull(second.GetDeclaredFunction(name));
            second.DeclareFunction(@"LOOKUPTESTS\fetch", (Func<int>)(() => 34));
            Assert.AreEqual(12L, first.Call(@"LOOKUPTESTS\fetch").ToLong());
            Assert.AreEqual(34L, second.Call(name).ToLong());
            Assert.IsNull(first.GetDeclaredFunction(""));
            Assert.IsNull(first.GetDeclaredFunction(@"\"));
        }

        [TestMethod]
        public void ParallelDeclarationsDoNotShareTargets()
        {
            Parallel.For(0, 64, i =>
            {
                using var ctx = Context.CreateEmpty();
                ctx.DeclareFunction(@"LookupTests\ParallelTarget", (Func<int>)(() => i));
                Assert.AreEqual((long)i, ctx.Call(@"\LookupTests\ParallelTarget").ToLong());
            });
        }

        [TestMethod]
        public void ByRefTypesUseTheirElementMetadata()
        {
            var type = typeof(PhpArray);
            Assert.AreSame(type.GetPhpTypeInfo(), type.MakeByRefType().GetPhpTypeInfo());
            Assert.AreSame(type.GetPhpTypeInfo(), PhpTypeInfoExtension.GetPhpTypeInfo<PhpArray>());
            Assert.ThrowsException<ArgumentNullException>(() => ((Type)null).GetPhpTypeInfo());
        }
    }
}
