using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Security.Cryptography;
using System.Threading;

namespace Pchp.Library
{
    // Bounded, process-local memoization for repeated scans. Never retain the
    // subject, pattern, captures or any PHP values from the originating request.
    internal readonly record struct RegexMissKey(Vector256<byte> Pattern, Vector256<byte> Subject, string Culture)
    {
        private static readonly object[] s_misses = new object[4096];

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

        public static bool TryCreate(string pattern, string subject, out RegexMissKey key)
        {
            // Skip short strings and avoid hashing arbitrarily large inputs
            // when a match could succeed near the start.
            if (subject.Length is >= 1024 and <= 32768 && pattern is { Length: <= 512 })
            {
                key = new RegexMissKey(Digest(pattern), SubjectDigest(subject), CultureInfo.CurrentCulture.Name);
                return true;
            }

            key = default;
            return false;
        }

        // Publish the entire key atomically. Slot collisions only evict entries.
        private int Slot => GetHashCode() & (s_misses.Length - 1);

        public bool IsKnownMiss => Volatile.Read(ref s_misses[Slot]) is RegexMissKey stored && Equals(stored);

        public void Remember() => Volatile.Write(ref s_misses[Slot], this);
    }
}
