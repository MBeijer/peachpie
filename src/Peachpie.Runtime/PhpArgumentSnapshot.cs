using System;
using System.Runtime.CompilerServices;

namespace Pchp.Core
{
    /// <summary>
    /// Captures the original arguments of a compiled routine that may inspect them later.
    /// Short calls keep the values in a local until an array is requested.
    /// </summary>
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public struct PhpArgumentSnapshot
    {
        [InlineArray(4)]
        private struct InlineValues
        {
            private PhpValue _first;
        }

        private InlineValues _values;
        private readonly int _length;
        private PhpValue[] _array;

        /// <summary>Copy the variadic arguments now, before the routine can change them.</summary>
        public PhpArgumentSnapshot(int fixedCount, PhpValue[] variadic)
        {
            _length = checked(fixedCount + variadic.Length);
            Span<PhpValue> values = _values;
            if (_length > values.Length)
            {
                values = _array = new PhpValue[_length];
            }

            variadic.AsSpan().CopyTo(values[fixedCount..]);
        }

        /// <summary>Capture one fixed argument at routine entry, preserving PHP references.</summary>
        public void Set(int index, PhpValue value)
        {
            if (_array != null)
                _array[index] = value;
            else
                _values[index] = value;
        }

        /// <summary>Return the same array for every argument import in this invocation.</summary>
        public PhpValue[] GetArray() => _array ??= _values[.._length].ToArray();
    }
}
