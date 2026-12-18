using System;
using Pchp.Core;
using Pchp.Library.Streams;

namespace Peachpie.Library.Graphics
{
    internal static class Utils
    {
        /// <summary>
        /// Open stream using working directory and PHP include directories.
        /// </summary>
        internal static System.IO.Stream OpenStream(Context ctx, string filename)
        {
            var stream = PhpStream.Open(ctx, filename, "rb", StreamOpenOptions.Empty, StreamContext.Default);
            if (stream == null)
                return null;

            return stream.RawStream;
        }

        /// <summary>
        /// Reads PhpBytes from file using the PhpStream.
        /// </summary>
        internal static byte[] ReadPhpBytes(Context ctx, string filename)
        {
            byte[] bytes;

            using (PhpStream stream = PhpStream.Open(ctx, filename, "rb", StreamOpenOptions.Empty, StreamContext.Default))
            {
                if (stream == null)
                    return null;

                try
                {
                    var element = stream.ReadContents();
                    if (element.IsNull)
                        return null;

                    bytes = element.AsBytes(ctx.StringEncoding);
                }
                catch
                {
                    return null;
                }
            }

            return bytes;
        }
    }
}
