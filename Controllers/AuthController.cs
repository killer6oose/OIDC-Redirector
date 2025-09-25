using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Redirector.Models;
using Redirector.Services;
using System.Net.Http.Headers;
using System.Text;

namespace Redirector.Controllers;

[ApiController]
[Route("auth")]
public sealed class AuthController : ControllerBase
{
    private readonly AppRegistry _apps;
    private readonly StateStore _states;
    private readonly TicketStore _tickets;
    private readonly TokenValidator _validator;
    private readonly RedirectorOptions _opts;

    private static readonly HttpClient _http = new();

    public AuthController(AppRegistry apps, StateStore states, TicketStore tickets, TokenValidator validator, IOptions<RedirectorOptions> opts)
    {
        _apps = apps;
        _states = states;
        _tickets = tickets;
        _validator = validator;
        _opts = opts.Value;
    }

    // GET or POST /auth/{appKey}/start
    // Kicks off the OIDC flow. Your app can redirect users here.
    [HttpGet("{appKey}/start")]
    public IActionResult StartGet([FromRoute] string appKey, [FromQuery] string? forwardUrl = null, [FromQuery] string? scope = null)
        => StartInternal(appKey, forwardUrl, scope);

    [HttpPost("{appKey}/start")]
    public IActionResult StartPost([FromRoute] string appKey, [FromBody] StartAuthRequest body)
        => StartInternal(appKey, body.ForwardUrl, body.Scope);

    private IActionResult StartInternal(string appKey, string? forwardUrl, string? scope)
    {
        if (!_apps.TryGet(appKey, out var cfg))
            return NotFound("Unknown appKey.");

        var actualForward = !string.IsNullOrWhiteSpace(forwardUrl) ? forwardUrl! : cfg.PostLoginUrl;
        if (!cfg.AllowedPostLoginUrls.Contains(actualForward))
            return BadRequest("Forward URL not allowlisted.");

        var state = CryptoHelpers.NewState();
        var verifier = CryptoHelpers.NewCodeVerifier();
        var challenge = CryptoHelpers.CodeChallengeFromVerifier(verifier);
        var nonce = _opts.NonceRequired ? CryptoHelpers.NewNonce() : "";

        _states.Put(state, appKey, verifier, nonce, actualForward);

        // Build the authorize URL. Works for Keycloak & most OIDC providers.
        var redirectUri = $"{_opts.PublicBaseUrl}/callback/{Uri.EscapeDataString(appKey)}";
        var url = $"{cfg.Authority}/protocol/openid-connect/auth" +
                  $"?response_type=code" +
                  $"&client_id={Uri.EscapeDataString(cfg.ClientId)}" +
                  $"&redirect_uri={Uri.EscapeDataString(redirectUri)}" +
                  $"&scope={Uri.EscapeDataString(string.IsNullOrWhiteSpace(scope) ? "openid profile email" : scope!)}" +
                  $"&state={Uri.EscapeDataString(state)}" +
                  $"&code_challenge={challenge}&code_challenge_method=S256" +
                  $"{(_opts.NonceRequired ? $"&nonce={Uri.EscapeDataString(nonce)}" : "")}";

        return Redirect(url);
    }

    // GET /callback/{appKey}  <-- registered at the IdP for each client
    [HttpGet("/callback/{appKey}")]
    public async Task<IActionResult> Callback([FromRoute] string appKey, [FromQuery] string? code, [FromQuery] string? state)
    {
        if (string.IsNullOrEmpty(code) || string.IsNullOrEmpty(state))
            return BadRequest("Missing code/state.");

        if (!_states.TryTake(state, out var s) || !string.Equals(s.AppKey, appKey, StringComparison.OrdinalIgnoreCase))
            return BadRequest("Invalid state.");

        if (!_apps.TryGet(appKey, out var cfg))
            return NotFound("Unknown appKey.");

        var redirectUri = $"{_opts.PublicBaseUrl}/callback/{Uri.EscapeDataString(appKey)}";

        // Exchange the code for tokens
        var form = new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["code"] = code!,
            ["redirect_uri"] = redirectUri,
            ["client_id"] = cfg.ClientId,
            ["code_verifier"] = s.CodeVerifier
        };
        if (!string.IsNullOrEmpty(cfg.ClientSecret))
            form["client_secret"] = cfg.ClientSecret!;

        var resp = await _http.PostAsync(cfg.TokenEndpoint, new FormUrlEncodedContent(form));
        if (!resp.IsSuccessStatusCode)
            return StatusCode(502, "Token endpoint failed.");

        using var doc = System.Text.Json.JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
        var root = doc.RootElement;

        var idToken = root.GetProperty("id_token").GetString()!;
        var accessToken = root.TryGetProperty("access_token", out var at) ? at.GetString() : null;
        var refreshToken = root.TryGetProperty("refresh_token", out var rt) ? rt.GetString() : null;

        // Validate the ID token: iss/aud/exp/signature/(nonce)
        var ok = await _validator.ValidateIdTokenAsync(
            idToken,
            cfg.JwksUri,
            expectedIssuer: cfg.Authority,
            expectedAudience: cfg.ClientId,
            expectedNonce: s.Nonce
        );
        if (!ok) return StatusCode(502, "ID token validation failed.");

        // Mint a short-lived ticket to be exchanged server-to-server by the app
        var ticket = _tickets.Issue(idToken, accessToken, refreshToken);

        // Only forward to allowlisted URLs
        var forward = s.ForwardUrl;
        if (!cfg.AllowedPostLoginUrls.Contains(forward))
            return BadRequest("Blocked redirect.");

        // Ship the one-time ticket, nothing sensitive in the URL
        var url = $"{forward}{(forward.Contains('?', StringComparison.Ordinal) ? "&" : "?")}ticket={Uri.EscapeDataString(ticket)}";
        return Redirect(url);
    }

    // POST /auth/exchange
    // The source app calls this to get tokens (server-to-server), using the ticket.
    [HttpPost("exchange")]
    public ActionResult<TokenExchangeResponse> Exchange([FromForm] string ticket)
    {
        if (!_tickets.TryConsume(ticket, out var bundle))
            return BadRequest("Invalid or expired ticket.");

        return new TokenExchangeResponse
        {
            id_token = bundle.IdToken,
            access_token = bundle.Access,
            refresh_token = bundle.Refresh,
            expires_in = 3600
        };
    }
}
