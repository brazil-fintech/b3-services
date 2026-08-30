using System.Runtime.CompilerServices;

// The FTP status-code mapping is an implementation detail with no place in the public API, but it decides
// whether a failure is retried, so it is exercised directly by the transport's unit tests.
[assembly: InternalsVisibleTo("Brazil.FinancialMarket.B3.Files.Transfer.Ftp.Tests")]
