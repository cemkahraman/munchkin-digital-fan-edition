using System;
using System.Collections.Generic;

namespace Munchkin.Foundation.Contracts
{
    /// <summary>The data carried by an effect value.</summary>
    public enum EffectValueKind
    {
        None,
        Int,
        Double,
        Bool,
        String,
        StringList,
        RawJson
    }

    /// <summary>An immutable effect payload. Read the value property corresponding to its kind.</summary>
    public readonly struct EffectValue
    {
        private EffectValue(
            EffectValueKind kind,
            long intValue = default,
            double doubleValue = default,
            bool boolValue = default,
            string stringValue = null,
            IReadOnlyList<string> stringListValue = null)
        {
            Kind = kind;
            IntValue = intValue;
            DoubleValue = doubleValue;
            BoolValue = boolValue;
            StringValue = stringValue;
            StringListValue = stringListValue;
        }

        /// <summary>The active payload kind. The default value has kind None.</summary>
        public EffectValueKind Kind { get; }

        /// <summary>The payload for Int.</summary>
        public long IntValue { get; }

        /// <summary>The payload for Double.</summary>
        public double DoubleValue { get; }

        /// <summary>The payload for Bool.</summary>
        public bool BoolValue { get; }

        /// <summary>The text payload for String or RawJson.</summary>
        public string StringValue { get; }

        /// <summary>The read-only list payload for StringList.</summary>
        public IReadOnlyList<string> StringListValue { get; }

        /// <summary>Creates an integer payload.</summary>
        public static EffectValue FromInt(long value) => new EffectValue(EffectValueKind.Int, intValue: value);

        /// <summary>Creates a floating-point payload.</summary>
        public static EffectValue FromDouble(double value) => new EffectValue(EffectValueKind.Double, doubleValue: value);

        /// <summary>Creates a boolean payload.</summary>
        public static EffectValue FromBool(bool value) => new EffectValue(EffectValueKind.Bool, boolValue: value);

        /// <summary>Creates a string payload.</summary>
        public static EffectValue FromString(string value) => new EffectValue(
            EffectValueKind.String, stringValue: value ?? throw new ArgumentNullException(nameof(value)));

        /// <summary>Copies the supplied list into a read-only payload.</summary>
        public static EffectValue FromStringList(IReadOnlyList<string> values)
        {
            if (values == null)
                throw new ArgumentNullException(nameof(values));

            var copy = new string[values.Count];
            for (int index = 0; index < copy.Length; index++)
                copy[index] = values[index];

            return new EffectValue(EffectValueKind.StringList, stringListValue: Array.AsReadOnly(copy));
        }

        /// <summary>Creates a payload from JSON text already validated by the data layer.</summary>
        public static EffectValue FromRawJson(string json) => new EffectValue(
            EffectValueKind.RawJson, stringValue: json ?? throw new ArgumentNullException(nameof(json)));
    }
}
