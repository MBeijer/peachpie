using System.IO;
using System.Linq;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Pchp.Core;
using Pchp.Library;

namespace Peachpie.Runtime.Tests
{
    [TestClass]
    public class DelegateScriptTests
    {
        [TestMethod]
        public void ReadDelegateMetadataWithoutExecutingIt()
        {
            const string path = "virtual/metadata.php";
            var bytes = Encoding.UTF8.GetBytes("header");
            Context.DeclareScript(path, (ctx, locals, instance, self) => 123, bytes);
            bytes[0] = 0;
            using var context = Context.CreateConsole(string.Empty);
            var fullPath = Path.Combine(context.RootPath, path);
            Assert.AreEqual(6L, PhpPath.filesize(context, fullPath));
            Assert.AreEqual("header", PhpPath.file_get_contents(context, null, fullPath).ToString());
            Assert.AreEqual("ead", PhpPath.file_get_contents(context, null, fullPath, offset: 1, maxLength: 3).ToString());
            Assert.IsFalse(context.GetIncludedScripts().Any(s => s.Path == path));
            Assert.AreEqual(123L, context.Include(context.RootPath, path, once: true, throwOnError: true).ToLong());
        }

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
