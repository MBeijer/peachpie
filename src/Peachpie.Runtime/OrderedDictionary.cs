using System;
using System.Buffers;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.CompilerServices;
using System.Threading;
using Pchp.Core.Utilities;
using TValue = Pchp.Core.PhpValue;

namespace Pchp.Core
{
    #region SetOperations

    /// <summary>
    /// Implemented set operations over arrays.
    /// </summary>
    public enum SetOperations
    {
        Difference = 0,
        Intersection = 1,
    }

    #endregion

    #region IntStringKey

    /// <summary>
    /// Represents both integer or string array key.
    /// </summary>
    [DebuggerDisplay("[{Object}]")]
    [DebuggerNonUserCode, DebuggerStepThrough]
    public readonly struct IntStringKey : IEquatable<IntStringKey>, IComparable<IntStringKey>
    {
        /// <summary>
        /// <pre>new IntStringKey( "" )</pre>
        /// </summary>
        internal static readonly IntStringKey EmptyStringKey = new IntStringKey(string.Empty);

        /// <summary>An invalid <see cref="IntStringKey"/> value.</summary>
        internal static readonly IntStringKey InvalidKey = new IntStringKey(~"".GetHashCode(), "");

        /// <summary>Whether this is the <see cref="InvalidKey"/>.</summary>
        internal bool IsInvalid => this.Equals(InvalidKey);

        [DebuggerNonUserCode, DebuggerStepThrough]
        public class EqualityComparer : IEqualityComparer<IntStringKey>
        {
            public static readonly EqualityComparer/*!*/ Default = new EqualityComparer();

            public bool Equals(IntStringKey x, IntStringKey y) => x._ikey == y._ikey && x._skey == y._skey;

            public int GetHashCode(IntStringKey x) => (int)x._ikey;
        }

        /// <summary>
        /// Max value of <see cref="Integer"/>.
        /// </summary>
        internal const long MaxKeyValue = long.MaxValue;

        /// <summary>
        /// Integer value iff <see cref="IsString"/> return <B>false</B>.
        /// </summary>
        public long Integer => _ikey;

        private readonly long _ikey; // Holds string hashcode if skey != null

        /// <summary>
        /// String value iff <see cref="IsString"/> return <B>true</B>.
        /// </summary>
        public string String => _skey;

        private readonly string _skey;

        /// <summary>
        /// Gets array key, <see cref="string"/> or <see cref="long"/> as object.
        /// </summary>
        public object Object => _skey ?? (object)_ikey;

        /// <summary>
        /// Gets value indicating the key is an empty string.
        /// Equivalent to <see cref="EmptyStringKey"/> which is <c>""</c>.
        /// </summary>
        public bool IsEmpty => Equals(EmptyStringKey);

        private IntStringKey(long ikey, string skey)
        {
            _ikey = ikey;
            _skey = skey;
        }

        public IntStringKey(long key) : this(key, null)
        { }

        public IntStringKey(string/*!*/ key) : this(key.GetHashCode(), key)
        { }

        public static implicit operator IntStringKey(int value) => new IntStringKey(value);

        public static implicit operator IntStringKey(long value) => new IntStringKey(value);

        public static implicit operator IntStringKey(string value) => FromString(value);

        public static implicit operator IntStringKey(PhpString value) => FromString(value.ToString());

        public static implicit operator IntStringKey(PhpValue value) => Convert.ToIntStringKey(value);

        public static implicit operator IntStringKey(PhpAlias value) => Convert.ToIntStringKey(value.Value);

        public static implicit operator IntStringKey(PhpNumber value) => new IntStringKey(value.ToLong());

        public static bool operator ==(IntStringKey a, long b) => a.Integer == b && a.IsInteger;

        public static bool operator !=(IntStringKey a, long b) => a.IsString || a.Integer != b;

        /// <summary>
        /// Creates the <see cref="IntStringKey"/> from a string representation.
        /// Checks for numeric value, and creates either string key or int key.
        /// </summary>
        /// <param name="value">A string or <c>null</c>.</param>
        /// <returns>Properly created key.</returns>
        public static IntStringKey FromString(string value) => value != null ? Convert.StringToArrayKey(value) : EmptyStringKey;

        internal static IntStringKey FromObject(object key)
        {
            return key switch
            {
                string str => str,
                long l => l,
                int i => i,
                PhpString phps => phps,
                PhpNumber n => n,
                _ => throw new ArgumentException(null, nameof(key)),
            };
        }

        public bool IsString => !IsInteger;

        public bool IsInteger => ReferenceEquals(_skey, null);

        public override int GetHashCode() => unchecked((int)_ikey);

        public override bool Equals(object obj) => obj switch
        {
            string skey => Equals(skey),
            long lkey => Equals(lkey),
            int ikey => Equals(ikey),
            IntStringKey key => Equals(key),
            _ => false,
        };

        public bool Equals(IntStringKey other) => _ikey == other._ikey && _skey == other._skey;

        public bool Equals(int ikey) => _ikey == ikey && IsInteger;

        public bool Equals(long lkey) => _ikey == lkey && IsInteger;

        public bool Equals(string skey) => _skey == skey && IsString;

        public override string ToString() => _skey ?? _ikey.ToString(Context.InvariantNumberFormatInfo);

        public int CompareTo(IntStringKey other)
        {
            if (IsInteger)
            {
                if (other.IsInteger)
                    return _ikey.CompareTo(other._ikey);
                else
                    return string.CompareOrdinal(Convert.ToString(_ikey), other._skey);
            }
            else
            {
                if (other.IsInteger)
                    return string.CompareOrdinal(_skey, Convert.ToString(other._ikey));
                else
                    return string.CompareOrdinal(_skey, other._skey);
            }
        }
    }

    #endregion

    /// <summary>
    /// Implementation of dictionary that keeps order of contained items.
    /// </summary>
    /// <remarks>
    /// Not thread safe.
    /// </remarks>
    [DebuggerNonUserCode]
    [DebuggerDisplay("dictionary (count = {Count})")]
    public sealed class OrderedDictionary/*<TValue>*/ : IEnumerable<KeyValuePair<IntStringKey, TValue>>, IEnumerable<TValue>
    {
        #region ArrayHelper

        private static class ArrayHelper
        {
            public static Bucket[] GetBucketArray(uint size) => size == 0 ? Array.Empty<Bucket>() : new Bucket[size];

            public static void Free(Bucket[] array) { } // ArrayPool<Bucket>.Shared.Return(array, clearArray: true);

            public static void Resize<T>(ref T[] array, int oldsize, uint newsize)
            {
                //Array.Resize(ref this._data, (int)size); // slower

                var newarray = new T[newsize];

                Array.Copy(array, 0, newarray, 0, oldsize); // faster than Memory<T>.CopyTo() and Array.Resize<T>

                array = newarray;
            }
        }

        #endregion

        [DebuggerDisplay("{DebugDisplay,nq}")]
        internal struct Bucket
        {
            private string DebugDisplay => IsDeleted ? "undefined" : $"[{Key}] = {Value}";

            /// <summary>
            /// Chain links are one-based so zero-initialized buckets have no links.
            /// </summary>
            public int Next;

