namespace Most.Core.Exceptions;

public sealed class DomainException : CustomException
{
    public DomainException(string message)
        : base("domain_error", message)
    {
    }

    public DomainException(string code, string message)
        : base(code, message)
    {
    }
}
