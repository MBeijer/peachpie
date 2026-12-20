using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Pchp.Core;
using Pchp.Core.Reflection;

namespace Peachpie.Runtime.Tests
{
    [PhpType(@"LookupTests\Manual", "manual", 0)]
    public sealed class ManualType { }

    [PhpType(@"LookupTests\Article", "first", PhpTypeAttribute.AutoloadAllow)]
    public sealed class FirstArticle { }

    [PhpType(@"lookuptests\ARTICLE", "second", PhpTypeAttribute.AutoloadAllowNoSideEffect)]
    public sealed class SecondArticle { }

    [TestClass]
    public class AutoloadClassMapTests
    {
        private delegate byte AddType(Type type, out PhpTypeInfo info);
        private delegate bool Lookup(string name, bool onlyAllowed, out PhpTypeInfo info, out byte flag);

        [TestMethod]
        public void RestrictedLookupsRespectLaterRegistrationsAndAmbiguity()
        {
            // Exercise registration in isolation without changing the global map
            // used by other tests and their PHP contexts.
            var type = typeof(Context).Assembly.GetType("Pchp.Core.Reflection.AutoloadClassMap", throwOnError: true);
            var map = Activator.CreateInstance(type);
            var add = type.GetMethod("AddTypeNoLock").CreateDelegate<AddType>(map);
            var lookup = type.GetMethod("TryGetType").CreateDelegate<Lookup>(map);
            var names = new[] { @"LookupTests\Article", @"lookuptests\ARTICLE", @"LookupTests\article" };

            Assert.IsFalse(lookup(names[0], true, out _, out var missing));
            Assert.AreEqual((byte)0, missing);
            add(typeof(ManualType), out var manual);
            Assert.IsFalse(lookup(manual.Name, true, out _, out _));
            Assert.IsTrue(lookup(manual.Name, false, out var unrestricted, out _));
            Assert.AreSame(manual, unrestricted);

            add(typeof(FirstArticle), out var first);
            add(typeof(FirstArticle), out _);
            Assert.IsFalse(lookup(manual.Name, true, out _, out _));
            foreach (var name in names)
            {
                Assert.IsTrue(lookup(name, true, out var info, out var flag));
                Assert.AreSame(first, info);
                Assert.AreEqual(PhpTypeAttribute.AutoloadAllow, flag);
            }

            add(typeof(SecondArticle), out _);
            foreach (var name in names)
            {
                Assert.IsFalse(lookup(name, true, out var info, out var flag));
                Assert.IsNull(info);
                Assert.AreEqual((byte)(PhpTypeAttribute.AutoloadAllow | PhpTypeAttribute.AutoloadAllowNoSideEffect), flag);
            }
        }
    }
}
