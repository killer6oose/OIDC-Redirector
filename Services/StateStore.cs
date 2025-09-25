using System.Collections.Concurrent;
using Microsoft.Extensions.Options;

namespace Redirector.Services;

// Tracks state -> (appKey, codeVerifier, nonce, forwardUrl) while the user is at the IdP.
public sealed class StateStore
{
    private readonly TimeSpan _ttl;
    private readonly ConcurrentDictionary<string, (DateTimeOffset Exp, string AppKey, string CodeVerifier, string Nonce, string ForwardUrl)> _states = new();

    public StateStore(IOptions<RedirectorOptions> opts)
    {
        _ttl = TimeSpan.FromSeconds(opts.Value.StateTtlSeconds);
    }

    public void Put(string state, string appKey, string codeVerifier, string nonce, string forwardUrl)
    {
        _states[state] = (DateTimeOffset.UtcNow.Add(_ttl), appKey, codeVerifier, nonce, forwardUrl);
    }

    public bool TryTake(string state, out (string AppKey, string CodeVerifier, string Nonce, string ForwardUrl) data)
    {
        data = default!;
        if (!_states.Remove(state, out var entry)) return false;
        if (entry.Exp < DateTimeOffset.UtcNow) return false;
        data = (entry.AppKey, entry.CodeVerifier, entry.Nonce, entry.ForwardUrl);
        return true;
    }
}
