using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Pchp.Core;
using Pchp.Core.Reflection;

namespace Peachpie.Runtime.Tests
{
    [TestClass]
    public class TypeAliasTests
    {
        [TestMethod]
        public async Task ConcurrentAliasesKeepTheirRequestLocalBindings()
        {
            const int workers = 8;
            var names = Enumerable.Range(0, 64).Select(_ => "Alias_" + Guid.NewGuid().ToString("N")).ToArray();
            var types = new[] { typeof(stdClass).GetPhpTypeInfo(), typeof(PhpArray).GetPhpTypeInfo() };
            using var barrier = new Barrier(workers);

            var tasks = Enumerable.Range(0, workers).Select(worker => Task.Factory.StartNew(() =>
            {
                using var ctx = Context.CreateEmpty();
                var type = types[worker % types.Length];
                foreach (var name in names)
                {
                    if (!barrier.SignalAndWait(TimeSpan.FromSeconds(10)))
                        Assert.Fail("Timed out synchronizing alias registrations.");

                    // All requests share a case-insensitive name, but each can alias a different class.
                    ctx.DeclareType(type, worker % 2 == 0 ? name : name.ToUpperInvariant());
                }

                foreach (var name in names)
                    Assert.AreSame(type, ctx.GetDeclaredType(name));
            }, TaskCreationOptions.LongRunning)).ToArray();

            await Task.WhenAll(tasks);
            using var other = Context.CreateEmpty();
            foreach (var name in names)
                Assert.IsNull(other.GetDeclaredType(name));
        }
    }
}