            // This slot owns the chain head for its physical index, independently
            // of the entry stored here. It stays live even when the entry is deleted.
            public int Head;

            /// <summary>
            /// The bucket key.
            /// </summary>
            public IntStringKey Key;

            /// <summary>
            /// The bucket value.
            /// </summary>
            public TValue Value;

            public readonly (IntStringKey, TValue) AsTuple() => (Key, Value);

            public readonly KeyValuePair<IntStringKey, TValue> AsKeyValuePair() => new KeyValuePair<IntStringKey, TValue>(Key, Value);

            /// <summary>
            /// The value has been deleted - is not initialized.
            /// </summary>
            public readonly bool IsDeleted => Key.IsInvalid;
        }

        /// <summary>Bucket representing a missing entry.</summary>
        private static Bucket s_missingBucket = new Bucket { Key = IntStringKey.InvalidKey, Value = default/*NULL*/ };

        /// <summary>Initial capacity when the caller provides no size. Must be power of 2.</summary>
        private const uint _defaultCapacity = 4;

        // Short lists often end after one or two appends. Keep the larger initial
        // allocation for keyed inserts, which also need room for hash chains.
        private const uint _appendCapacity = 2;

        private const int _invalidIndex = -1;

        private int           _mask = -1; // negative for packed arrays, otherwise the chain head mask
        private Bucket[]/*!*/ _data;     // table
        private int           _dataUsed;          // number of used elements so far => Index for next insertion
        private int           _dataDeleted;       // number of deleted elements within (0.._dataUsed] => Count = _dataUsed - _dataDeleted

        //int nInternalPointer;   // intrinsic enumerator pointer
        private long _maxIntKey;        // the maximum used integer key, used for adding elements at the end of collection. Always greater or equal to -1.

        /// <summary>
        /// Additional references sharing this object.
        /// Values greater than <c>zero</c> indicated the object is shared and should not be modified directly.
        /// </summary>
        private int _refs;

        // Empty literals share this table for the lifetime of the process. Keep it
        // permanently shared without contending on its reference count per request.
        internal static readonly OrderedDictionary SharedEmpty = new OrderedDictionary { _refs = 1 };

        private static bool _isPowerOfTwo(uint x) => (x & (x - 1)) == 0;

        private static uint _tableSize(uint capacity)
        {
            return System.Numerics.BitOperations.RoundUpToPowerOf2(capacity);
        }

        private long _get_max_int_key()
        {
            long max = -1;
            var data = this._data;
            for (var i = 0; i < this._dataUsed; i++)
            {
                ref var k = ref data[i];
                if (!k.IsDeleted && k.Key.IsInteger && k.Key.Integer > max)
                {
                    max = k.Key.Integer;
                }
            }

            return max;
        }

        public OrderedDictionary(uint capacity)
        {
            _initialize(capacity);
        }

        public OrderedDictionary()
        {
            _initialize(0);
        }

        /// <summary>
        /// Creates clone of the given object.
        /// </summary>
        private OrderedDictionary(OrderedDictionary from, bool grow)
        {
            if (from == null) throw new ArgumentNullException(nameof(from));

            // A full shared table would otherwise be copied and immediately resized.
            _dataUsed = from._dataUsed;
            _dataDeleted = from._dataDeleted;
            _maxIntKey = from._maxIntKey;
            _data = ArrayHelper.GetBucketArray(grow ? from.NextSize() : (uint)from._data.Length);
            CopyBucketsFrom(from);

            _mask = from._mask;
            if (!IsPacked && grow)
            {
                _rehash(_dataUsed);
            }
            else
            {
                // Even unused slots can hold chain heads for entries in the used range.
                for (int i = _dataUsed; i <= _mask; i++)
                {
                    _data[i].Head = from._data[i].Head;
                }
            }
        }

        internal OrderedDictionary/*!*/AddRef()
        {
            if (this != SharedEmpty)
                Interlocked.Increment(ref _refs);
            return this;
        }

        internal void DropRef()
        {
            if (this != SharedEmpty)
                Interlocked.Decrement(ref _refs);
        }

        /// <summary>
        /// Releases one <see cref="_refs"/> and creates new deeply copied instance of <see cref="OrderedDictionary"/>.
        /// </summary>
        internal OrderedDictionary ReleaseRef(bool append = false)
        {
            if (this == SharedEmpty)
                return append ? new OrderedDictionary(_defaultCapacity) : new OrderedDictionary();

            var clone = new OrderedDictionary(this, append && _dataUsed == _data.Length);

            DropRef();

            Debug.Assert(_refs >= 0);

            //

            return clone;
        }

        internal OrderedDictionary ReleaseRefForAppend() =>
            this == SharedEmpty ? new OrderedDictionary(_appendCapacity) : ReleaseRef(append: true);

        internal OrderedDictionary ReleaseRefForWrite(IntStringKey key) =>
            ReleaseRef(append: _dataUsed == _data.Length && (_dataUsed == 0 || !ContainsKey(key)));

        private void CopyBucketsFrom(OrderedDictionary cloned_from)
        {
            var data = this._data;
            var num = this._dataUsed;

            PhpAlias aliased_self = null;

            for (var i = 0; i < num; i++)
            {
                // A deleted slot can still index an unrelated key.
                ref readonly var source = ref cloned_from._data[i];
                ref var bucket = ref data[i];
                bucket.Key = source.Key;
                bucket.Head = source.Head;
                bucket.Next = source.Next;

                if (source.IsDeleted)
                {
                    continue;
                }

                if (source.Value.Object is PhpAlias alias && alias.Value.Object is PhpArray array && ReferenceEquals(array.table, cloned_from))
                {
                    bucket.Value = PhpValue.Create(aliased_self ?? (aliased_self = PhpAlias.Create(new PhpArray(this))));
                }
                else
                {
                    bucket.Value = source.Value.DeepCopy();
                }
            }
        }

        private void _initialize(uint size)
        {
            // Only the index needs a power of two. Offer an intermediate bucket
            // capacity (3, 6, 12, ...) without forcing a resize just below each power.
            uint full = _tableSize(size);
            uint compact = full - (full >> 2);
            _data = ArrayHelper.GetBucketArray(size <= compact ? compact : full);
            _mask = -1; // no keys
            _dataUsed = 0;
            _dataDeleted = 0;
            //nInternalPointer = _invalidIndex;
            _maxIntKey = -1;
        }

        private uint NextSize(uint initialCapacity = _defaultCapacity) =>
            _data.Length == 0 ? initialCapacity : _tableSize((uint)_data.Length + 1);

        private void _resize(uint initialCapacity = _defaultCapacity)
        {
            uint size = NextSize(initialCapacity);
            Debug.Assert(size > _data.Length);
            Debug.Assert(_isPowerOfTwo(size));

            if (_data.Length == 0)
            {
                _data = ArrayHelper.GetBucketArray(size);
            }
            else if (_data.Length == 2 && IsPacked)
            {
                var previous = _data;
                _data = ArrayHelper.GetBucketArray(size);
                _data[0] = previous[0];
                _data[1] = previous[1];
            }
            else
            {
                ArrayHelper.Resize(ref _data, _dataUsed, size);
                // Only the copied slots can contain old chain heads.
                if (!IsPacked) _rehash(_dataUsed);
            }
        }

