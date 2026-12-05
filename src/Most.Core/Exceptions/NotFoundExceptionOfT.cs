using Most.Core.Errors;

namespace Most.Core.Exceptions;

public sealed class NotFoundException<T>(object key) : NotFoundException(ResourceNames.For(typeof(T)), key);
