using System;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Pchp.Core;

namespace Peachpie.Runtime.Tests
{
    [TestClass]
    public class RequestTimeoutTests
    {
        static DefaultHttpContext Request(IServiceProvider services, string path)
        {
            var http = new DefaultHttpContext { RequestServices = services };
            http.Connection.RemoteIpAddress = IPAddress.Loopback;
            http.Request.Path = "/" + path;
            http.Request.QueryString = new QueryString("?private=secret");
            http.Request.Method = "GET";
            http.Request.Host = new HostString("localhost");
            return http;
        }

        [TestMethod]
        public async Task TimeoutReportsLimitAndDefersCleanupUntilWorkerExits()
        {
            const string path = "slow-request.test";
            using var release = new ManualResetEventSlim();
            var shutdown = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            Context.DeclareScript(path, (ctx, locals, instance, self) =>
            {
                ctx.RegisterShutdownCallback(_ => shutdown.TrySetResult(release.IsSet));
                ctx.ApplyExecutionTimeout(TimeSpan.FromMilliseconds(100));
                release.Wait(TimeSpan.FromSeconds(10));
                return PhpValue.True;
            });

            await using var web = WebApplication.CreateBuilder().Build();
            var handle = new ApplicationBuilder(web.Services).UsePhp().Build();
            try
            {
                var error = await Assert.ThrowsExceptionAsync<TimeoutException>(() =>
                    handle(Request(web.Services, path)).WaitAsync(TimeSpan.FromSeconds(5)));
                Assert.IsFalse(shutdown.Task.IsCompleted, "Shutdown raced with PHP execution.");
                StringAssert.Contains(error.Message, path);
                StringAssert.Contains(error.Message, "00:00:00.100");
                Assert.IsFalse(error.Message.Contains("secret"));
            }
            finally
            {
                release.Set();
            }

            Assert.IsTrue(await shutdown.Task.WaitAsync(TimeSpan.FromSeconds(5)));
        }

        [TestMethod]
        public async Task ReplacingAndDisablingPendingLimitsAllowsScriptToFinish()
        {
            const string path = "reset-request.test";
            Context.DeclareScript(path, (ctx, locals, instance, self) =>
            {
                ctx.ApplyExecutionTimeout(TimeSpan.FromMilliseconds(50));
                ctx.ApplyExecutionTimeout(TimeSpan.FromSeconds(5));
                Thread.Sleep(100);
                ctx.ApplyExecutionTimeout(TimeSpan.FromMilliseconds(50));
                ctx.ApplyExecutionTimeout(0);
                Thread.Sleep(100);
                return PhpValue.True;
            });

            await using var web = WebApplication.CreateBuilder().Build();
            var handle = new ApplicationBuilder(web.Services).UsePhp().Build();
            await handle(Request(web.Services, path));
        }
    }
}
