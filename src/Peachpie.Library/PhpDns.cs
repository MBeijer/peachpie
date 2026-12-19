using System;
using System.Collections.Generic;
using System.Linq;
using IPAddress = System.Net.IPAddress;
using System.Net.Sockets;
using DnsClient;
using DnsClient.Protocol;
using Pchp.Core;
using static Pchp.Library.Network;

namespace Pchp.Library
{
    public static partial class PhpDns
    {
        // PHP uses a bit mask, whereas the resolver takes a single wire type.
        private const QueryType A6 = (QueryType)38;

        private static readonly (DnsRecordType Flag, QueryType Query)[] s_types =
        [
            (DnsRecordType.Ip4Address, QueryType.A),
            (DnsRecordType.NameServer, QueryType.NS),
            (DnsRecordType.Alias, QueryType.CNAME),
            (DnsRecordType.StartOfAuthority, QueryType.SOA),
            (DnsRecordType.Pointer, QueryType.PTR),
            (DnsRecordType.HostInfo, QueryType.HINFO),
            (DnsRecordType.CertificationAuthorityAuthorization, QueryType.CAA),
            (DnsRecordType.Mail, QueryType.MX),
            (DnsRecordType.Text, QueryType.TXT),
            (DnsRecordType.A6, A6),
            (DnsRecordType.ServiceRecord, QueryType.SRV),
            (DnsRecordType.NameAuthorityPointer, QueryType.NAPTR),
            (DnsRecordType.Ip6Address, QueryType.AAAA),
            (DnsRecordType.Any, QueryType.ANY),
        ];

        // Share the resolver and its TTL-aware cache across requests. Never
        // send local names to a public fallback when DNS is unconfigured.
        private static readonly Lazy<LookupClient> s_resolver = new Lazy<LookupClient>(() =>
        {
            var servers = NameServer.ResolveNameServers(fallbackToGooglePublicDns: false).ToArray();
            return servers.Length == 0 ? null : new LookupClient(new LookupClientOptions(servers)
            {
                AutoResolveNameServers = false,
                Timeout = TimeSpan.FromSeconds(2),
                Retries = 1,
                ThrowDnsErrors = false,
            });
        });

        /// <summary>Fetch DNS resource records for a hostname.</summary>
        [return: CastToFalse]
        public static PhpArray dns_get_record(string host, DnsRecordType type = DnsRecordType.Any)
            => dns_get_record(host, type, out _, out _);

        [return: CastToFalse]
        public static PhpArray dns_get_record(string host, DnsRecordType type, out PhpArray authNS)
            => dns_get_record(host, type, out authNS, out _);

        [return: CastToFalse]
        public static PhpArray dns_get_record(string host, DnsRecordType type, out PhpArray authNS, out PhpArray additional)
            => GetRecords(null, host, type, out authNS, out additional);

        /// <summary>Query a supplied resolver, or the system's configured name servers.</summary>
        [PhpHidden]
        public static PhpArray GetRecords(IDnsQuery resolver, string host, DnsRecordType type, out PhpArray authNS, out PhpArray additional)
        {
            authNS = new PhpArray();
            additional = new PhpArray();
            if (string.IsNullOrWhiteSpace(host) || host.Length > 254 || host.Contains(':') ||
                host.Contains('\0') || host.Any(char.IsWhiteSpace))
            {
                return null;
            }

            if (type != DnsRecordType.Any && ((int)type & ~DNS_ALL) != 0)
            {
                PhpException.InvalidArgument(nameof(type));
                return null;
            }

            var answers = new PhpArray();
            try
            {
                foreach (var (flag, query) in s_types)
                {
                    if ((type & flag) == 0) continue;

                    resolver ??= s_resolver.Value;
                    if (resolver == null) return null;

                    var response = resolver.Query(host, query);
                    if (response.Header.ResponseCode == DnsHeaderResponseCode.NotExistentDomain) break;
                    if (response.HasError)
                    {
                        PhpException.Throw(PhpError.Warning, response.ErrorMessage);
                        return null;
                    }

                    AppendRecords(answers, response.Answers, query);
                    AppendRecords(authNS, response.Authorities, QueryType.ANY);
                    AppendRecords(additional, response.Additionals, QueryType.ANY);
                }
            }
            catch (Exception ex) when (ex is DnsResponseException || ex is SocketException ||
                ex is ArgumentException || ex is FormatException || ex is TimeoutException)
            {
                PhpException.Throw(PhpError.Warning, ex.Message);
                return null;
            }

            return answers;
        }

