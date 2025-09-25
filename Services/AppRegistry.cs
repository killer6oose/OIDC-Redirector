using System.Collections.Concurrent;
using Microsoft.Extensions.Options;
using Redirector.Models;

namespace Redirector.Services;

// Keeps a dictionary of appKey -> OIDC config.
// Starts with appsettings.json, then allows edits via AdminController.
public sealed class AppRegistry
{
    private readonly ConcurrentDictionary<string, OidcClientConfig> _apps =
        new(StringComparer.OrdinalIgnoreCase);

    public AppRegistry(IConfiguration cfg)
    {
        var seed = cfg.GetSection("Apps").GetChildren();
        foreach (var s in seed)
        {
            var conf = s.Get<OidcClientConfig>();
            if (conf == null) continue;
            _apps[s.Key] = conf;
        }
    }

    public bool TryGet(string appKey, out OidcClientConfig cfg) => _apps.TryGetValue(appKey, out cfg!);

    public IReadOnlyDictionary<string, OidcClientConfig> All() => _apps;

    public void Upsert(string appKey, OidcClientConfig cfg) => _apps[appKey] = cfg;

    public bool Remove(string appKey) => _apps.TryRemove(appKey, out _);
}
