using Most.Core.Errors;

namespace Most.Core.Exceptions;

public sealed class ConflictException(string code = CommonErrors.Conflict, object? arguments = null)
    : CustomException(code, arguments);
