using System.Collections.Concurrent;
using Microsoft.Extensions.Options;

namespace Redirector.Services;

// One-time tickets so we don't shove tokens into query strings.
public sealed class TicketStore
{
    private readonly TimeSpan _ttl;
    private readonly ConcurrentDictionary<string, (DateTimeOffset Exp, string IdToken, string? Access, string? Refresh)> _tickets = new();

    public TicketStore(IOptions<RedirectorOptions> opts)
    {
        _ttl = TimeSpan.FromSeconds(opts.Value.TicketTtlSeconds);
    }

    public string Issue(string idToken, string? accessToken, string? refreshToken)
    {
        var ticket = Guid.NewGuid().ToString("N");
        _tickets[ticket] = (DateTimeOffset.UtcNow.Add(_ttl), idToken, accessToken, refreshToken);
        return ticket;
    }

    public bool TryConsume(string ticket, out (string IdToken, string? Access, string? Refresh) bundle)
    {
        bundle = default!;
        if (!_tickets.Remove(ticket, out var e)) return false;
        if (e.Exp < DateTimeOffset.UtcNow) return false;
        bundle = (e.IdToken, e.Access, e.Refresh);
        return true;
    }
}
