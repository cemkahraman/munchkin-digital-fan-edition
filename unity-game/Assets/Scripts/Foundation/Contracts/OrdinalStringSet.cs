using System;
using System.Collections;
using System.Collections.Generic;

namespace Munchkin.Foundation.Contracts
{
    /// <summary>A read-only snapshot of string values with ordinal, case-sensitive membership.</summary>
    public sealed class OrdinalStringSet : IReadOnlyCollection<string>
    {
        private readonly HashSet<string> _values;

        /// <summary>Copies the supplied strings, eliminating ordinal duplicates.</summary>
        public OrdinalStringSet(IEnumerable<string> values)
        {
            _values = new HashSet<string>(values, StringComparer.Ordinal);
        }

        /// <summary>The number of distinct strings.</summary>
        public int Count => _values.Count;

        /// <summary>Checks whether an ordinal match exists.</summary>
        public bool Contains(string value) => _values.Contains(value);

        /// <inheritdoc />
        public HashSet<string>.Enumerator GetEnumerator() => _values.GetEnumerator();

        IEnumerator<string> IEnumerable<string>.GetEnumerator() => GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
