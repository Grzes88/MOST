namespace Most.Core.Exceptions;

public sealed class DomainException(string code, object? arguments = null)
    : CustomException(code, arguments);
