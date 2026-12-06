using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Most.Infrastructure.Hosting;

/// <summary>
/// For actions that read the multipart body themselves (<c>Request.ReadFormAsync</c>), e.g. media upload: model
/// binding does not read the form first, so a body over <c>[RequestSizeLimit]</c> fails while the action reads it and
/// becomes 413 <c>common.request_too_large</c> in <c>ExceptionMiddleware</c> instead of a model state error.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class DisableFormValueModelBindingAttribute : Attribute, IResourceFilter
{
    public void OnResourceExecuting(ResourceExecutingContext context)
    {
        var factories = context.ValueProviderFactories;
        factories.RemoveType<FormValueProviderFactory>();
        factories.RemoveType<FormFileValueProviderFactory>();
        factories.RemoveType<JQueryFormValueProviderFactory>();
    }

    public void OnResourceExecuted(ResourceExecutedContext context)
    {
    }
}
