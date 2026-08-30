using System;

namespace Brazil.FinancialMarket.B3.Files.Exceptions;

/// <summary>A dataset was requested that the catalog does not know about.</summary>
public sealed class B3DatasetNotRegisteredException : B3FilesException
{
    /// <summary>Initialises a new instance.</summary>
    public B3DatasetNotRegisteredException()
    {
    }

    /// <summary>Initialises a new instance with a message.</summary>
    public B3DatasetNotRegisteredException(string message)
        : base(message)
    {
    }

    /// <summary>Initialises a new instance with a message and an underlying cause.</summary>
    public B3DatasetNotRegisteredException(string message, Exception? innerException)
        : base(message, innerException)
    {
    }

    /// <summary>Initialises a new instance naming the missing dataset.</summary>
    public B3DatasetNotRegisteredException(string message, string? datasetName)
        : base(message) => DatasetName = datasetName;

    /// <summary>The dataset that was not found, when known.</summary>
    public string? DatasetName { get; }

    /// <summary>Creates an exception for an unregistered dataset name.</summary>
    public static B3DatasetNotRegisteredException ForName(string datasetName) =>
        new B3DatasetNotRegisteredException(
            $"Dataset '{datasetName}' is not registered in the catalog. Register it with AddDataset(...) before requesting it.",
            datasetName);
}
