using Most.Core.Errors;

namespace Most.Core.Exceptions;

/// <summary>404. Message <c>common.not_found</c> with the resource name, or a specific code when that helps the user more.</summary>
public class NotFoundException : CustomException
{
    public NotFoundException(string resourceCode, object key)
        : this(CommonErrors.NotFound, resourceCode, key)
    {
    }

    /// <param name="code">A more specific message than <c>common.not_found</c> (arguments: <c>Resource</c>, <c>Key</c>).</param>
    public NotFoundException(string code, string resourceCode, object key)
        : base(code, new { Resource = new MessageCode(resourceCode), Key = key })
    {
        ResourceCode = resourceCode;
        Key = key;
    }

    /// <summary>Resource name code, e.g. <c>resource.recipe</c>.</summary>
    public string ResourceCode { get; }

    public object Key { get; }
}
