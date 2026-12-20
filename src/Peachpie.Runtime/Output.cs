using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace Pchp.Core
{
    /// <summary>
	/// Provides output buffering functionality. 
	/// </summary>
	[DebuggerNonUserCode]
    public class BufferedOutput : TextWriter
    {
        /// <summary>
        /// Position of a chunk of buffered data. 
        /// </summary>
        [Flags]
        public enum ChunkPosition
        {
            First = 1,
            Middle = 0,
            Clean = 2,
            Flush = 4,
            Last = 8
        }

        [Flags]
        public enum HandlerFlags
        {
            Cleanable = 16,
            Flushable = 32,
            Removable = 64,
            Standard = Cleanable | Flushable | Removable,
            Started = 0x1000,
            Disabled = 0x2000,
            Processed = 0x4000
        }

        #region Nested Classes: BufferElement, LevelElement

        // data chunk on one level of buffering:
        private class BufferElement
        {
            /// <summary>
            /// The number of valid bytes/chars of the data array.
            /// </summary>
            public int size;

            /// <summary>
            /// Array containing buffered data.
            /// </summary>
            public Array data;
        }

        /// <summary>
        /// Representation of one level of buffering.
        /// </summary>
        private class LevelElement
        {
            public LevelElement(int index)
            {
                this.Index   = index;
                this.buffers = [];
            }

            /// <summary>
            /// Clear buffered data while retaining the handler and its state.
            /// </summary>
            public void ResetBuffer()
            {
                buffers.Clear();
                size = 0;
                containsByteData = containsCharData = false;
            }

            public HandlerFlags flags;

            /// <summary>
            /// The index of the level in levels array list.
            /// </summary>
            public readonly int Index;

            public int                 size;                   // the size (chars + bytes) of all data stored in the buffers list
            public List<BufferElement> buffers;          // the list of buffers where data are stored   // TODO: PhpString
            public bool                containsByteData;      // whether any buffer in the buffers list is of type byte[]
            public bool                containsCharData;      // whether any buffer in the buffers list is of type char[]
            public IPhpCallable        filter;        // user supplied filtering callback
            public object              userData;            // arbitrary data supplied by the user
            public string              levelName;           // the PHP name of the level, can be null
        }

        #endregion

        #region Fields and Properties

        /// <summary>
        /// The list of LevelElements.
        /// </summary>
        private readonly List<LevelElement> _levels;

        // the current level of buffering (usually the last one); null iff the buffering is disabled
        private LevelElement _level;

        /// <summary>
        /// The writer through which character data will be written.
        /// </summary>
        public TextWriter CharSink { get { return _charSink; } set { _charSink = value; } }
        private TextWriter _charSink;

        /// <summary>
        /// The stream through which binary data will be written.
        /// </summary>
        public Stream ByteSink { get { return _byteSink; } set { _byteSink = value; } }
        private Stream _byteSink;

        /// <summary>
        /// Encoding used to convert between single-byte string and Unicode string.
        /// </summary>
        public override Encoding Encoding { get { return _ctx.StringEncoding; } }

        /// <summary>
        /// The buffered binary stream used as for loading binary data to buffers.
        /// </summary>
        public BufferedOutputStream Stream { get; }

        /// <summary>
        /// Runtime context.
        /// </summary>
        private readonly Context _ctx;

        /// <summary>
        /// Current buffer level starting from 1. Zero if buffering is disabled.
        /// </summary>
        public int Level => _level != null ? _level.Index + 1 : 0;

        /// <summary>
        /// The total length of data written to the current level of buffering.
        /// Returns -1 if buffering is disabled.
        /// </summary>
        public int Length => _level != null ? _level.size : -1;

        #endregion

        #region Construction

        /// <summary>
        /// Creates buffered output with specified sinks.
        /// </summary>
        /// <param name="ctx">Runtime context.</param>
        /// <param name="enableBuffering">Whether to immediately enable buffering, i.e. increase the level.</param>
        /// <param name="charSink">A writer through which character data will be written.</param>
        /// <param name="byteSink">A stream through which binary data will be written.</param>
        public BufferedOutput(Context ctx, bool enableBuffering, TextWriter charSink, Stream byteSink)
        {
            Debug.Assert(ctx != null);

            _ctx      = ctx;
            _charSink = charSink;
            _byteSink = byteSink;
            Stream    = new BufferedOutputStream(this);
            _levels   = [];

            if (enableBuffering)
            {
                IncreaseLevel();
            }
        }

        ///// <summary>
        ///// Creates an instance of <see cref="BufferedOutput"/> having enabled buffering and with sinks set to null sinks.
        ///// </summary>
        //public BufferedOutput()
        //    : this(true, TextWriter.Null, System.IO.Stream.Null, Configuration.Application.Globalization.PageEncoding)
        //{
        //}

        #endregion

        #region Buffer allocation, level changing

        /// <summary>
        /// Gets a buffer where data of requested size and type can be stored. 
        /// </summary>
        /// <param name="sizeNeeded">The number of characters or bytes to be allocated.</param>
        /// <param name="binary">Whether allocated data are bytes or chars.</param>
        /// <param name="buffer">Returns the buffer where data can be written to.</param>
        /// <param name="position">Returns the position where data can be written on.</param>
        /// <returns>The number of allocated characters or bytes.</returns>
        /// <remarks>
        /// The buffer may already exist or new one may be created.
        /// Works on the current level of buffering.
        /// </remarks>
        private int AllocateBuffer(int sizeNeeded, bool binary, out Array buffer, out int position)
        {
            var level = _level;
            Debug.Assert(level != null);

            // Only the last buffer can be extended without changing the order of mixed writes.
            if (level.buffers.Count != 0)
            {
                var last = level.buffers[^1];
                if (last.size < last.data.Length && (last.data is byte[]) == binary)
                {
                    buffer = last.data;
                    position = last.size;
                    var chunk = Math.Min(sizeNeeded, buffer.Length - position);
                    last.size += chunk;
                    level.size += chunk;
                    return chunk;
                }
            }

            var capacity = Math.Max(sizeNeeded, binary ? 20 * 1024 : 2 * 1024);
            buffer = binary ? new byte[capacity] : new char[capacity];
            position = 0;
            level.buffers.Add(new BufferElement { data = buffer, size = sizeNeeded });
            level.containsByteData |= binary;
            level.containsCharData |= !binary;
            level.size += sizeNeeded;
            return sizeNeeded;
        }


        /// <summary>
        /// Adds a new level of buffering on the top of the levels stack.
        /// </summary>
        /// <remarks>Returns the new level index.</remarks>
        public int IncreaseLevel() => IncreaseLevel(HandlerFlags.Standard);

        public int IncreaseLevel(HandlerFlags flags)
        {
            _levels.Add(_level = new LevelElement(_levels.Count) { flags = flags & HandlerFlags.Standard });
            return _level.Index;
        }

        /// <summary>
        /// Checks output buffer is not disabled.
        /// </summary>
        /// <exception cref="InvalidOperationException">When buffering is disabled (<see cref="_level"/> is <c>null</c>).</exception>
        private void ThrowIfDisabled()
        {
            if (_level == null)
                throw new InvalidOperationException(Resources.ErrResources.output_buffering_disabled);
        }

        /// <summary>
        /// Destroys the top level of buffering. 
        /// </summary>
        /// <param name="flush">Whether to flush data on the current level. Data will be discarded if not set.</param>
        /// <remarks>Returns the current level index after decreasing.</remarks>
        public int DecreaseLevel(bool flush) => DecreaseLevel(flush, default);

        // ob_get_clean and ob_get_flush already took a snapshot for their return value.
        public int DecreaseLevel(bool flush, PhpString content)
        {
            ThrowIfDisabled();

            InternalFlush(flush ? ChunkPosition.Last : ChunkPosition.Clean | ChunkPosition.Last, content);

            var top = _levels.Count - 1;
            _levels.RemoveAt(top);

            if (top != 0)
            {
                _level = _levels[top - 1];
                return top - 1;
            }
            else
            {
                _level = null;
                return -1;
            }
        }

        #endregion

        #region Filtering

        /// <summary>
        /// Assignes an arbitrary data to the specified level of buffering.
        /// </summary>
        /// <param name="data">Null reference clears assigned data.</param>
        /// <param name="levelIndex">The level of buffering which the filter to associate with.</param>
        /// <remarks>Data are filtered when flushed.</remarks>
        public void SetUserData(object data, int levelIndex)
        {
            if (levelIndex < 0 || levelIndex >= _levels.Count) throw new ArgumentOutOfRangeException("levelIndex");

            _levels[levelIndex].userData = data;
        }


        /// <summary>
        /// Assignes the arbitrary data to the current level of buffering. 
        /// </summary>
        /// <param name="data">The reference to data.</param>
        /// <remarks>Data are filtered when flushed.</remarks>
        public void SetUserData(object data)
        {
            ThrowIfDisabled();

            _level.userData = data;
        }


        /// <summary>
        /// Assignes the filtering callback to the specified level of buffering.
        /// </summary>
        /// <param name="filter">The filter. Null reference means no filter.</param>
        /// <param name="levelIndex">The level of buffering which the filter to associate with.</param>
        /// <remarks>Data are filtered when flushed.</remarks>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="levelIndex"/> is out of range.</exception>
        public void SetFilter(IPhpCallable filter, int levelIndex)
        {
            if (levelIndex < 0 || levelIndex >= _levels.Count)
                throw new ArgumentOutOfRangeException("levelIndex");

            _levels[levelIndex].filter = filter;
        }


        /// <summary>
        /// Assignes the filtering callback to the current level of buffering. 
        /// </summary>
        /// <param name="filter">The filter. Null reference means no filter.</param>
        /// <remarks>Data are filtered when flushed.</remarks>
        /// <exception cref="InvalidOperationException">Output buffering is disabled.</exception>
        public void SetFilter(IPhpCallable filter)
        {
            ThrowIfDisabled();

            _level.filter = filter;
        }

        /// <summary>
        /// Gets the filtering callback defined on the specified level of buffering.
        /// </summary>
        /// <param name="levelIndex">The level of buffering which the filter to associate with.</param>
        /// <returns>The callback or <B>null</B> if no filter has been defined.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="levelIndex"/> is out of range.</exception>
        public IPhpCallable GetFilter(int levelIndex) => _levels[levelIndex].filter;

        /// <summary>
        /// Gets the filtering callback defined on the current level of buffering.
        /// </summary>
        /// <returns>The callback or <B>null</B> if no filter has been defined.</returns>
        /// <exception cref="InvalidOperationException">Output buffering is disabled.</exception>
        public IPhpCallable GetFilter()
        {
            ThrowIfDisabled();

            return _level.filter;
        }

        /// <summary>
        /// Set the level name.
        /// </summary>
        /// <param name="levelIndex">Index of the level from 1.</param>
        /// <param name="levelName">New name of the level.</param>
        public void SetLevelName(int levelIndex, string levelName)
        {
            if (levelIndex < 0 || levelIndex >= Level)
                throw new ArgumentOutOfRangeException("levelIndex");

            _levels[levelIndex].levelName = levelName;
        }

        /// <summary>
        /// Get the name of the level. If the level name is null, the filter.ToString() is used.
        /// </summary>
        /// <param name="levelIndex">Index of the level from 1.</param>
        /// <returns></returns>
        public string GetLevelName(int levelIndex)
        {
            if (levelIndex >= 0 && levelIndex < Level)
            {
                return GetLevelName(_levels[levelIndex]);
            }
            else
            {
                throw new ArgumentOutOfRangeException("levelIndex");
            }
        }

        private string GetLevelName(LevelElement element)
        {
            if (element.levelName != null)
            {
                return element.levelName;
            }
            else
            {
                return (element.filter != null) ? element.filter.ToPhpValue().ToString(_ctx) : "default output handler";
            }
        }

        #endregion

        #region Clean, Flush, FlushAll

        /// <summary>
        /// Discards data on the current level of buffering.
        /// </summary>
        public void Clean()
        {
            if (_level == null)
                return;

            InternalFlush(ChunkPosition.Clean);
            _level.ResetBuffer();
        }


        /// <summary>
        /// Flushes all data from all buffers to sinks. Discards all data and all levels of buffering.
        /// Disables output buffering.
        /// </summary>
        public void FlushAll()
        {
            for (var i = _levels.Count - 1; i >= 0; i--)
            {
                _level = _levels[i];
                InternalFlush(ChunkPosition.Last);
            }

            _levels.Clear();
            _level = null;
        }


        /// <summary>
        /// Flushes data on current level of buffering to sinks or to the previous level and discards them.
        /// </summary>
        public void FlushLevel()
        {
            if (_level != null)
            {
                InternalFlush(ChunkPosition.Flush);
                _level.ResetBuffer();
            }
        }

        public override void Flush()
        {
            // nothing to do in .NET's System.IO.Stream.Flush
        }

        /// <summary>
        /// Flushes data on current level of buffering to the sinks or to the previous level.
        /// The current level clean up MUST follow this method's call.
        /// </summary>
        private void InternalFlush(ChunkPosition phase, PhpString content = default)
        {
            var level = _level;
            bool clean = (phase & ChunkPosition.Clean) != 0;
            if (level.filter != null && (level.flags & HandlerFlags.Disabled) == 0)
            {
                if ((level.flags & HandlerFlags.Started) == 0)
                {
                    phase |= ChunkPosition.First;
                    level.flags |= HandlerFlags.Started;
                }

                PhpValue data;
                try
                {
                    data = level.filter.Invoke(_ctx, content.IsDefault ? GetContent() : content, (int)phase);
                }
                catch
                {
                    level.flags |= HandlerFlags.Disabled;
                    throw;
                }

                if (!data.IsFalse)
                {
                    level.flags |= HandlerFlags.Processed;
                    if (!clean) WriteFiltered(level, data);
                    return;
                }

                // A failed handler passes through the original buffers on this and future flushes.
                level.flags |= HandlerFlags.Disabled;
            }

            if (clean) return;

            if (_level.Index == 0)
            {
                // TODO: PhpString buffers
                // NOTE: avoid calling non-async on ASP.NET Core 3.0; consider changing to async

                // writes top-level data to sinks:
                for (var i = 0; i < _level.buffers.Count; i++)
                {
                    var element = _level.buffers[i];
                    if (element.data is char[] chars)
                    {
                        _charSink.Write(chars, 0, element.size);
                    }
                    else
                    {
                        _byteSink
                            .WriteAsync((byte[])element.data, 0, element.size)
                            .GetAwaiter()
                            .GetResult();
                    }
                }
            }
            else
            {
                // joins levels (data are not copied => the current level MUST be cleaned up after the return from this method):
                if (_level.size > 0)
                {
                    var lower_level = _levels[_level.Index - 1];

                    lower_level.buffers.AddRange(_level.buffers);
                    lower_level.size += _level.size;
                    lower_level.containsByteData |= _level.containsByteData;
                    lower_level.containsCharData |= _level.containsCharData;
                }
            }
        }

        private void WriteFiltered(LevelElement level, PhpValue data)
        {
            var bytes = data.AsBytesOrNull(_ctx);
            if (level.Index == 0)
            {
                if (bytes != null) _byteSink.Write(bytes);
                else _charSink.Write(data.ToString(_ctx));
                return;
            }

            try
            {
                _level = _levels[level.Index - 1];
                if (bytes != null) Stream.Write(bytes);
                else Write(data.ToString(_ctx));
            }
            finally
            {
                _level = level;
            }
        }

        #endregion

        #region GetContent

        /// <summary>
        /// Gets a content of buffers on current buffering level.
        /// </summary>
        /// <returns>The content as <see cref="string"/> or array of <see cref="byte"/>s or a 
        /// <c>null</c> reference if output buffering is disabled.</returns>
        public PhpString GetContent()
        {
            if (_level == null)
                return default; // FALSE

            if (_level.size == 0)
                return string.Empty;

            // TODO: return level.buffers directly once it is implemented as PhpString

            if (!_level.containsByteData)
            {
                // Copy directly into the final string, even when output spans multiple buffers.
                if (_level.buffers.Count == 1)
                {
                    return new string((char[])_level.buffers[0].data, 0, _level.size);
                }

                return string.Create(_level.size, _level.buffers, static (target, buffers) =>
                {
                    foreach (var element in buffers)
                    {
                        ((char[])element.data).AsSpan(0, element.size).CopyTo(target);
                        target = target[element.size..];
                    }
                });
            }
            else if (!_level.containsCharData)
            {
                // contains bytes only:
                var result = new byte[_level.size];

                for (int i = 0, k = 0; i < _level.buffers.Count; i++)
                {
                    var element = _level.buffers[i];
                    Array.Copy(element.data, 0, result, k, element.size);
                    k += element.size;
                }
                var bytes = new PhpString.Blob();
                bytes.AddBytes(result, owned: true);
                return new PhpString(bytes);
            }
            else
            {
                // contains both bytes and characters:
                var result = new PhpString.Blob();

                for (var i = 0; i < _level.buffers.Count; i++)
                {
                    var element = _level.buffers[i];

                    if (element.data is char[] chars)
                    {
                        result.Add(new string(chars, 0, element.size));
                    }
                    else
                    {
                        var data = new byte[element.size];
                        Array.Copy(element.data, 0, data, 0, data.Length);
                        result.AddBytes(data, owned: true);
                    }
                }
                return new PhpString(result);
            }
        }

        #endregion

        #region Write, WriteBytes

        /// <summary>
        /// Writes an array of bytes to the output buffer.
        /// </summary>
        /// <param name="value">Bytes to be written.</param>
        public void WriteBytes(byte[] value)
        {
            if (value == null)
                throw new ArgumentNullException("value");

            ThrowIfDisabled();

            WriteInternal(value, true, 0, value.Length);
        }


        /// <summary>
        /// Writes a subarray of bytes to the output buffer.
        /// </summary>
        /// <param name="value">Bytes to be written.</param>
        /// <param name="index">Starting index in the array.</param>
        /// <param name="count">The number of characters to write.</param>
        public void WriteBytes(byte[] value, int index, int count)
        {
            if (value == null)
                throw new ArgumentNullException("value");
            if (index < 0 || index + count > value.Length)
                throw new ArgumentOutOfRangeException("index");
            if (count < 0)
                throw new ArgumentOutOfRangeException("count");

            ThrowIfDisabled();

            WriteInternal(value, true, index, count);
        }


        /// <summary>
        /// Writes a subarray of characters to the output buffer.
        /// </summary>
        /// <param name="value">Characters to be written.</param>
        public override void Write(char[] value)
        {
            if (value == null)
                throw new ArgumentNullException("value");

            ThrowIfDisabled();

            WriteInternal(value, false, 0, value.Length);
        }


        /// <summary>
        /// Writes a subarray of characters to the output buffer.
        /// </summary>
        /// <param name="value">The value to be written.</param>
        /// <param name="index">Starting index in the array.</param>
        /// <param name="count">The number of characters to write.</param>
        public override void Write(char[] value, int index, int count)
        {
            if (value == null)
                throw new ArgumentNullException("value");
            if (index < 0 || index + count > value.Length)
                throw new ArgumentOutOfRangeException("index");
            if (count < 0)
                throw new ArgumentOutOfRangeException("count");

            ThrowIfDisabled();

            WriteInternal(value, false, index, count);
        }

        /// <summary>
        /// Writes a subarray to the output buffer.
        /// </summary>
        /// <param name="value">The value to be written.</param>
        /// <param name="binary">The type of items in array (byte/char).</param>
        /// <param name="index">Starting index in the array.</param>
        /// <param name="count">The number of items to write.</param>
        internal void WriteInternal(Array value, bool binary, int index, int count)
        {
            int position;
            Array buffer;
            if (count == 0) return;
            var length = count;
            int chunk;

            // writes initial sequence of characters to buffer:
            chunk = AllocateBuffer(length, binary, out buffer, out position);
            length -= chunk;
            Array.Copy(value, index, buffer, position, chunk);

            // if not all characters has been written writes the rest to the next buffer:
            if (length > 0)
            {
                AllocateBuffer(length, binary, out buffer, out position);
                Array.Copy(value, index + chunk, buffer, position, length);
            }
        }

        /// <summary>
        /// Writes a single character to the output buffer.
        /// </summary>
        /// <param name="value">The value to be written.</param>
        public override void Write(char value)
        {
            ThrowIfDisabled();

            int position;
            Array buffer;

            AllocateBuffer(1, false, out buffer, out position);
            ((char[])buffer)[position] = value;
        }


        /// <summary>
        /// Writes a string value to the output buffer.
        /// </summary>
        /// <param name="value">The value to be written.</param>
        public override void Write(string value)
        {
            ThrowIfDisabled();

            if (string.IsNullOrEmpty(value)) return;

            int position;
            Array buffer;
            var length = value.Length;
            int chunk;

            // writes initial sequence of characters to buffer:
            chunk = AllocateBuffer(length, false, out buffer, out position);
            length -= chunk;
            value.CopyTo(0, (char[])buffer, position, chunk);

            // if not all characters written then writes the rest to the next buffer:
            if (length > 0)
            {
                AllocateBuffer(length, false, out buffer, out position);
                value.CopyTo(chunk, (char[])buffer, position, length);
            }
        }

        #endregion

        #region GetLevelInfo

        public HandlerFlags CurrentFlags => _level?.flags ?? 0;

        public HandlerFlags GetLevelFlags(int levelIndex) => _levels[levelIndex - 1].flags;

        /// <summary>
        /// Gets some information about a specified level.
        /// </summary>
        /// <param name="levelIndex">Level index starting from 1.</param>
        /// <param name="filter">Filtering callback (if any).</param>
        /// <param name="size">Data size.</param>
        /// <param name="name">Optionally the level name.</param>
        public void GetLevelInfo(int levelIndex, out IPhpCallable filter, out int size, out string name)
        {
            if (levelIndex < 1 || levelIndex > Level)
                throw new ArgumentOutOfRangeException("levelIndex");

            var element = _levels[levelIndex - 1];
            filter = element.filter;
            size = element.size;
            name = GetLevelName(element);
        }

        /// <summary>
        /// Find level index by the filter callback.
        /// </summary>
        /// <param name="filter"></param>
        /// <returns></returns>
        public int FindLevelByFilter(IPhpCallable filter)
        {
            if (_levels != null && filter != null)
                for (var i = 0; i < Level; i++)
                    if (ReferenceEquals(_levels[i].filter, filter))
                        return i;

            return -1;
        }

        #endregion
    }


    /// <summary>
    /// Provides output buffering of streams.
    /// </summary>
    public class BufferedOutputStream : Stream
    {
        private BufferedOutput output;

        public BufferedOutputStream(BufferedOutput output)
        {
            this.output = output;
        }

        public override bool CanRead { get { return false; } }
        public override bool CanSeek { get { return false; } }
        public override bool CanWrite { get { return true; } }

        public override void Flush()
        {
            output.Flush();
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            output.WriteBytes(buffer, offset, count);
        }


        #region Unsupported functionality

        public override long Length
        {
            get
            {
                throw new NotSupportedException();
            }
        }

        public override long Position
        {
            get
            {
                throw new NotSupportedException();
            }
            set
            {
                throw new NotSupportedException();
            }
        }

        public override void SetLength(long value)
        {
            throw new NotSupportedException();
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            throw new NotSupportedException();
        }

        #endregion

    }
}
