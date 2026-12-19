using System;
using System.Collections.Concurrent;
using System.Collections.Generic;

namespace Pchp.Core
{
    partial class Context
    {
        /// <summary>
        /// Core stream wrapper interface providing I/O operations by protocol.
        /// </summary>
        public interface IStreamWrapper
        {
            /// <summary>
            /// Tries to resolve compiled script at given path.
            /// </summary>
            bool ResolveInclude(Context ctx, string cd, string path, out ScriptInfo script);
        }

        private static readonly ConcurrentDictionary<string, Lazy<IStreamWrapper>> s_streamwrappers = new(StringComparer.Ordinal);

        /// <summary>
        /// Sets a stream wrapper for the given scheme.
        /// Previously set stream wrapper is overwritten.
        /// </summary>
        public static void RegisterGlobalStreamWrapper(Lazy<IStreamWrapper, string> lazywrapper)
        {
            if (lazywrapper == null)
            {
                throw new ArgumentNullException(nameof(lazywrapper));
            }

            if (string.IsNullOrEmpty(lazywrapper.Metadata))
            {
                throw new ArgumentException();
            }

            s_streamwrappers[lazywrapper.Metadata] = lazywrapper;
        }

        /// <summary>
        /// Registers a wrapper only if the scheme has no usable wrapper.
        /// Returns the winning instance in <paramref name="registered"/> even on a race.
        /// </summary>
        public static bool TryRegisterGlobalStreamWrapper(string scheme, IStreamWrapper wrapper, out IStreamWrapper registered)
        {
            if (string.IsNullOrEmpty(scheme)) throw new ArgumentException(nameof(scheme));
            if (wrapper == null) throw new ArgumentNullException(nameof(wrapper));

            var candidate = new Lazy<IStreamWrapper>(wrapper);
            while (true)
            {
                var current = s_streamwrappers.GetOrAdd(scheme, candidate);
                registered = current.Value;
                if (registered != null)
                {
                    return ReferenceEquals(current, candidate);
                }

                // A lazy factory may return null. Replace only that entry so a
                // concurrent explicit registration always takes precedence.
                if (s_streamwrappers.TryUpdate(scheme, candidate, current))
                {
                    registered = wrapper;
                    return true;
                }
            }
        }

        /// <summary>
        /// Gets registered stream wrapper for given scheme.
        /// </summary>
        /// <returns>Stream wrapper instance or <c>null</c> if there is no wrapper registered for the given scheme or the wrapper factory method returned <c>null</c>.</returns>
        public static IStreamWrapper GetGlobalStreamWrapper(string scheme)
        {
            if (scheme != null && s_streamwrappers.TryGetValue(scheme, out var wrapper))
            {
                return wrapper.Value;
            }
            else
            {
                return null;
            }
        }

        /// <summary>
        /// Gets a snapshot of registered global stream wrapper schemes.
        /// </summary>
        public static IEnumerable<string> GetGlobalStreamWrappers() => s_streamwrappers.Keys;
    }
}