        // Use the largest power of two that fits in the bucket array.
        // Compact capacities (3, 6, 12, ...) have at most 1.5 entries per head on average.
        private static int HashMask(int length) => (1 << System.Numerics.BitOperations.Log2((uint)length)) - 1;

        private void _rehash(int headsToClear = int.MaxValue)
        {
            var data = _data.AsSpan();
            if (data.IsEmpty)
            {
                _mask = -1;
                return;
            }

            _mask = HashMask(data.Length);
            int end = Math.Min(_mask + 1, headsToClear);
            for (int i = 0; i < end; i++)
            {
                data[i].Head = 0;
            }

            for (var i = this._dataUsed - 1; i >= 0; i--)
            {
                ref var bucket = ref data[i];

                if (bucket.IsDeleted)
                {
                    bucket.Next = 0;
                    continue;
                }

                ref var index = ref data[_index(bucket.Key)].Head;

                bucket.Next = index;
                index = i + 1;
            }

            //

            _debug_check();
        }

        private ref int _hashHead(IntStringKey key) => ref _data[_index(key)].Head;

        private int _index(IntStringKey key) => unchecked(_mask & (int)key.Integer);

        [Conditional("DEBUG")]
        private void _debug_check()
        {
            if (IsPacked)
            {
                Debug.Assert(this._dataDeleted == 0, "packed array has holes!");
            }
            else
            {

            }
        }

        #region Properties

        /// <summary>
        /// Number of items in the dictionary.
        /// </summary>
        public int Count => _dataUsed - _dataDeleted;

        public TValue this[IntStringKey key]
        {
            get => FindBucket(key).Value;
            set => SetValue(key, value);
        }

        /// <summary>
        /// Gets value indicating the array was created in such sequence of operations
        /// so it only contains numeric keys (0..Count] in ascending order.
        /// </summary>
        /// <remarks>Such a data structure does not need a hash table.</remarks>
        public bool IsPacked => _mask < 0;

        /// <summary>
        /// Gets value indicating the object is being shared.
        /// </summary>
        public bool IsShared => _refs != 0;

        #endregion

        #region IColection<TValue> Values

        private sealed class ValuesCollection : ICollection<TValue>
        {
            private readonly OrderedDictionary/*<TValue>*/ _array;

            public ValuesCollection(OrderedDictionary/*<TValue>*/ array)
            {
                _array = array;
            }

            public int Count => _array.Count;

            public bool IsReadOnly => true;

            public void Add(TValue item) => throw new NotSupportedException();

            public void Clear() => throw new NotSupportedException();

            public bool Remove(TValue item) => throw new NotSupportedException();

            public bool Contains(TValue item)
            {
                var enumerator = _array.GetEnumerator();
                while (enumerator.MoveNext())
                {
                    if (enumerator.CurrentValue.Equals(item)) return true;
                }

                return false;
            }

            public void CopyTo(TValue[] array, int arrayIndex) => _array.CopyTo(array.AsSpan(arrayIndex));

            public IEnumerator<TValue> GetEnumerator()
            {
                if (Count != 0)
                {
                    return new Enumerator(_array);
                }
                else
                {
                    return EmptyEnumerator<TValue>.Instance;
                }
            }

            IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
        }

        public ICollection<TValue> Values => new ValuesCollection(this);

        #endregion

        #region ICollection<IntStringKey> Keys

        private sealed class KeysCollection : ICollection<IntStringKey>
        {
            private readonly OrderedDictionary/*<TValue>*/ _array;

            public KeysCollection(OrderedDictionary/*<TValue>*/ array)
            {
                _array = array;
            }

            public int Count => _array.Count;

            public bool IsReadOnly => true;

            public void Add(IntStringKey item) => throw new NotSupportedException();

            public void Clear() => throw new NotSupportedException();

            public bool Remove(IntStringKey item) => throw new NotSupportedException();

            public bool Contains(IntStringKey item) => _array.ContainsKey(item);

            public void CopyTo(IntStringKey[] array, int arrayIndex)
            {
                if (array == null || arrayIndex < 0 || (arrayIndex + _array.Count) > array.Length)
                    throw new ArgumentException();

                var enumerator = _array.GetEnumerator();
                while (enumerator.MoveNext())
                {
                    array[arrayIndex++] = enumerator.CurrentKey;
                }
                // FastEnumerator does not have to be disposed
            }

            public IEnumerator<IntStringKey> GetEnumerator()
            {
                if (Count != 0)
                {
                    return new Enumerator(_array);
                }
                else
                {
                    return EmptyEnumerator<IntStringKey>.Instance;
                }
            }

            IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
        }

        public ICollection<IntStringKey> Keys => new KeysCollection(this);

        #endregion

        #region Methods: Add*, Get*, Remove, TryRemoveLast, Clear

        /// <summary>
        /// Gets index of the item within private <see cref="_data"/> array.
        /// </summary>
        /// <param name="key">Key to find.</param>
        /// <returns>Index of the bucket or <see cref="_invalidIndex"/> if key was not found.</returns>
        private ref Bucket FindBucket(IntStringKey key)
        {
            if (IsPacked)
            {
                // packed array
                // NOTE: packed array cannot be larger than Int32.MaxValue

                if (key.IsInteger && key.Integer >= 0 && key.Integer < _dataUsed)
                {
                    Debug.Assert(!_data[key.Integer].IsDeleted);
                    return ref _data[key.Integer];
                }
                else
                {
                    Debug.Assert(s_missingBucket.IsDeleted);
                    Debug.Assert(s_missingBucket.Value.IsNull);
                    return ref s_missingBucket;
                }
            }
            else
            {
                // indexed array

                var index = _hashHead(key);

                while (index != 0)
                {
                    ref var bucket = ref _data[index - 1];
                    if (key.Equals(bucket.Key))
                    {
                        return ref bucket;
                    }

                    index = bucket.Next;
                }

                //
                Debug.Assert(s_missingBucket.IsDeleted);
                Debug.Assert(s_missingBucket.Value.IsNull);
                return ref s_missingBucket;
            }
        }

        /// <summary>
        /// Tries to get value at specified key.
        /// </summary>
        /// <param name="key">Key to lookup.</param>
        /// <param name="value">If key is in the collection, gets the associated value. Otherwise gets <c>default</c>.</param>
        /// <returns>True if the item was found in the collection.</returns>
        public bool TryGetValue(IntStringKey key, out TValue value)
        {
            ref var bucket = ref FindBucket(key);
            if (bucket.Key.IsInvalid == false)
            {
                value = bucket.Value;
                return true;
            }
            else
            {
                value = default;
                return false;
            }
        }

        /// <summary>
        ///
        /// </summary>
        /// <param name="key"></param>
        /// <returns></returns>
        public TValue GetValueOrNull(IntStringKey key) => FindBucket(key).Value;

        /// <summary>
        /// Ensures the item is present in the collection and gets a reference to it.
        /// </summary>
        internal ref TValue EnsureValue(IntStringKey key)
        {
            Debug.Assert(!IsShared);

            ref var bucket = ref FindBucket(key);
            if (bucket.Key.IsInvalid == false)
            {
                return ref bucket.Value;
            }
            else
            {
                // add NULL item:
                return ref Add_Impl(key, TValue.Null);
            }
        }

