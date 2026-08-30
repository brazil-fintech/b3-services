using System.IO;
using System.Text;
using Brazil.FinancialMarket.B3.Files.Domain;
using Brazil.FinancialMarket.B3.Files.Parsing;

namespace Brazil.FinancialMarket.B3.Files.Tests.Fakes;

internal static class StreamHelpers
{
    public static Stream ToStream(string content, Encoding? encoding = null) =>
        new MemoryStream((encoding ?? B3Encodings.Latin1).GetBytes(content));

    public static B3ParseContext Context(string remotePath = "Public/sample.txt", Encoding? encoding = null) =>
        new B3ParseContext(
            new B3Dataset<object>("test.sample"),
            new TradeDate(2026, 8, 28),
            remotePath,
            encoding);
}
