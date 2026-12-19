using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Pchp.Core;
using static Pchp.Library.Ftp;

namespace Peachpie.Runtime.Tests
{
    [TestClass]
    public class FtpTests
    {
        static async Task Serve(TcpListener listener, CancellationToken token)
        {
            using var connection = await listener.AcceptTcpClientAsync(token);
            using var stream = connection.GetStream();
            using var reader = new StreamReader(stream);
            using var writer = new StreamWriter(stream, Encoding.ASCII) { AutoFlush = true, NewLine = "\r\n" };
            using var data = new TcpListener(IPAddress.Loopback, 0);
            data.Start();
            int port = ((IPEndPoint)data.LocalEndpoint).Port;

            await writer.WriteLineAsync("220 Ready");
            while (await reader.ReadLineAsync(token) is string command)
            {
                var response = command.Split(' ')[0] switch
                {
                    "USER" => "331 Password required",
                    "PASS" => "230 Logged in",
                    "FEAT" => "211-Features\r\n SIZE\r\n211 End",
                    "SYST" => "215 UNIX Type: L8",
                    "PWD" => "257 \"/\"",
                    "SIZE" => "213 3",
                    "PASV" => $"227 Entering Passive Mode (127,0,0,1,{port / 256},{port % 256})",
                    "RETR" => "150 Opening data connection",
                    "QUIT" => "221 Goodbye",
                    _ => "200 OK"
                };
                await writer.WriteLineAsync(response);
                if (command == "QUIT") return;
                if (command.StartsWith("RETR ", StringComparison.Ordinal))
                {
                    using (var socket = await data.AcceptTcpClientAsync(token))
                        await socket.GetStream().WriteAsync(new byte[] { 0, 10, 255 }, token);
                    await writer.WriteLineAsync("226 Transfer complete");
                }
            }
        }

        [TestMethod]
        public async Task LoginAndNonBlockingDownloadShareTheControlConnection()
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            using var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            var server = Serve(listener, timeout.Token);
            using var ctx = Context.CreateConsole(string.Empty);
            var file = Path.GetTempFileName();
            try
            {
                using var ftp = ftp_connect("127.0.0.1", ((IPEndPoint)listener.LocalEndpoint).Port, 5);
                Assert.IsNotNull(ftp);
                Assert.IsTrue(ftp_login(ftp, "test", "test"));
                Assert.IsTrue(ftp_set_option(ftp, FTP_TIMEOUT_SEC, 4));
                Assert.AreEqual(4L, ftp_get_option(ftp, FTP_TIMEOUT_SEC).ToLong());
                Assert.IsTrue(ftp_pasv(ftp, true));
                Assert.AreEqual(3L, ftp_size(ftp, "sample.bin"));
                var status = ftp_nb_get(ctx, ftp, file, "sample.bin");
                while (status == FTP_MOREDATA)
                {
                    await Task.Delay(10, timeout.Token);
                    status = ftp_nb_continue(ftp);
                }
                Assert.AreEqual(FTP_FINISHED, status);
                CollectionAssert.AreEqual(new byte[] { 0, 10, 255 }, File.ReadAllBytes(file));
            }
            finally
            {
                File.Delete(file);
            }
            await server;
        }
    }
}