        /// <summary>
        /// Gets value indicating the item with given <paramref name="key"/> is in the collection.
        /// </summary>
        /// <param name="key">Key to be checked.</param>
        /// <returns><c>true</c> iff an item with the key exists.</returns>
        public bool ContainsKey(IntStringKey key) => FindBucket(key).Key.IsInvalid == false;

        /// <summary>
        /// Assigns value using PHP's assign operator.
        /// </summary>
        /// <param name="key">Key.</param>
        /// <param name="value">Non-aliased value to be assigned.</param>
        public void AssignValue(IntStringKey key, TValue value)
        {
            Debug.Assert(!IsShared);

            ref var bucket = ref FindBucket(key);
            if (bucket.Key.IsInvalid == false)
            {
                Operators.SetValue(ref bucket.Value, value);
            }
            else
            {
                Add_Impl(key, value);
            }
        }

        /// <summary>
        /// Sets the value at given key.
        /// Previous value will be overriden.
        /// </summary>
        private void SetValue(IntStringKey key, TValue value)
        {
            Debug.Assert(!IsShared);

            ref var bucket = ref FindBucket(key);
            if (bucket.Key.IsInvalid == false)
            {
                bucket.Value = value;
            }
            else
            {
                Add_Impl(key, value);
            }
        }

        /// <summary>
        /// Adds value to the end of collection with newly assigned numeric key.
        /// </summary>
        public void Add(TValue value)
        {
            var key = _maxIntKey;
            // Removing the final entry can leave a packed table with a gap in
            // its next integer key. Only append directly when the key is dense.
            int i = _dataUsed;
            if (IsPacked && key == i - 1)
            {
                if (i == _data.Length) _resize(_appendCapacity);
                ref var bucket = ref _data[i];
                bucket.Key = i;
                bucket.Value = value;
                _maxIntKey = i;
                _dataUsed = i + 1;
                return;
            }

            if (key < IntStringKey.MaxKeyValue)
            {
                Add_NoCheck(new IntStringKey(_maxIntKey = key + 1), value);
            }
            else
            {
                PhpException.NextArrayKeyUnavailable();
            }
        }

        /// <summary>
        /// Adds item at the end of collection.
        /// Does not check the <paramref name="key"/> exists already!
        /// Updates <see cref="_maxIntKey"/> if necessary.
        /// </summary>
        /// <param name="key">Item key.</param>
        /// <param name="value">Item value.</param>
        internal ref TValue Add_Impl(IntStringKey key, TValue value)
        {
            ref var bucket = ref Add_NoCheck(key, value);

            if (key.IsInteger && key.Integer > _maxIntKey)
            {
                _maxIntKey = key.Integer;
            }

            return ref bucket.Value;
        }

        /// <summary>
        /// Adds item at the end of collection.
        /// Does not check the <paramref name="key"/> exists already!
        /// Does not update <see cref="_maxIntKey"/>.
        /// </summary>
        /// <param name="key">Item key.</param>
        /// <param name="value">Item value.</param>
        private ref Bucket Add_NoCheck(IntStringKey key, TValue value)
        {
            /*
            Debug.Assert(FindBucket(key).Key.IsInvalid);
            Debug.Assert(!IsShared);
            */

            var i = _dataUsed;
            if (i == _data.Length)
            {
                _resize();
            }

            ref var bucket = ref _data[i];

            bucket.Key = key;
            bucket.Value = value;

            this._dataUsed = i + 1; // TODO: Overflow check

            // hash table

            if (IsPacked)
            {
                if (key == i) return ref bucket;

                // Packed tables have zeroed heads. Only rebuild the index
                // if there are preceding integer keys to link.
                if (i != 0)
                {
                    _rehash(headsToClear: 0);
                    return ref bucket;
                }
                _mask = HashMask(_data.Length);
            }

            ref var index = ref _hashHead(key);
            bucket.Next = index;
            index = i + 1;
            return ref bucket;
        }

        /// <summary>
        /// Remove item with given key.
        /// </summary>
        /// <returns><c>true</c> if the item was found and removed, otherwise <c>false</c>.</returns>
        public bool Remove(IntStringKey key)
        {
            Debug.Assert(!IsShared);

            //var i = FindEntry(key);
            //if (i >= 0)
            //{
            //    RemoveBucket(i);
            //    return true;
            //}
            //else
            //{
            //    return false;
            //}

            if (IsPacked)
            {
                // packed array

                var i = key.Integer;
                if (i >= 0 && i < this._dataUsed && key.IsInteger)
                {
                    _data[i] = new Bucket { Key = IntStringKey.InvalidKey };

                    if (i == _dataUsed - 1)
                    {
                        _dataUsed--; // deleting last entry, will be reused
                    }
                    else
                    {
                        // deleting somewhere inside the allocated array:
                        _dataDeleted++;

                        _rehash(headsToClear: 0);
                    }

                    return true;
                }
                else
                {
                    return false;
                }
            }
            else
            {
                // indexed array

                ref var i = ref _hashHead(key);
                while (i != 0)
                {
                    ref var bucket = ref this._data[i - 1];
                    if (key.Equals(bucket.Key))
                    {
                        bucket.Key = IntStringKey.InvalidKey;
                        bucket.Value = default;

                        if (i == _dataUsed)
                        {
                            _dataUsed--; // deleting last entry, will be reused
                        }
                        else
                        {
                            _dataDeleted++; // hole
                        }

                        i = bucket.Next; // unlink bucket from the linked list

                        return true;
                    }

                    i = ref bucket.Next;
                }

                return false;
            }
        }

        public bool TryRemoveFirst(out KeyValuePair<IntStringKey, TValue> value)
        {
            var enumerator = GetEnumerator();
            if (enumerator.MoveNext())
            {
                value = enumerator.Current;
                enumerator.DeleteCurrent();

                // array_shift updates the next free index if necessary
                if (value.Key.Integer == _maxIntKey && value.Key.IsInteger)
                {
                    _maxIntKey = _get_max_int_key();
                }

                return true;
            }

            //

            value = default;
            return false;
        }

        /// <summary>
        /// Remove the last item in the array and return it, if it exists. If the next free index was its index,
        /// decrement it (semantics of <c>array_pop</c>).
        /// </summary>
        /// <param name="value">The removed item with its key.</param>
        /// <returns><c>true</c> if the array was non-empty and the item was removed, otherwise <c>false</c></returns>
        public bool TryRemoveLast(out KeyValuePair<IntStringKey, TValue> value)
        {
            var enumerator = GetEnumerator();
            if (enumerator.MoveLast())
            {
                value = enumerator.Current;
                enumerator.DeleteCurrent();

                // array_pop decrements the next free index if it removed the last record before it
                if (value.Key.IsInteger)
                {
                    var intkey = value.Key.Integer;
                    if (intkey == _maxIntKey && intkey >= 0)
                    {
                        _maxIntKey--;
                    }
                }

                return true;
            }

            //

            value = default;
            return false;
        }

