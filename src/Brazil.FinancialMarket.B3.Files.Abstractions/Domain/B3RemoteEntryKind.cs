namespace Brazil.FinancialMarket.B3.Files.Domain;

/// <summary>The kind of node a directory listing entry refers to.</summary>
public enum B3RemoteEntryKind
{
    /// <summary>The transfer client could not classify the entry.</summary>
    Unknown = 0,

    /// <summary>A regular file.</summary>
    File = 1,

    /// <summary>A directory.</summary>
    Directory = 2,

    /// <summary>A symbolic link.</summary>
    SymbolicLink = 3,
}
