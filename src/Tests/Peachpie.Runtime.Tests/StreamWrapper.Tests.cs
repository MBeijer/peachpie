using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Pchp.Core;
using Pchp.Library;
using Pchp.Library.Streams;

namespace Peachpie.Runtime.Tests
{
    [TestClass]
    public class StreamWrapperTests
    {
        [TestMethod]
        public void FileChecksSeeCreationChangesAndRemovalInOneRequest()
        {
            using var ctx = Context.CreateConsole(string.Empty);
            var root = System.IO.Directory.CreateTempSubdirectory();
            try
            {
                var path = Path.Combine(root.FullName, "résumé.dat");
                Assert.IsNull(PhpPath.realpath(ctx, path));
                Assert.IsFalse(PhpPath.is_file(ctx, path));
                Assert.IsFalse(PhpPath.is_readable(ctx, path));
                File.WriteAllBytes(path, new byte[7]);
                Assert.AreEqual(path, PhpPath.realpath(ctx, Path.Combine(root.FullName, ".", "résumé.dat")));
                Assert.IsTrue(PhpPath.is_file(ctx, path));
                Assert.IsTrue(PhpPath.is_readable(ctx, path));
                Assert.IsFalse(PhpPath.is_dir(ctx, path));
                Assert.AreEqual(7L, PhpPath.filesize(ctx, path));
                Assert.IsFalse(PhpPath.is_readable(ctx, Path.Combine(path, "child")));
                File.WriteAllBytes(path, new byte[11]);
                Assert.AreEqual(11L, PhpPath.filesize(ctx, path));
                File.Delete(path);
                Assert.IsNull(PhpPath.realpath(ctx, path));
                Assert.IsFalse(PhpPath.is_readable(ctx, path));
                System.IO.Directory.CreateDirectory(path);
                Assert.AreEqual(path, PhpPath.realpath(ctx, path + Path.DirectorySeparatorChar));
                Assert.IsFalse(PhpPath.is_file(ctx, path));
                Assert.IsTrue(PhpPath.is_dir(ctx, path));
            }
            finally { root.Delete(true); }
        }

        [TestMethod]
        public void UnixStatPreservesLinkMetadataWhenTheTargetDisappears()
        {
            if (OperatingSystem.IsWindows()) return;

            using var ctx = Context.CreateConsole(string.Empty);
            var root = System.IO.Directory.CreateTempSubdirectory();
            try
            {
                var target = Path.Combine(root.FullName, "target");
                var link = Path.Combine(root.FullName, "link");
                File.WriteAllBytes(target, new byte[3]);
                File.CreateSymbolicLink(link, "target");
                Assert.IsTrue(PhpPath.is_file(ctx, link));
                var before = PhpPath.lstat(ctx, link);
                Assert.AreEqual(6L, before["size"].ToLong());
                File.Delete(target);
                var after = PhpPath.lstat(ctx, link);
                Assert.AreEqual(before["mode"].ToLong(), after["mode"].ToLong());
                Assert.AreEqual(6L, after["size"].ToLong());
            }
            finally { root.Delete(true); }
        }

        [TestMethod]
        public void ConcurrentRegistrationHasOneWinnerPerScheme()
        {
            var prefix = "test" + Guid.NewGuid().ToString("N");
            var winners = new StreamWrapper[64];
            var registrations = new int[winners.Length];
            Parallel.For(0, winners.Length * 16, i =>
            {
                int index = i % winners.Length;
                var wrapper = new HttpStreamWrapper(prefix + index);
                if (StreamWrapper.RegisterSystemWrapper(wrapper))
                {
                    Interlocked.Increment(ref registrations[index]);
                    winners[index] = wrapper;
                }

                Assert.IsNotNull(Context.GetGlobalStreamWrapper(wrapper.Scheme));
                if (index == 0)
                    CollectionAssert.Contains(Context.GetGlobalStreamWrappers().ToArray(), wrapper.Scheme);
            });

            for (int i = 0; i < winners.Length; i++)
            {
                Assert.AreEqual(1, registrations[i]);
                Assert.AreSame(winners[i], Context.GetGlobalStreamWrapper(prefix + i));
            }
        }

        [TestMethod]
        public void ExplicitReplacementRemainsLazyAndDoesNotInvalidateEnumeration()
        {
            var scheme = "test" + Guid.NewGuid().ToString("N");
            Assert.IsTrue(StreamWrapper.RegisterSystemWrapper(new HttpStreamWrapper(scheme)));
            using var schemes = Context.GetGlobalStreamWrappers().GetEnumerator();
            Assert.IsTrue(schemes.MoveNext());
            var replacement = new Lazy<Context.IStreamWrapper, string>(() => new HttpStreamWrapper(scheme), scheme);
            Context.RegisterGlobalStreamWrapper(replacement);
            Assert.IsFalse(replacement.IsValueCreated);
            Assert.IsTrue(StreamWrapper.RegisterSystemWrapper(new HttpStreamWrapper(scheme + "other")));
            while (schemes.MoveNext()) { }
            Assert.AreSame(replacement.Value, Context.GetGlobalStreamWrapper(scheme));
        }

        [TestMethod]
        public void NullFactoryCannotOverwriteAnExplicitRegistration()
        {
            var scheme = "test" + Guid.NewGuid().ToString("N");
            var replacement = new HttpStreamWrapper(scheme);
            Context.RegisterGlobalStreamWrapper(new Lazy<Context.IStreamWrapper, string>(() =>
            {
                Context.RegisterGlobalStreamWrapper(new Lazy<Context.IStreamWrapper, string>(() => replacement, scheme));
                return null;
            }, scheme));

            Assert.IsFalse(Context.TryRegisterGlobalStreamWrapper(scheme, new HttpStreamWrapper(scheme), out var registered));
            Assert.AreSame(replacement, registered);
            Assert.AreSame(replacement, Context.GetGlobalStreamWrapper(scheme));
        }

        [TestMethod]
        public async Task ParallelRequestsReadTheirOwnInput()
        {
            const string path = "stream-input.test";
            Context.DeclareScript(path, (ctx, locals, instance, self) =>
            {
                var body = PhpPath.file_get_contents(ctx, null, "php://input");
                ctx.OutputStream.Write(body.ToBytes(ctx));
                return PhpValue.Null;
            });

            await using var web = WebApplication.CreateBuilder().Build();
            var handle = new ApplicationBuilder(web.Services).UsePhp().Build();
            await Task.WhenAll(Enumerable.Range(0, 64).Select(async i =>
            {
                var payload = Encoding.UTF8.GetBytes($"request-{i}");
                using var input = new MemoryStream(payload);
                using var output = new MemoryStream();
                var http = new DefaultHttpContext { RequestServices = web.Services };
                http.Connection.RemoteIpAddress = System.Net.IPAddress.Loopback;
                http.Request.Host = new HostString("localhost");
                http.Request.Path = "/" + path;
                http.Request.Method = "POST";
                http.Request.ContentType = "application/octet-stream";
                http.Request.ContentLength = payload.Length;
                http.Request.Body = input;
                http.Response.Body = output;
                await handle(http);
                CollectionAssert.AreEqual(payload, output.ToArray());
            }));
        }
    }
}
