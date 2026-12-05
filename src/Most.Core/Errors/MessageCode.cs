namespace Most.Core.Errors;

/// <summary>
/// A message argument that is itself a message code and is translated before it is inserted,
/// e.g. the resource name in <c>common.not_found</c>.
/// </summary>
public sealed record MessageCode(string Code)
{
    public override string ToString() => Code;
}
