using Most.Core.Errors;

namespace Most.Core.Exceptions;

public sealed class UnauthorizedException(string code = CommonErrors.Unauthorized, object? arguments = null)
    : CustomException(code, arguments);
