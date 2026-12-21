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
        public void VirtualFilesAndDirectoriesResolveWithoutRunningScripts()
        {
            using var ctx = Context.CreateConsole(string.Empty);
            var folder = Path.Combine("virtual", "registered");
            var directory = Path.Combine(ctx.RootPath, folder);
            var path = Path.Combine(directory, "first.inc");
            var calls = 0;
            Context.DeclareScript(Path.Combine(folder, "first.inc"), (c, l, o, h) => ++calls);
            Context.DeclareScript(Path.Combine(folder, "second.inc"), (c, l, o, h) => ++calls);

            Assert.IsTrue(PhpPath.file_exists(ctx, path));
            Assert.AreEqual(path, PhpPath.realpath(ctx, path));
            Assert.IsNull(PhpPath.realpath(ctx, path + ".missing"));
            Assert.IsTrue(PhpPath.file_exists(ctx, directory));
            Assert.IsTrue(PhpPath.is_file(ctx, path));
            Assert.IsTrue(PhpPath.is_readable(ctx, path));
            Assert.IsTrue(PhpPath.is_readable(ctx, directory));
            Assert.IsFalse(PhpPath.is_file(ctx, directory));
            Assert.IsTrue(PhpPath.is_dir(ctx, directory));
            Assert.IsTrue(Context.HasScriptsInDirectory(ctx.RootPath, folder));
            Assert.IsTrue(Context.TryGetScriptsInDirectory(ctx.RootPath, directory, out var scripts));
            CollectionAssert.AreEquivalent(new[] { "first.inc", "second.inc" }, scripts.Select(s => Path.GetFileName(s.Path)).ToArray());
            Assert.IsFalse(PhpPath.file_exists(ctx, path + ".missing"));
            Assert.IsFalse(Context.HasScriptsInDirectory(ctx.RootPath, path));
            Assert.IsTrue(Context.TryGetDeclaredScript(@"virtual\registered\first.inc").IsValid);
            Assert.AreEqual(0, calls);
        }

        [TestMethod]
        public void RootedScriptLookupRequiresDirectoryBoundary()
        {
            var root = Path.Combine(System.IO.Directory.GetCurrentDirectory(), "app");
            const string name = "root-boundary.inc";
            Context.DeclareScript(name, (c, l, o, h) => 1);
            var absolute = Path.Combine(root, name);
            Assert.IsTrue(Context.TryResolveScript(root, absolute).IsValid);
            Assert.IsTrue(Context.TryResolveScript(root + Path.DirectorySeparatorChar, absolute).IsValid);
            Assert.IsFalse(Context.TryResolveScript(root, root + "-" + name).IsValid);
            Assert.IsFalse(Context.TryResolveScript(root, Path.Combine(root, "..", "app-" + name)).IsValid);
        }

        [TestMethod]
        public void FileExistenceTracksPhysicalChangesImmediately()
        {
            using var ctx = Context.CreateConsole(string.Empty);
            var path = Path.GetTempFileName();
            try
            {
                Assert.IsTrue(PhpPath.file_exists(ctx, path));
                Assert.IsTrue(PhpPath.file_exists(ctx, Path.GetDirectoryName(path)));
                Assert.IsFalse(PhpPath.file_exists(ctx, path + Path.DirectorySeparatorChar));
            }
            finally
            {
                File.Delete(path);
            }

            Assert.IsFalse(PhpPath.file_exists(ctx, path));
        }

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
