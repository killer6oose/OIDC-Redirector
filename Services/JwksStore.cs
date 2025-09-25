using System.Collections.Concurrent;
using System.Net.Http.Json;
using Microsoft.IdentityModel.Tokens;

namespace Redirector.Services;

// Very light JWKS cache. In prod, you'd add background refresh + ETag support.
public sealed class JwksStore
{
    private readonly ConcurrentDictionary<string, (DateTimeOffset Exp, JsonWebKeySet Set)> _cache = new();
    private static readonly HttpClient _http = new();

    public async Task<JsonWebKeySet?> GetAsync(string jwksUri)
    {
        if (_cache.TryGetValue(jwksUri, out var c) && c.Exp > DateTimeOffset.UtcNow)
            return c.Set;

        try
        {
            var set = await _http.GetFromJsonAsync<JsonWebKeySet>(jwksUri);
            if (set is null) return null;
            _cache[jwksUri] = (DateTimeOffset.UtcNow.AddMinutes(15), set);
            return set;
        }
        catch
        {
            return null;
        }
    }
}
