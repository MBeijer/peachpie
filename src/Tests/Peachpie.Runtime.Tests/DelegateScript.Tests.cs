using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Pchp.Core;

namespace Peachpie.Runtime.Tests
{
    [TestClass]
    public class DelegateScriptTests
    {
        [TestMethod]
        public void IncludeOnceTracksDelegateEntryPerContext()
        {
            const string path = "delegate-script.php";
            int calls = 0;
            Context.DeclareScript(path, (ctx, locals, instance, self) =>
            {
                calls++;
                Assert.IsTrue(ctx.GetIncludedScripts().Any(s => s.Path == path));
                ctx.Include(ctx.RootPath, path, once: true, throwOnError: true);
                return 42;
            });

            for (int i = 0; i < 2; i++)
            {
                using var ctx = Context.CreateConsole(string.Empty);
                Assert.AreEqual(42L, ctx.Include(ctx.RootPath, path, once: true, throwOnError: true).ToLong());
                ctx.Include(ctx.RootPath, path, once: true, throwOnError: true);
                Assert.AreEqual(42L, ctx.Include(ctx.RootPath, path, once: false, throwOnError: true).ToLong());
                Assert.AreEqual(2 * (i + 1), calls);
            }
        }
    }
}
