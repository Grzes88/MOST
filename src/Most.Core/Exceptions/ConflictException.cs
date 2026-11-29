namespace Most.Core.Exceptions;

public sealed class ConflictException : CustomException
{
    public ConflictException(string message)
        : base("conflict", message)
    {
    }

    public ConflictException(string code, string message)
        : base(code, message)
    {
    }
}