        /// <summary>Insert a numeric prefix and renumber the existing integer keys.</summary>
        internal void PrependValues(ReadOnlySpan<TValue> values)
        {
            Debug.Assert(!IsShared && !values.IsEmpty);

            int count = values.Length;
            int used = checked(_dataUsed + count);
            var old = _data;
            if (used > _data.Length)
            {
                // Grow directly into the final layout, without copying or hashing twice.
                uint size = _tableSize((uint)used);
                _data = ArrayHelper.GetBucketArray(size);
            }

            if (IsPacked)
            {
                // Work backwards for an in-place shift. The keys stay dense.
                for (int i = used - 1; i >= count; i--)
                {
                    _data[i].Value = old[i - count].Value;
                    _data[i].Key = i;
                }
                _maxIntKey = used - 1;
            }
            else
            {
                Array.Copy(old, 0, _data, count, _dataUsed);
            }

            for (int i = 0; i < count; i++)
            {
                _data[i].Key = i;
                _data[i].Value = values[i].GetValue();
            }

            _dataUsed = used;
            if (!ReferenceEquals(old, _data)) ArrayHelper.Free(old);
            if (!IsPacked) ReindexIntegers(0);
        }

        /// <summary>
        /// Prepends an item.
        /// </summary>
        /// <remarks>Used mostly by <c>array_unshift</c>.</remarks>
        public void AddFirst(IntStringKey key, TValue value)
        {
            Debug.Assert(!IsShared);

            if (Count == 0)
            {
                // no items, normal add:
                Add_Impl(key, value);
                return;
            }

            if (ContainsKey(key))
            {
                throw new ArgumentException();
            }

            if (this._dataDeleted == 0 || !this._data[0].IsDeleted)
            {
                // move items and create hole at beginning:
                if (this._dataUsed == this._data.Length)
                {
                    _resize();
                }

                Array.Copy(this._data, 0, this._data, 1, this._dataUsed); // faster
                //this.arData.AsMemory(0, this._dataUsed).CopyTo(this.arData.AsMemory(1, this._dataUsed)); // slower
                _data[0] = new Bucket { Key = IntStringKey.InvalidKey };
                Debug.Assert(this._data[0].IsDeleted);

                this._dataUsed++;
                this._dataDeleted++;

                _rehash();
            }

            Debug.Assert(!IsPacked); // must be indexed array (Count != 0 && there is deleted a bucket)

            ref var bucket = ref this._data[0];
            bucket.Key = key;
            bucket.Value = value;

            ref var index = ref _hashHead(key);
            bucket.Next = index;
            index = 1;

            //

            this._dataDeleted--;
        }

        /// <summary>
        /// Clears the data.
        /// </summary>
        public void Clear()
        {
            Debug.Assert(!IsShared);

            // just drop everything:
            _initialize(0);
        }

        #endregion

        #region CopyTo

        /// <summary>
        /// Copy key-value pairs into given array.
        /// </summary>
        /// <param name="array">Target array.</param>
        /// <param name="arrayIndex">Index where to start copying in <paramref name="array"/>.</param>
        public void CopyTo(KeyValuePair<IntStringKey, TValue>[] array, int arrayIndex)
        {
            if (array == null || arrayIndex < 0 || (arrayIndex + this.Count) > array.Length)
                throw new ArgumentException();

            var enumerator = GetEnumerator();
            while (enumerator.MoveNext())
            {
                array[arrayIndex++] = enumerator.Current;
            }
            // FastEnumerator does not have to be disposed
        }

        /// <summary>
        /// Copy values into given array.
        /// </summary>
        /// <param name="array">Target array.</param>
        /// <param name="arrayIndex">Index where to start copying in <paramref name="array"/>.</param>
        public void CopyTo(TValue[] array, int arrayIndex)
        {
            if (array == null || arrayIndex < 0 || (arrayIndex + this.Count) > array.Length)
                throw new ArgumentException();

            var enumerator = GetEnumerator();
            while (enumerator.MoveNext())
            {
                array[arrayIndex++] = enumerator.CurrentValue;
            }
            // FastEnumerator does not have to be disposed
        }

        /// <summary>
        /// Copy values into given array.
        /// </summary>
        /// <param name="array">Target array.</param>
        public void CopyTo(Span<TValue> array)
        {
            var enumerator = GetEnumerator();
            var arrayIndex = 0;
            while (enumerator.MoveNext())
            {
                array[arrayIndex++] = enumerator.CurrentValue;
            }
            // FastEnumerator does not have to be disposed
        }

        #endregion

        #region Shuffle, Reverse, Sort, SetOperation

        /// <summary>
        /// Shiffles order of the items randomly.
        /// </summary>
        public void Shuffle(Random/*!*/generator)
        {
            if (generator == null)
            {
                throw new ArgumentNullException(nameof(generator));
            }

            if (this.Count <= 1)
            {
                // nothing to shuffle
                return;
            }

            // shuffle and compact elements:

            var newData = ArrayHelper.GetBucketArray((uint)_data.Length);
            var i = 0; // where to put next element

            var enumerator = GetEnumerator();
            while (enumerator.MoveNext())
            {
                var current = enumerator.Current;
                ref var bucket = ref newData[i];

                var j = generator.Next(i + 1); // [0 .. i)
                if (j < i)
                {
                    // [i] = [j]
                    // [j] = current
                    bucket = newData[j];
                    bucket = ref newData[j];
                }

                bucket.Key = current.Key;
                bucket.Value = current.Value;

                i++;
            }

            ArrayHelper.Free(
                Interlocked.Exchange(ref _data, newData) // _data = newData;
            );

            _dataDeleted = 0;
            _dataUsed = i;
            //nInternalPointer = 0;

            _rehash(headsToClear: 0);
        }

        /// <summary>
        /// Reverses order of the items.
        /// </summary>
        public void Reverse()
        {
            if (Count <= 1)
            {
                return;
            }

            // copy elements in reverse order and compact:

            var newData = ArrayHelper.GetBucketArray((uint)_data.Length);
            var i = Count; // where to put next element

            var enumerator = GetEnumerator();
            while (enumerator.MoveNext())
            {
                var current = enumerator.Current;
                ref var bucket = ref newData[--i];

                bucket.Key = current.Key;
                bucket.Value = current.Value;
            }

            ArrayHelper.Free(
                Interlocked.Exchange(ref _data, newData)
            );

            _dataUsed = Count; // before changing _dataDeleted !!
            _dataDeleted = 0;
            //nInternalPointer = 0;

            _rehash(headsToClear: 0);
        }

        /// <summary>Helper comparer that wraps <see cref="IComparer{KeyValuePair}"/>.</summary>
        private sealed class BucketsComparer : IComparer<Bucket>
        {
            private readonly IComparer<KeyValuePair<IntStringKey, TValue>>/*!*/_comparer;

            /// <summary>
            /// Gets value indicating the comparer returned a positive value at some point.
            /// </summary>
            public bool DidSwap { get; private set; }

            public BucketsComparer(IComparer<KeyValuePair<IntStringKey, TValue>> comparer)
            {
                _comparer = comparer ?? throw new ArgumentNullException(nameof(comparer));
            }

