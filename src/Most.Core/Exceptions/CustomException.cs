namespace Most.Core.Exceptions;

/// <summary>
/// Base class for all exceptions that are translated into a client-facing error response.
/// </summary>
public abstract class CustomException : Exception
{
    protected CustomException(string code, string message)
        : base(message)
    {
        Code = code;
    }

    protected CustomException(string code, string message, Exception innerException)
        : base(message, innerException)
    {
        Code = code;
    }

    /// <summary>Machine-readable error code, e.g. <c>not_found</c>.</summary>
    public string Code { get; }
}
