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
            if (subject.Length is >= 1024 and <= 32768 && pattern.Length <= 512)
            {
                key = new RegexMissKey(Digest(pattern), Digest(subject), CultureInfo.CurrentCulture.Name);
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
