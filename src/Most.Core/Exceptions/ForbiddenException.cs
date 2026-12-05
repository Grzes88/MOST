using Most.Core.Errors;

namespace Most.Core.Exceptions;

public sealed class ForbiddenException(string code = CommonErrors.Forbidden, object? arguments = null)
    : CustomException(code, arguments);
