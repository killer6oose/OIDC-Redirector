namespace Redirector.Models;

public sealed class OidcClientConfig
{
    public string Authority { get; set; } = default!;
    public string ClientId { get; set; } = default!;
    public string? ClientSecret { get; set; }
    public string TokenEndpoint { get; set; } = default!;
    public string JwksUri { get; set; } = default!;
    public string PostLoginUrl { get; set; } = default!;
    public HashSet<string> AllowedPostLoginUrls { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}
