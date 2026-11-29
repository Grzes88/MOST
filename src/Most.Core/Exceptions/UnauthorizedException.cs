namespace Most.Core.Exceptions;

public sealed class UnauthorizedException : CustomException
{
    public UnauthorizedException()
        : this("Wymagane jest zalogowanie.")
    {
    }

    public UnauthorizedException(string message)
        : base("unauthorized", message)
    {
    }
}
