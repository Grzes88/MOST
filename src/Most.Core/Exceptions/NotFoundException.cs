using Most.Core.Errors;

namespace Most.Core.Exceptions;

public class NotFoundException(string resourceCode, object key)
    : CustomException(CommonErrors.NotFound, new { Resource = new MessageCode(resourceCode), Key = key })
{
    /// <summary>Resource name code, e.g. <c>resource.recipe</c>.</summary>
    public string ResourceCode { get; } = resourceCode;

    public object Key { get; } = key;
}