            public int Compare(Bucket x, Bucket y)
            {
                if (x.IsDeleted) { return y.IsDeleted ? 0 : +1; }   // keep undefined entries on right
                if (y.IsDeleted) { DidSwap = true; return -1; }     // move undefined entries to right

                // compare

                var cmp = _comparer.Compare(x.AsKeyValuePair(), y.AsKeyValuePair());
                if (cmp < 0) DidSwap = true;
                return cmp;
            }
        }

        /// <summary>
        /// Sorts the collection.
        /// </summary>
        public void Sort(IComparer<KeyValuePair<IntStringKey, TValue>>/*!*/comparer)
        {
            // TODO: packed array - KEY ASC already sorted

            if (Count > 1)
            {
                var bucketcomparer = new BucketsComparer(comparer);
                Array.Sort(this._data, 0, _dataUsed, bucketcomparer);

                // array was compacted,
                // holes (deleted items) moved to the end
                this._dataUsed = Count;
                this._dataDeleted = 0;
                //this.nInternalPointer = 0;

                _rehash();
            }
        }

        /// <summary>
        /// Helper comparer for array of indices into array of hash tables. Used for <c>multisort</c>.
        /// </summary>
        private sealed class MultisortComparer : IComparer<Bucket[]>
        {
            private readonly IComparer<KeyValuePair<IntStringKey, TValue>>[]/*!*/ comparers;

            private readonly int length;

            public MultisortComparer(IComparer<KeyValuePair<IntStringKey, TValue>>[]/*!*/ comparers, int length)
            {
                this.comparers = comparers;
                this.length = length;
            }

            public int Compare(Bucket[] x, Bucket[] y)
            {
                Debug.Assert(x != null && y != null);
                Debug.Assert(x.Length == y.Length);

                for (var i = 0; i < x.Length; i++)
                {
                    var cmp = comparers[i].Compare(x[i].AsKeyValuePair(), y[i].AsKeyValuePair());
                    if (cmp != 0)
                    {
                        return cmp;
                    }
                }

                return 0;
            }
        }

        public static void Sort(
            int count,
            PhpArray[]/*!*/ hashtables,
            IComparer<KeyValuePair<IntStringKey, TValue>>[]/*!*/ comparers)
        {
            Debug.Assert(hashtables != null);

            // create matrix Count*N with indices to hashtables
            var idx = new Bucket[count][]; // rows of our sort algorithm, we will be swapping entire rows

            for (var i = 0; i < idx.Length; i++)
            {
                idx[i] = new Bucket[hashtables.Length];
            }

            for (var h = 0; h < hashtables.Length; h++)
            {
                var table = hashtables[h].table;

                Debug.Assert(table.Count == count);

                var data = table._data;
                var ndata = table._dataUsed;
                var n = 0;

                for (var i = 0; i < ndata && n < count; i++)
                {
                    ref var bucket = ref data[i];
                    if (bucket.IsDeleted == false)
                    {
                        idx[n++][h] = bucket;
                    }
                }
            }

            // sort indices
            Array.Sort(idx, comparer: new MultisortComparer(comparers, hashtables.Length));

            //
            for (var h = 0; h < hashtables.Length; h++)
            {
                var table = hashtables[h].table;
                hashtables[h].RestartIntrinsicEnumerator();

                var ikey = 0;
                for (var i = 0; i < count; i++)
                {
                    ref var bucket = ref idx[i][h];
                    if (bucket.Key.IsInteger)
                    {
                        bucket.Key = ikey++;
                    }

                    table._data[i] = bucket;
                }

                table._dataUsed = count;
                table._dataDeleted = 0;
                table._maxIntKey = ikey - 1;

                if (ikey == count)
                {
                    // The reorder can turn an indexed table back into a packed
                    // one. Drop all old heads, including those past Count.
                    for (int i = 0; i < table._data.Length; i++)
                        table._data[i].Head = 0;
                    table._mask = -1; // packed now for sure
                }
                else
                {
                    Debug.Assert(!table.IsPacked);
                    table._rehash();
                }
            }
        }

        public OrderedDictionary/*<TValue>*//*!*/SetOperation(SetOperations op, PhpArray/*<TValue>*/[]/*!!*/others, IComparer<KeyValuePair<IntStringKey, TValue>>/*!*/comparer)
        {
            Debug.Assert(op == SetOperations.Difference || op == SetOperations.Intersection);
            Debug.Assert(others != null, "others == null");
            Debug.Assert(comparer != null, "comparer == null");

            if (this.Count == 0)
            {
                return new OrderedDictionary/*<TValue>*/();
            }

            var bucketcomparer = new BucketsComparer(comparer);

            //
            // create following arrays, sort them, perform the op:
            //
            // resultData[0..table_size] // will be used as the resulting array
            // array_0[0..[0]._dataUsed]
            // array_1[0..[1]._dataUsed]
            // ...
            // array_N[0..[N]._dataUsed]
            //

            var result = new OrderedDictionary((uint)Count)
            {
                _dataUsed = this.Count
            };

            var resultData = result._data;
            var resultIndexes = new int[result._dataUsed];

            var enumerator = this.GetEnumerator();
            for (var i = 0; i < resultIndexes.Length; i++)
            {
                enumerator.MoveNext(); // assert: true
                var current = enumerator.Current;
                resultData[i] = new Bucket { Key = current.Key, Value = current.Value };
                resultIndexes[i] = i;
            }
            Debug.Assert(!enumerator.MoveNext());

            Array.Sort(resultData, resultIndexes, 0, result._dataUsed, comparer: bucketcomparer); // QSort log(N)

            for (var i = 0; i < others.Length && result.Count > 0; i++)
            {
                var array = others[i]?.table;

                // two special cases:

                if (array == null || array.Count == 0)
                {
                    if (op == SetOperations.Intersection) return new OrderedDictionary/*<TValue>*/();
                    else /*if (op == SetOperations.Difference)*/ continue;
                }

                if (array == this)
                {
                    if (op == SetOperations.Intersection) continue;
                    else /*if (op == SetOperations.Difference)*/ return new OrderedDictionary/*<TValue>*/();
                }

                //

                var data = new Bucket[array._dataUsed];
                var dataLength = array.Count; // unused buckets moved to end
                //array.arData.AsMemory(0, array._dataUsed).CopyTo(data); // slower
                Array.Copy(array._data, data, array._dataUsed); // faster
                Array.Sort(data, bucketcomparer);   // QSort log(N)

                // op:

                var result_i = 0;
                var array_i = 0;

                while (result_i < result._dataUsed && array_i < dataLength)
                {
                    if (i > 0 && resultData[result_i].IsDeleted)
                    {
                        result_i++;
                        continue;
                    }

                    var cmp = bucketcomparer.Compare(resultData[result_i], data[array_i]);
                    if (cmp > 0)
                    {
                        array_i++;
                    }
                    else if (cmp < 0 ^ op == SetOperations.Difference) // cmp == 0 && difference || cmp < 0 && intersect
                    {
                        resultData[result_i] = new Bucket { Key = IntStringKey.InvalidKey };
                        Debug.Assert(resultData[result_i].IsDeleted);

                        result._dataDeleted++;
                        result_i++;
                    }
                    else
                    {
                        result_i++;
                    }
                }

                if (op == SetOperations.Intersection) // delete remaining not matched elements
                {
                    while (result_i < result._dataUsed)
                    {
                        resultData[result_i] = new Bucket { Key = IntStringKey.InvalidKey };
                        Debug.Assert(resultData[result_i].IsDeleted);
                        result._dataDeleted++;
                        result_i++;
                    }
                }
            }

            // trim _dataUsed:
            if (result._dataDeleted == result._dataUsed)
            {
                result._dataUsed = 0;
                result._dataDeleted = 0;
                //result.nNextFreeElement = 0;
            }
            else
            {
                for (var i = result._dataUsed - 1; i >= 0 && result._dataDeleted > 0 && resultData[i].IsDeleted; i--)
                {
                    result._dataDeleted--;
                    result._dataUsed--;
                }

                // nNextFreeElement
                result._maxIntKey = result._get_max_int_key();

                // restore the order
                Array.Sort(resultIndexes, resultData, 0, result._dataUsed);

                // create hash (result is most probably not packed array)
                result._rehash();
            }

            //

            return result;
        }

