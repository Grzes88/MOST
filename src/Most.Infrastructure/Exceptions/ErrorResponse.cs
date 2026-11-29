namespace Most.Infrastructure.Exceptions;

public sealed record ErrorResponse(
    string Code,
    string Reason,
    IReadOnlyDictionary<string, string[]>? Errors,
    string TraceId,
    int StatusCode);
