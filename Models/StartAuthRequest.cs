namespace Redirector.Models;

// This is what a source app can POST to /auth/{appKey}/start if it wants the relay
// to kick off the flow (optional; GET works too).
public sealed class StartAuthRequest
{
    // optional: override scope per request (default "openid profile email")
    public string? Scope { get; set; }

    // optional: custom post-login URL (must still be allowlisted in app config)
    public string? ForwardUrl { get; set; }
}