        #endregion

        #region ReindexAll, ReindexAndReplace

        /// <summary>
        /// Sets all keys to increasing integers according to their respective order in the list.
        /// </summary>
        public void ReindexAll()
        {
            if (IsPacked) // only if dictionary was not packed, otherwise it does not make sense
            {
                return;
            }

            Debug.Assert(!IsPacked);

            var data = this._data;
            var key = 0;

            for (var i = 0; i < _dataUsed; i++)
            {
                ref var bucket = ref data[i];
                if (!bucket.IsDeleted)
                {
                    bucket.Key = key++;
                }
            }

            if (key > 0) // only if there were any keys
            {
                this._maxIntKey = key - 1;
                this._rehash();
            }
        }

        /// <summary>
        /// Sets all keys to increasing integers according to their respective order in the list.
        /// </summary>
        /// <param name="startIndex">An index from which to start indexing.</param>
        /// <remarks>If indexing overflows a capacity of integer type it continues with <see cref="int.MinValue"/>.</remarks>
        public void ReindexIntegers(int startIndex)
        {
            if (IsPacked && startIndex == 0)
            {
                // no need for reindexing and rehashing
                return;
            }

            var data = this._data;
            var key = startIndex;

            for (var i = 0; i < _dataUsed; i++)
            {
                ref var bucket = ref data[i];
                if (!bucket.IsDeleted && bucket.Key.IsInteger)
                {
                    bucket.Key = key++;
                }
            }

            //
            if (key > startIndex) // only if there were any integer keys
            {
                this._maxIntKey = key - 1;

                _rehash();
            }
        }

        /// <summary>
        /// Replaces a part of the hashtable with specified item(s) and reindexes all integer keys in result.
        /// </summary>
        /// <param name="offset">
        /// The ordinary number of the first item to be replaced.
        /// <paramref name="offset"/> should be at least zero and at most equal as the number of items in the array.
        /// </param>
        /// <param name="length">
        /// The number of items to be replaced. Should be at least zero and at most equal
        /// to the number of items in the array.
        /// </param>
        /// <param name="replacementValues">
        /// The enumerable collection of values by which items in the range specified by
        /// <paramref name="offset"/> and <paramref name="length"/> is replaced.
        /// </param>
        /// <exception cref="ArgumentOutOfRangeException"><pararef name="offset"/> or <paramref name="length"/> has invalid value.</exception>
        public OrderedDictionary ReindexAndReplace(int offset, int length, ICollection<TValue> replacementValues)
        {
            var count = this.Count;

            if (offset < 0 || offset > count)
                throw new ArgumentOutOfRangeException(nameof(offset));
            if (length < 0 || offset + length > count)
                throw new ArgumentOutOfRangeException(nameof(length));

            var replaced = new OrderedDictionary((uint)length);

            var newcapacity = (uint)(_dataUsed + (replacementValues != null ? replacementValues.Count : 0) - length);
            var newself = new OrderedDictionary(newcapacity);

            var ikey = 0; // next integer key
            var n = 0;

            var enumerator = GetEnumerator();

            // reindex [0..offset)
            while (n < offset && enumerator.MoveNext())
            {
                ref var bucket = ref enumerator.Bucket;

                // reindexes integer keys of elements before the first replaced item:
                if (bucket.Key.IsInteger)
                {
                    bucket.Key = ikey++;
                }

                newself._data[n++] = bucket;
            }

            // remove [offset..offset+length)

            var removed = 0;
            var rkey = 0;
            while (removed++ < length && enumerator.MoveNext())
            {
                ref var bucket = ref enumerator.Bucket;
                if (bucket.Key.IsInteger)
                {
                    replaced.Add_NoCheck(rkey++, bucket.Value);
                }
                else
                {
                    replaced.Add_NoCheck(bucket.Key, bucket.Value);
                }
            }

            replaced._maxIntKey = rkey - 1;

            // adds new elements at newtarget:
            if (replacementValues != null && replacementValues.Count != 0)
            {
                foreach (var value in replacementValues)
                {
                    newself._data[n++] = new Bucket { Key = ikey++, Value = value.DeepCopy() };
                }
            }

            // reindex [offset+length..)
            while (enumerator.MoveNext())
            {
                ref var bucket = ref enumerator.Bucket;

                // reindexes integer keys of elements before the first replaced item:
                if (bucket.Key.IsInteger)
                {
                    bucket.Key = ikey++;
                }

                newself._data[n++] = bucket;
            }

            //

            newself._maxIntKey = ikey - 1;
            newself._dataUsed = n;
            newself._dataDeleted = 0;
            if (n != 0)
            {
                newself._rehash();
            }
            newself._debug_check();

            _mask = newself._mask;
            _data = newself._data;
            _dataUsed = newself._dataUsed;
            _dataDeleted = newself._dataDeleted; // 0
            _maxIntKey = newself._maxIntKey; // ikey - 1

            _debug_check();

            //

            return replaced;
        }

        #endregion

        #region IEnumerable<KeyValuePair<IntStringKey, TValue>>, IEnumerable<TValue>

        /// <summary>
        /// Enumerator object.
        /// </summary>
        internal class Enumerator : IEnumerator<KeyValuePair<IntStringKey, TValue>>, IEnumerator<TValue>, IEnumerator<IntStringKey>, IPhpEnumerator
        {
            private FastEnumerator/*!*/_enumerator;

            internal OrderedDictionary UnderlayingArray => _enumerator.UnderlayingArray;

            public Enumerator(OrderedDictionary/*<TValue>*/ array)
            {
                _enumerator = array.GetEnumerator();
            }

            public KeyValuePair<IntStringKey, TValue> Current => _enumerator.Current;

            public bool AtEnd => _enumerator.AtEnd;

            /// <summary>
            /// Current dereferenced value.
            /// </summary>
            public virtual TValue CurrentValue => _enumerator.CurrentValue.GetValue();

            public PhpAlias CurrentValueAliased => _enumerator.CurrentValueAliased;

            public TValue CurrentKey => _enumerator.CurrentKey;

