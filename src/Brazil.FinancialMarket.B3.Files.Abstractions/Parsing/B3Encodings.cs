using System.Text;

namespace Brazil.FinancialMarket.B3.Files.Parsing;

/// <summary>Text encodings used by the B3/CETIP published files.</summary>
public static class B3Encodings
{
    /// <summary>
    /// ISO-8859-1 (Latin-1), the encoding the B3/CETIP flat files are published in.
    /// </summary>
    /// <remarks>
    /// Getting this wrong is the most common cause of mangled issuer names, so it is the library default
    /// rather than UTF-8. Latin-1 is resolved through <see cref="Encoding.GetEncoding(int)"/> with code page
    /// 28591, which is built in on every supported target and needs no encoding provider registration.
    /// </remarks>
    public static Encoding Latin1 { get; } =
#if NET5_0_OR_GREATER
        Encoding.Latin1;
#else
        Encoding.GetEncoding(28591);
#endif

    /// <summary>UTF-8 without a byte-order mark, for the few feeds published that way.</summary>
    public static Encoding Utf8NoBom { get; } = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
}
