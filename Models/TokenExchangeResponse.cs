namespace Redirector.Models;

public sealed class TokenExchangeResponse
{
    public required string id_token { get; set; }
    public string? access_token { get; set; }
    public string? refresh_token { get; set; }
    public int expires_in { get; set; } = 3600;
}
