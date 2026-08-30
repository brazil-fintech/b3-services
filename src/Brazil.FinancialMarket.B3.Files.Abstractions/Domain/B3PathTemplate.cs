using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Brazil.FinancialMarket.B3.Files.Domain;

/// <summary>
/// A remote path with date placeholders, for example <c>MediaCDI/{yyyyMMdd}.txt</c>.
/// </summary>
/// <remarks>
/// <para>
/// B3/CETIP name most published files after the reference date, so a dataset's remote location is a
/// function of a <see cref="TradeDate"/>. Everything between a single pair of braces is a
/// <see href="https://learn.microsoft.com/dotnet/standard/base-types/custom-date-and-time-format-strings">custom
/// date and time format string</see> that is formatted with the invariant culture, which keeps the
/// catalog declarative: a new dataset is a new template, not new code.
/// </para>
/// <para>
/// Use <c>{{</c> and <c>}}</c> for literal braces. Backslashes are normalised to <c>/</c> so the same
/// template reads correctly whether it was copied from a Windows path or a remote listing.
/// </para>
/// </remarks>
public sealed class B3PathTemplate : IEquatable<B3PathTemplate>
{
    private readonly IReadOnlyList<Segment> _segments;
    private readonly string _normalised;

    /// <summary>Initialises a new template.</summary>
    /// <param name="template">The template text.</param>
    /// <exception cref="ArgumentException"><paramref name="template"/> is null or blank.</exception>
    /// <exception cref="FormatException"><paramref name="template"/> has unbalanced or empty braces.</exception>
    public B3PathTemplate(string template)
    {
        if (string.IsNullOrWhiteSpace(template))
        {
            throw new ArgumentException("A path template must not be blank.", nameof(template));
        }

        Template = template;
        _normalised = template.Replace('\\', '/');
        _segments = Compile(_normalised);

        foreach (var segment in _segments)
        {
            if (segment.IsToken)
            {
                HasDateTokens = true;
                break;
            }
        }
    }

    /// <summary>The template exactly as supplied.</summary>
    public string Template { get; }

    /// <summary>Whether the template contains at least one date placeholder.</summary>
    /// <remarks>
    /// A template without placeholders resolves to the same path for every date, which lets callers skip
    /// per-date lookups for static files such as layout descriptions.
    /// </remarks>
    public bool HasDateTokens { get; }

    /// <summary>Resolves the template for a given reference date.</summary>
    public string Resolve(TradeDate date)
    {
        if (!HasDateTokens)
        {
            return _segments.Count == 1 ? _segments[0].Text : Concat(_segments, date);
        }

        return Concat(_segments, date);
    }

    private static string Concat(IReadOnlyList<Segment> segments, TradeDate date)
    {
        var builder = new StringBuilder();
        var value = date.ToDateTime();

        for (var i = 0; i < segments.Count; i++)
        {
            var segment = segments[i];
            builder.Append(segment.IsToken
                ? value.ToString(segment.Text, CultureInfo.InvariantCulture)
                : segment.Text);
        }

        return builder.ToString();
    }

    private static List<Segment> Compile(string template)
    {
        var segments = new List<Segment>();
        var literal = new StringBuilder();

        for (var i = 0; i < template.Length; i++)
        {
            var current = template[i];

            if (current == '{')
            {
                if (i + 1 < template.Length && template[i + 1] == '{')
                {
                    literal.Append('{');
                    i++;
                    continue;
                }

                var close = template.IndexOf('}', i + 1);
                if (close < 0)
                {
                    throw new FormatException($"Unbalanced '{{' in path template '{template}'.");
                }

                var token = template.Substring(i + 1, close - i - 1);
                if (token.Length == 0)
                {
                    throw new FormatException($"Empty date token in path template '{template}'.");
                }

                if (literal.Length > 0)
                {
                    segments.Add(Segment.Literal(literal.ToString()));
                    literal.Clear();
                }

                // A one-character custom format string must be prefixed with '%', otherwise the BCL
                // reads it as a standard specifier ('d' would become the short-date pattern).
                segments.Add(Segment.Token(token.Length == 1 ? "%" + token : token));
                i = close;
                continue;
            }

            if (current == '}')
            {
                if (i + 1 < template.Length && template[i + 1] == '}')
                {
                    literal.Append('}');
                    i++;
                    continue;
                }

                throw new FormatException($"Unbalanced '}}' in path template '{template}'.");
            }

            literal.Append(current);
        }

        if (literal.Length > 0)
        {
            segments.Add(Segment.Literal(literal.ToString()));
        }

        return segments;
    }

    /// <summary>Creates a template from its text.</summary>
    public static implicit operator B3PathTemplate(string template) => new B3PathTemplate(template);

    /// <summary>Creates a template from its text.</summary>
    /// <remarks>The named alternative to the implicit conversion operator, for languages without one.</remarks>
    public static B3PathTemplate FromString(string template) => new B3PathTemplate(template);

    /// <inheritdoc />
    public bool Equals(B3PathTemplate? other) =>
        other is not null && StringComparer.Ordinal.Equals(_normalised, other._normalised);

    /// <inheritdoc />
    public override bool Equals(object? obj) => Equals(obj as B3PathTemplate);

    /// <inheritdoc />
    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(_normalised);

    /// <inheritdoc />
    public override string ToString() => Template;

    private readonly struct Segment
    {
        private Segment(string text, bool isToken)
        {
            Text = text;
            IsToken = isToken;
        }

        public string Text { get; }

        public bool IsToken { get; }

        public static Segment Literal(string text) => new Segment(text, isToken: false);

        public static Segment Token(string format) => new Segment(format, isToken: true);
    }
}