            IntStringKey IEnumerator<IntStringKey>.Current => _enumerator.CurrentKey;

            TValue IEnumerator<TValue>.Current => _enumerator.CurrentValue;

            object IEnumerator.Current => _enumerator.CurrentValue.ToClr();

            KeyValuePair<TValue, TValue> IEnumerator<KeyValuePair<TValue, TValue>>.Current => new KeyValuePair<TValue, TValue>(CurrentKey, CurrentValue);

            public virtual void Dispose()
            {
                _enumerator = default;
            }

            public bool MoveFirst()
            {
                _enumerator.Reset();
                return _enumerator.MoveNext();
            }

            public bool MoveLast() => _enumerator.MoveLast();

            public bool MoveNext() => _enumerator.MoveNext();

            public bool MovePrevious() => _enumerator.MovePrevious();

            public void Reset() => _enumerator.Reset();
        }

        /// <summary>
        /// Performs enumeration on the current state of the array.
        /// Array can be changed during the enumeration with no effect to this enumerator.
        /// </summary>
        internal sealed class ReadonlyEnumerator : Enumerator
        {
            public ReadonlyEnumerator(OrderedDictionary/*!*/array)
                : base(array.AddRef()) // enumerates over readonly copy of given array
            {

            }

            public override TValue CurrentValue => base.CurrentValue.DeepCopy();

            public override void Dispose()
            {
                UnderlayingArray.DropRef();
                base.Dispose();
            }
        }

        /// <summary>
        /// Gets enumerator object.
        /// </summary>
        IEnumerator<KeyValuePair<IntStringKey, TValue>> IEnumerable<KeyValuePair<IntStringKey, TValue>>.GetEnumerator()
        {
            if (Count != 0)
            {
                return new Enumerator(this);
            }
            else
            {
                return EmptyEnumerator<KeyValuePair<IntStringKey, TValue>>.Instance;
            }
        }

        /// <summary>
        /// Gets enumerator object.
        /// </summary>
        IEnumerator<TValue> IEnumerable<TValue>.GetEnumerator()
        {
            if (Count != 0)
            {
                return new Enumerator(this);
            }
            else
            {
                return EmptyEnumerator<TValue>.Instance;
            }
        }

        /// <summary>
        /// Gets enumerator object.
        /// </summary>
        IEnumerator IEnumerable.GetEnumerator() => ((IEnumerable<KeyValuePair<IntStringKey, TValue>>)this).GetEnumerator();

        #endregion

        #region Enumerable (value type)

        /// <summary>
        /// Enumerator not allocating any memory.
        /// </summary>
        public struct FastEnumerator
        {
            private readonly OrderedDictionary/*<TValue>*/ _array;
            private          int                           _i;

            internal OrderedDictionary UnderlayingArray => _array;

            public FastEnumerator(OrderedDictionary/*<TValue>*/ array)
                : this(array, _invalidIndex)
            {
            }

            public FastEnumerator(OrderedDictionary/*<TValue>*/ array, int i)
            {
                Debug.Assert(array != null);

                _array = array;
                _i = i;
            }

            /// <summary>
            /// Gets current key-value pair.
            /// </summary>
            public KeyValuePair<IntStringKey, TValue> Current => Bucket.AsKeyValuePair();

            /// <summary>
            /// Gets current key.
            /// </summary>
            public IntStringKey CurrentKey
            {
                get => Bucket.Key;
                internal set => Bucket.Key = value; // NOTE: array must be rehashed
            }

            /// <summary>
            /// Gets ref to current value.
            /// </summary>
            public ref TValue CurrentValue => ref Bucket.Value;

            /// <summary>
            /// Ensures the current entry is wrapped in alias and gets its reference.
            /// </summary>
            public PhpAlias CurrentValueAliased => PhpValue.EnsureAlias(ref Bucket.Value);

            /// <summary>
            /// Move to the next item.
            /// </summary>
            public bool MoveNext() => MoveNext(_array, ref _i);

            /// <summary>
            /// Tries to move to a previous item.
            /// </summary>
            public bool MovePrevious() => MovePrevious(_array, ref _i);

            /// <summary>
            /// Moves to the last item.
            /// </summary>
            public bool MoveLast()
            {
                _i = _array._dataUsed;
                return MovePrevious();
            }

            /// <summary>
            /// Resets the enumeration.
            /// </summary>
            public void Reset()
            {
                _i = _invalidIndex;
            }

            #region Helpers

            internal static bool MoveNext(OrderedDictionary array, ref int i)
            {
                Debug.Assert(i >= -1);

                do
                {
                    if (++i >= array._dataUsed)
                    {
                        return false;
                    }
                } while (array._data[i].IsDeleted);

                return true;
            }

            internal static bool MovePrevious(OrderedDictionary array, ref int i)
            {
                do
                {
                    if (--i < 0) { i = _invalidIndex; return false; }
                } while (array._data[i].IsDeleted);

                return true;
            }

            internal static bool MoveLast(OrderedDictionary array, out int i)
            {
                i = array._dataUsed;
                return MovePrevious(array, ref i);
            }

            internal static bool EnsureValid(OrderedDictionary array, ref int i)
            {
                if (i >= 0)
                {
                    // skips deleted entries if any
                    while (i < array._dataUsed)
                    {
                        if (array._data[i].IsDeleted)
                        {
                            i++;
                        }
                        else
                        {
                            return true;
                        }
                    }
                }

                return false;
            }

            internal ref Bucket Bucket => ref _array._data[_i];

            #endregion

            /// <summary>
            /// Gets value indicating the value is not initialized.
            /// </summary>
            public readonly bool IsDefault => ReferenceEquals(_array, null);

            /// <summary>
            /// Gets value indicating the internal pointer is in bounds.
            /// </summary>
            public readonly bool IsValid => !IsDefault && _i >= 0 && _i < _array._dataUsed;

            /// <summary>
            /// Gets value indicating the enumerator reached the end of array.
            /// </summary>
            public readonly bool AtEnd => _i >= _array._dataUsed;

            /// <summary>
            /// Deletes current entry. Does not move the internal enumerator.
            /// </summary>
            /// <remarks>Call <see cref="MoveNext()"/> or <see cref="MovePrevious()"/> manually.</remarks>
            public void DeleteCurrent()
            {
                if (IsValid)
                {
                    _array.Remove(CurrentKey);
                }
            }
        }

        /// <summary>
        /// Gets enumerator object as a value type.
        /// Used implicitly by C#'s `foreach` construct.
        /// </summary>
        public FastEnumerator GetEnumerator() => new FastEnumerator(this);

        #endregion
    }

    /// <summary>
    /// Extension methods for <see cref="OrderedDictionary"/>.
    /// </summary>
    public static class OrderedDictionaryExtensions
    {
        /// <summary>
        /// Copies values to a new array.
        /// </summary>
        public static TValue[] GetValues(this OrderedDictionary/*<TValue>*/ table)
        {
            if (table.Count != 0)
            {
                var array = new TValue[table.Count];
                table.CopyTo(array.AsSpan());
                return array;
            }
            else
            {
                return Array.Empty<PhpValue>();
            }
        }
    }
}
