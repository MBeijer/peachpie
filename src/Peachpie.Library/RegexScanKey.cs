using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Security.Cryptography;
using System.Threading;

namespace Pchp.Library
{
    // Bounded, process-local memoization for repeated scans. Never retain the
    // subject, pattern, captured text or any PHP values from the originating request.
    internal readonly record struct RegexScanKey(Vector256<byte> Pattern, Vector256<byte> Subject, string Culture)
    {
        // An empty range array denotes a failed match. Publish a complete entry
        // in one write so a concurrent eviction cannot change a reader's result.
        private sealed record Entry(RegexScanKey Key, (int Index, int Length)[] Ranges);
        private const int Ways = 4;
        private static readonly Entry[] s_entries = new Entry[4096];

        // A series of patterns often scans the same immutable input. Reuse its
        // digest only for that exact string, without keeping the input alive.
        [ThreadStatic] private static WeakReference<string> t_subject;
        [ThreadStatic] private static Vector256<byte> t_subjectDigest;

        private static Vector256<byte> SubjectDigest(string text)
        {
            var previous = t_subject;
            if (previous != null && previous.TryGetTarget(out var target) && ReferenceEquals(text, target))
                return t_subjectDigest;

            var digest = Digest(text);
            if (previous == null)
                t_subject = new WeakReference<string>(text);
            else
                previous.SetTarget(text);

            return t_subjectDigest = digest;
        }

        private static Vector256<byte> Digest(string text)
        {
            Span<byte> digest = stackalloc byte[SHA256.HashSizeInBytes];
            SHA256.HashData(MemoryMarshal.AsBytes(text.AsSpan()), digest);
            return MemoryMarshal.Read<Vector256<byte>>(digest);
        }

        public static bool TryCreate(string pattern, string subject, out RegexScanKey key)
        {
            // Skip short strings and avoid hashing arbitrarily large inputs
            // when a match could succeed near the start.
            if (subject.Length is >= 1024 and <= 32768 && pattern is { Length: <= 512 })
            {
                key = new RegexScanKey(Digest(pattern), SubjectDigest(subject), CultureInfo.CurrentCulture.Name);
                return true;
            }

            key = default;
            return false;
        }

        // Give colliding scans a few adjacent slots to avoid evicting each
        // other on every pass through a recurring set of patterns.
        public bool TryGet(out ReadOnlySpan<(int Index, int Length)> ranges)
        {
            int start = GetHashCode() & (s_entries.Length - Ways);
            for (int i = start; i < start + Ways; i++)
            {
                var entry = Volatile.Read(ref s_entries[i]);
                if (entry == null) break;
                if (Equals(entry.Key))
                {
                    ranges = entry.Ranges;
                    return true;
                }
            }

            ranges = default;
            return false;
        }

        public void Remember(ReadOnlySpan<(int Index, int Length)> ranges = default)
        {
            int hash = GetHashCode();
            int start = hash & (s_entries.Length - Ways);
            int slot = hash & (s_entries.Length - 1);
            for (int i = start; i < start + Ways; i++)
            {
                var entry = Volatile.Read(ref s_entries[i]);
                if (entry == null || Equals(entry.Key))
                {
                    slot = i;
                    break;
                }
            }

            Volatile.Write(ref s_entries[slot], new Entry(this, ranges.ToArray()));
        }
    }
}