        private static string Name(DnsString domain) => domain.Value.TrimEnd('.');

        private static void AppendRecords(PhpArray result, IEnumerable<DnsResourceRecord> records, QueryType query)
        {
            foreach (var record in records)
            {
                // In particular, A/AAAA answers may also carry a CNAME chain.
                if (record.RecordClass != QueryClass.IN ||
                    (query != QueryType.ANY && (QueryType)record.RecordType != query)) continue;

                var row = new PhpArray
                {
                    ["host"] = Name(record.DomainName),
                    ["class"] = "IN",
                    ["ttl"] = record.TimeToLive,
                    ["type"] = record.RecordType.ToString(),
                };
                switch (record)
                {
                    case ARecord a:
                        row["ip"] = a.Address.ToString();
                        break;
                    case AaaaRecord aaaa:
                        row["ipv6"] = aaaa.Address.ToString();
                        break;
                    case CNameRecord alias:
                        row["target"] = Name(alias.CanonicalName);
                        break;
                    case NsRecord ns:
                        row["target"] = Name(ns.NSDName);
                        break;
                    case PtrRecord ptr:
                        row["target"] = Name(ptr.PtrDomainName);
                        break;
                    case MxRecord mx:
                        row["pri"] = (int)mx.Preference;
                        row["target"] = Name(mx.Exchange);
                        break;
                    case TxtRecord txt:
                        row["txt"] = string.Concat(txt.Text);
                        row["entries"] = new PhpArray(txt.Text);
                        break;
                    case SoaRecord soa:
                        row["mname"] = Name(soa.MName);
                        row["rname"] = Name(soa.RName);
                        row["serial"] = (long)soa.Serial;
                        row["refresh"] = (long)soa.Refresh;
                        row["retry"] = (long)soa.Retry;
                        row["expire"] = (long)soa.Expire;
                        row["minimum-ttl"] = (long)soa.Minimum;
                        break;
                    case SrvRecord srv:
                        row["pri"] = (int)srv.Priority;
                        row["weight"] = (int)srv.Weight;
                        row["port"] = (int)srv.Port;
                        row["target"] = Name(srv.Target);
                        break;
                    case HInfoRecord info:
                        row["cpu"] = info.Cpu;
                        row["os"] = info.OS;
                        break;
                    case CaaRecord caa:
                        row["flags"] = (int)caa.Flags;
                        row["tag"] = caa.Tag;
                        row["value"] = caa.Value;
                        break;
                    case NAPtrRecord naptr:
                        row["order"] = naptr.Order;
                        row["pref"] = naptr.Preference;
                        row["flags"] = naptr.Flags;
                        row["services"] = naptr.Services;
                        row["regex"] = naptr.RegularExpression;
                        row["replacement"] = Name(naptr.Replacement);
                        break;
                    case UnknownRecord unknown when (QueryType)record.RecordType == A6:
                        if (!ReadA6(row, [.. unknown.Data])) continue;
                        break;
                    default:
                        continue;
                }

                result.Add(row);
            }
        }

        // RFC 2874. A6 is obsolete and returned as opaque data by DnsClient.
        private static bool ReadA6(PhpArray row, byte[] data)
        {
            if (data.Length == 0 || data[0] > 128) return false;
            int prefix = data[0], offset = prefix / 8;
            var pos = 1 + 16 - offset;
            if (data.Length < pos) return false;
            var address = new byte[16];
            Array.Copy(data, 1, address, offset, 16 - offset);
            row["type"] = "A6";
            row["masklen"] = prefix;
            row["ipv6"] = new IPAddress(address).ToString();
            if (prefix == 0) return pos == data.Length;

            // The prefix name is a sequence of uncompressed DNS labels.
            var labels = new List<string>();
            while (pos < data.Length && data[pos] != 0)
            {
                int length = data[pos++];
                if (length > 63 || length > data.Length - pos) return false;
                labels.Add(System.Text.Encoding.ASCII.GetString(data, pos, length));
                pos += length;
            }
            row["chain"] = string.Join(".", labels);
            return pos == data.Length - 1;
        }
    }
}
