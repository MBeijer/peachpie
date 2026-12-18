using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Pchp.Core;
using Options = Pchp.Library.Options;

namespace Peachpie.Runtime.Tests
{
    [TestClass]
    public class UploadLimitTests
    {
        [TestMethod]
        public async Task OversizedMultipartSectionIsRejectedBeforeScriptExecution()
        {
            const string path = "oversized-upload.test";
            var builder = WebApplication.CreateBuilder();
            builder.Services.Configure<FormOptions>(options => options.MultipartBodyLengthLimit = 1024);
            await using var web = builder.Build();
            Context.DeclareScript(path, (ctx, locals, instance, self) => throw new AssertFailedException("Unexpected script execution"));
            var handle = new ApplicationBuilder(web.Services).UsePhp().Build();
            using var form = new MultipartFormDataContent();
            form.Add(new ByteArrayContent(new byte[1025]), "file", "test.bin");
            var http = new DefaultHttpContext { RequestServices = web.Services };
            http.Connection.RemoteIpAddress = IPAddress.Loopback;
            http.Request.Host = new HostString("localhost");
            http.Features.Set<IFormFeature>(new FormFeature(http.Request, web.Services.GetRequiredService<IOptions<FormOptions>>().Value));
            http.Request.Path = "/" + path;
            http.Request.Method = "POST";
            http.Request.ContentType = form.Headers.ContentType.ToString();
            http.Request.Body = new MemoryStream(await form.ReadAsByteArrayAsync());
            http.Request.ContentLength = http.Request.Body.Length;

            await handle(http);

            Assert.AreEqual(StatusCodes.Status413PayloadTooLarge, http.Response.StatusCode);
        }

        sealed class RequestLimit : IHttpMaxRequestBodySizeFeature
        {
            public bool IsReadOnly => true;
            public long? MaxRequestBodySize { get; set; }
        }

        [TestMethod]
        public async Task UploadSizeRespectsBothFormAndRequestLimits()
        {
            const string path = "upload-limits.test";
            const long fileLimit = 64L * 1024 * 1024;
            var builder = WebApplication.CreateBuilder();
            builder.Services.Configure<FormOptions>(options => options.MultipartBodyLengthLimit = fileLimit);
            await using var web = builder.Build();
            var handle = new ApplicationBuilder(web.Services).UsePhp().Build();
            Context.DeclareScript(path, (ctx, locals, instance, self) =>
            {
                var response = ctx.HttpPhpContext;
                response.SetHeader("X-Upload", Options.ini_get(ctx, "upload_max_filesize"));
                response.SetHeader("X-Post", Options.ini_get(ctx, "post_max_size"));
                return PhpValue.Null;
            });

            foreach (var requestLimit in new[] { fileLimit + 1024, fileLimit / 2 })
            {
                var http = new DefaultHttpContext { RequestServices = web.Services };
                http.Features.Set<IHttpMaxRequestBodySizeFeature>(new RequestLimit { MaxRequestBodySize = requestLimit });
                http.Connection.RemoteIpAddress = IPAddress.Loopback;
                http.Request.Host = new HostString("localhost");
                http.Request.Path = "/" + path;
                http.Request.Method = "GET";
                await handle(http);

                Assert.AreEqual(System.Math.Min(fileLimit, requestLimit).ToString(), http.Response.Headers["X-Upload"].ToString());
                Assert.AreEqual(requestLimit.ToString(), http.Response.Headers["X-Post"].ToString());
            }
        }
    }
}
