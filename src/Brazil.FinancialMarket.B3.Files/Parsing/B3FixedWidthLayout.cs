using System;
using System.Collections.Generic;
using System.Linq;

namespace Brazil.FinancialMarket.B3.Files.Parsing;

/// <summary>One named column of a fixed-width record.</summary>
public sealed class B3FixedWidthField
{
    /// <summary>Initialises a new field.</summary>
    /// <param name="name">The field name.</param>
    /// <param name="offset">The 0-based character offset within the record.</param>
    /// <param name="length">The field width in characters.</param>
    public B3FixedWidthField(string name, int offset, int length)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("A field name must not be blank.", nameof(name));
        }

        if (offset < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(offset), offset, "Must not be negative.");
        }

        if (length <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(length), length, "Must be positive.");
        }

        Name = name.Trim();
        Offset = offset;
        Length = length;
    }

    /// <summary>The field name.</summary>
    public string Name { get; }

    /// <summary>The 0-based character offset within the record.</summary>
    public int Offset { get; }

    /// <summary>The field width in characters.</summary>
    public int Length { get; }

    /// <summary>The exclusive end offset of the field.</summary>
    public int End => Offset + Length;

    /// <inheritdoc />
    public override string ToString() => $"{Name} [{Offset}..{End})";
}

/// <summary>
/// The positional layout of a fixed-width file, declared once and reused for every line.
/// </summary>
/// <remarks>
/// Most B3/CETIP position and instrument files are fixed-width with a published layout document.
/// Expressing that document as a <see cref="B3FixedWidthLayout"/> turns "column 29, length 8" from a magic
/// number scattered through parsing code into a single declarative table that is easy to review against
/// the spec.
/// </remarks>
public sealed class B3FixedWidthLayout
{
    private readonly Dictionary<string, B3FixedWidthField> _byName;

    private B3FixedWidthLayout(IReadOnlyList<B3FixedWidthField> fields, int recordLength)
    {
        Fields = fields;
        RecordLength = recordLength;
        _byName = fields.ToDictionary(field => field.Name, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>The fields, in declaration order.</summary>
    public IReadOnlyList<B3FixedWidthField> Fields { get; }

    /// <summary>The minimum line length a record must have to satisfy the layout.</summary>
    public int RecordLength { get; }

    /// <summary>The names of every field, in declaration order.</summary>
    public IReadOnlyList<string> FieldNames => Fields.Select(item => item.Name).ToArray();

    /// <summary>Looks up a field by name, case-insensitively.</summary>
    /// <exception cref="KeyNotFoundException">No field has that name.</exception>
    public B3FixedWidthField this[string name] =>
        _byName.TryGetValue(name ?? throw new ArgumentNullException(nameof(name)), out var found)
            ? found
            : throw new KeyNotFoundException(
                $"Unknown field '{name}'. Available fields: {string.Join(", ", FieldNames)}");

    /// <summary>Whether a field with that name exists.</summary>
    public bool Contains(string name) => name is not null && _byName.ContainsKey(name);

    /// <summary>Attempts to look up a field by name.</summary>
    public bool TryGet(string name, out B3FixedWidthField? field)
    {
        if (name is null)
        {
            field = null;
            return false;
        }

        return _byName.TryGetValue(name, out field);
    }

    /// <summary>Starts building a layout.</summary>
    public static Builder Create() => new Builder();

    /// <summary>A fluent builder for <see cref="B3FixedWidthLayout"/>.</summary>
    public sealed class Builder
    {
        private readonly List<B3FixedWidthField> _fields = new List<B3FixedWidthField>();
        private int _cursor;

        /// <summary>Appends a field immediately after the previous one.</summary>
        public Builder Field(string name, int length)
        {
            var field = new B3FixedWidthField(name, _cursor, length);
            _fields.Add(field);
            _cursor = field.End;
            return this;
        }

        /// <summary>Declares a field at an explicit offset, for layouts documented as absolute positions.</summary>
        public Builder FieldAt(string name, int offset, int length)
        {
            var field = new B3FixedWidthField(name, offset, length);
            _fields.Add(field);
            _cursor = Math.Max(_cursor, field.End);
            return this;
        }

        /// <summary>Advances past <paramref name="length"/> filler characters without naming them.</summary>
        public Builder Skip(int length)
        {
            if (length <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(length), length, "Must be positive.");
            }

            _cursor += length;
            return this;
        }

        /// <summary>Builds the layout.</summary>
        /// <exception cref="InvalidOperationException">No field was declared.</exception>
        /// <exception cref="ArgumentException">Two fields share a name.</exception>
        public B3FixedWidthLayout Build()
        {
            if (_fields.Count == 0)
            {
                throw new InvalidOperationException("A fixed-width layout must declare at least one field.");
            }

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var field in _fields)
            {
                if (!seen.Add(field.Name))
                {
                    throw new ArgumentException($"Field '{field.Name}' is declared more than once.", nameof(field));
                }
            }

            return new B3FixedWidthLayout(_fields.ToArray(), _cursor);
        }
    }
}
