using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using Most.Core.Common;

namespace Most.Infrastructure.Auth;

/// <summary>
/// The build key of the static blogs (spec 006b): a request that carries it gets its own, higher Delivery rate limit.
/// It grants nothing else (no drafts). Hashes are compared in constant time, so timing does not reveal the key; a
/// wrong key is treated exactly like no key. The key is never logged.
/// </summary>
internal sealed class DeliveryBuildKey(IOptions<DeliveryOptions> options)
{
    public const string HeaderName = "X-Most-Build-Key";

    private readonly byte[]? _expectedHash = options.Value.BuildKey.IsSet() ? Hash(options.Value.BuildKey) : null;

    public bool IsValid(HttpRequest request)
    {
        if (_expectedHash is null
            || !request.Headers.TryGetValue(HeaderName, out var values)
            || values.Count != 1
            || values[0] is not { Length: > 0 } key)
        {
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(Hash(key), _expectedHash);
    }

    private static byte[] Hash(string value) => SHA256.HashData(Encoding.UTF8.GetBytes(value));
}
