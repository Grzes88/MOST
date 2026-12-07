using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace Most.Infrastructure.Hosting;

/// <summary>
/// HTTP caching of Delivery API answers: <c>Cache-Control: public, max-age=60</c> and a strong <c>ETag</c> from a
/// hash of the JSON body on 200 and 301; a 200 whose ETag the client already has (<c>If-None-Match</c>) becomes a
/// 304 with the same headers and no body. The body does not depend on any request header (language, token),
/// so there is no <c>Vary</c>. Errors are not cached (see <c>DeliveryContextMiddleware</c>).
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, Inherited = false)]
public sealed class DeliveryCacheAttribute : Attribute, IAsyncResultFilter
{
    public const string CacheControl = "public, max-age=60";

    private const string JsonContentType = "application/json; charset=utf-8";

    public async Task OnResultExecutionAsync(ResultExecutingContext context, ResultExecutionDelegate next)
    {
        if (context.Result is ObjectResult { Value: { } value } result
            && (result.StatusCode ?? StatusCodes.Status200OK) is var status
            && status is StatusCodes.Status200OK or StatusCodes.Status301MovedPermanently)
        {
            var json = context.HttpContext.RequestServices.GetRequiredService<IOptions<JsonOptions>>().Value.JsonSerializerOptions;
            var body = JsonSerializer.SerializeToUtf8Bytes(value, result.DeclaredType ?? value.GetType(), json);
            var etag = new EntityTagHeaderValue($"\"{Convert.ToHexStringLower(SHA256.HashData(body).AsSpan(0, 16))}\"");

            var response = context.HttpContext.Response;
            response.Headers.CacheControl = CacheControl;
            response.Headers.ETag = etag.ToString();

            context.Result = status == StatusCodes.Status200OK && ClientHas(context.HttpContext.Request, etag)
                ? new StatusCodeResult(StatusCodes.Status304NotModified)
                : new ContentResult { Content = Encoding.UTF8.GetString(body), ContentType = JsonContentType, StatusCode = status };
        }

        await next();
    }

    private static bool ClientHas(HttpRequest request, EntityTagHeaderValue etag)
        => EntityTagHeaderValue.TryParseList(request.Headers.IfNoneMatch, out var tags)
           && tags.Any(t => t.Equals(EntityTagHeaderValue.Any) || t.Compare(etag, useStrongComparison: false));
}
