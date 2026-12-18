using System;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using DnsClient;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Pchp.Core;
using Pchp.Library;
using static Pchp.Library.Network;

namespace Peachpie.Runtime.Tests
{
    [TestClass]
    public class PhpDnsTests
    {
        // Serve fixed DNS packets on loopback so the real resolver parses
        // compressed names, mixed answers, and all three response sections.
        static async Task Serve(UdpClient socket, params byte[][] replies)
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            foreach (var reply in replies)
            {
                var request = await socket.ReceiveAsync(timeout.Token);
                var packet = request.Buffer;
                int end = Array.IndexOf(packet, (byte)0, 12) + 5;
                var response = packet.Take(2).Concat(reply.Take(10))
                    .Concat(packet.Skip(12).Take(end - 12)).Concat(reply.Skip(10)).ToArray();
                await socket.SendAsync(response, response.Length, request.RemoteEndPoint);
            }
        }

        static LookupClient Client(UdpClient server) => new LookupClient(new LookupClientOptions(
            (IPEndPoint)server.Client.LocalEndPoint)
        {
            UseCache = false,
            Retries = 0,
            Timeout = TimeSpan.FromSeconds(2),
            ThrowDnsErrors = false,
        });

        [TestMethod]
        public async Task CombinedQueriesFilterAliasesAndPreserveSections()
        {
            using var server = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
            var answer = Serve(server,
                new byte[]
                {
                    0x81, 0x80, 0, 1, 0, 2, 0, 1, 0, 1,
                    // alias.test CNAME web.test, followed by web.test A
                    0xc0, 12, 0, 5, 0, 1, 0, 0, 0, 60, 0, 6, 3, 119, 101, 98, 0xc0, 18,
                    0xc0, 40, 0, 1, 0, 1, 0, 0, 0, 90, 0, 4, 192, 0, 2, 10,
                    // test NS ns.test, with glue
                    0xc0, 18, 0, 2, 0, 1, 0, 0, 0, 80, 0, 5, 2, 110, 115, 0xc0, 18,
                    0xc0, 74, 0, 1, 0, 1, 0, 0, 0, 80, 0, 4, 192, 0, 2, 1,
                },
                new byte[]
                {
                    0x81, 0x80, 0, 1, 0, 1, 0, 0, 0, 0,
                    0xc0, 12, 0, 5, 0, 1, 0, 0, 0, 60, 0, 6, 3, 119, 101, 98, 0xc0, 18,
                });
            var rows = PhpDns.GetRecords(Client(server), "alias.test", DnsRecordType.Ip4Address | DnsRecordType.Alias,
                out var authority, out var additional);
            await answer;

            Assert.AreEqual(2, rows.Count);
            var address = rows[0].AsArray();
            Assert.AreEqual("A", address["type"].ToString());
            Assert.AreEqual("web.test", address["host"].ToString());
            Assert.AreEqual("IN", address["class"].ToString());
            Assert.AreEqual("192.0.2.10", address["ip"].ToString());
            Assert.IsTrue(address["ttl"].ToLong() is > 0 and <= 90);
            var alias = rows[1].AsArray();
            Assert.AreEqual("CNAME", alias["type"].ToString());
            Assert.AreEqual("alias.test", alias["host"].ToString());
            Assert.AreEqual("web.test", alias["target"].ToString());
            Assert.AreEqual("ns.test", authority[0].AsArray()["target"].ToString());
            Assert.AreEqual("192.0.2.1", additional[0].AsArray()["ip"].ToString());
        }

        [TestMethod]
        public async Task AnyIncludesTextChunksAndIpv6()
        {
            Assert.AreEqual(0, DNS_ALL & DNS_ANY);
            using var server = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
            var answer = Serve(server, new byte[]
            {
                0x81, 0x80, 0, 1, 0, 2, 0, 0, 0, 0,
                0xc0, 12, 0, 16, 0, 1, 0, 0, 0, 60, 0, 4, 1, 97, 1, 98,
                0xc0, 12, 0, 28, 0, 1, 0, 0, 0, 60, 0, 16,
                0x20, 1, 0x0d, 0xb8, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1,
            });
            var rows = PhpDns.GetRecords(Client(server), "example.test", DnsRecordType.Any, out _, out _);
            await answer;

            Assert.AreEqual("ab", rows[0].AsArray()["txt"].ToString());
            Assert.AreEqual(2, rows[0].AsArray()["entries"].AsArray().Count);
            Assert.AreEqual("2001:db8::1", rows[1].AsArray()["ipv6"].ToString());
        }

        [TestMethod]
        public async Task MissingRecordsAreEmptyAndFailuresReturnFalse()
        {
            using var server = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
            var answer = Serve(server,
                new byte[] { 0x81, 0x83, 0, 1, 0, 0, 0, 0, 0, 0 },
                new byte[] { 0x81, 0x82, 0, 1, 0, 0, 0, 0, 0, 0 });
            var resolver = Client(server);
            var missing = PhpDns.GetRecords(resolver, "missing.test", DnsRecordType.Ip4Address, out _, out _);
            var failure = PhpDns.GetRecords(resolver, "failed.test", DnsRecordType.Ip4Address, out _, out _);
            await answer;

            Assert.AreEqual(0, missing.Count);
            Assert.IsNull(failure);
            Assert.IsNull(PhpDns.dns_get_record("localhost:5000", DnsRecordType.Alias));
            Assert.IsNull(PhpDns.dns_get_record("", DnsRecordType.Ip4Address, out var ns, out var extra));
            Assert.AreEqual(0, ns.Count);
            Assert.AreEqual(0, extra.Count);
        }
    }
}
