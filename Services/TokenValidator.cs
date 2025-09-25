using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace Redirector.Services;

public sealed class TokenValidator
{
    private readonly JwksStore _jwks;

    public TokenValidator(JwksStore jwks) => _jwks = jwks;

    // Note: we’re validating basic things here. Add nonce binding if you also place the nonce
    // in a cookie or session with the browser. Here, we bind nonce via StateStore and check it below.
    public async Task<bool> ValidateIdTokenAsync(string idToken, string jwksUri, string expectedIssuer, string expectedAudience, string? expectedNonce)
    {
        var jwks = await _jwks.GetAsync(jwksUri);
        if (jwks is null) return false;

        var tokenHandler = new JwtSecurityTokenHandler();
        var parameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = expectedIssuer,

            ValidateAudience = true,
            ValidAudience = expectedAudience,

            ValidateIssuerSigningKey = true,
            IssuerSigningKeys = jwks.Keys,

            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(2)
        };

        try
        {
            tokenHandler.ValidateToken(idToken, parameters, out var validated);
            var jwt = (JwtSecurityToken)validated;

            if (!string.IsNullOrEmpty(expectedNonce))
            {
                var nonce = jwt.Claims.FirstOrDefault(c => c.Type == "nonce")?.Value;
                if (!string.Equals(nonce, expectedNonce, StringComparison.Ordinal))
                    return false;
            }

            return true;
        }
        catch
        {
            return false;
        }
    }
}
