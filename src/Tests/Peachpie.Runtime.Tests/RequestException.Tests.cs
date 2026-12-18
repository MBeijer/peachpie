using System;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Pchp.Core;

namespace Peachpie.Runtime.Tests
{
    [TestClass]
    public class RequestExceptionTests
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        static PhpValue ThrowFromScript(Context ctx, PhpArray locals, object instance, RuntimeTypeHandle self)
            => throw new InvalidOperationException("Script failure");

        [TestMethod]
        public async Task OriginalFrameSurvivesAsyncRequest()
        {
            const string path = "request-exception.test";
            Context.DeclareScript(path, ThrowFromScript);
            await using var web = WebApplication.CreateBuilder().Build();
            var handle = new ApplicationBuilder(web.Services).UsePhp().Build();
            var http = new DefaultHttpContext { RequestServices = web.Services };
            http.Connection.RemoteIpAddress = System.Net.IPAddress.Loopback;
            http.Request.Path = "/" + path;
            http.Request.Method = "GET";
            http.Request.Host = new HostString("localhost");

            var error = await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => handle(http));
            StringAssert.Contains(error.StackTrace, nameof(ThrowFromScript));
        }
    }
}
