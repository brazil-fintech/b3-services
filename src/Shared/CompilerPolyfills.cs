#if NETSTANDARD2_0

// The C# compiler needs these types to emit `init` accessors, records and nullable analysis
// attributes. They ship in the BCL from .NET 5 / netstandard2.1 onward; on netstandard2.0 the
// language feature still works as long as the type is visible, so we declare it internally.
// Declaring them `internal` keeps them out of the public API surface of the package.

namespace System.Runtime.CompilerServices
{
    using System.ComponentModel;

    [EditorBrowsable(EditorBrowsableState.Never)]
    internal static class IsExternalInit
    {
    }
}

namespace System.Diagnostics.CodeAnalysis
{
    [AttributeUsage(AttributeTargets.Parameter, Inherited = false)]
    internal sealed class NotNullWhenAttribute : Attribute
    {
        public NotNullWhenAttribute(bool returnValue) => ReturnValue = returnValue;

        public bool ReturnValue { get; }
    }

    [AttributeUsage(AttributeTargets.Parameter | AttributeTargets.Property | AttributeTargets.ReturnValue, Inherited = false)]
    internal sealed class MaybeNullAttribute : Attribute
    {
    }
}

#endif
