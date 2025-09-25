# OIDC Redirector (Centralized Callback Relay)

A tiny .NET 8 service + web UI that centralizes OIDC callbacks for multiple applications.  
It receives the OIDC authorization response, validates it (state/nonce, signature, aud/iss), **does not leak tokens in the front channel**, and forwards the browser to your app with a short-lived **one-time ticket** your app exchanges server-to-server for tokens.

Works great with **Keycloak**, and remains provider-agnostic if you supply the Authority, Token Endpoint, and JWKS URI.

---

## TL;DR

- One shared callback: `https://redirector.example.com/callback/{appKey}`  
- Validates `state`/`nonce`, redeems the code with PKCE, verifies the ID token  
- Redirects to your app’s **allowlisted** post-login URL with a short-lived `ticket`  
- Your app calls `/auth/exchange` with that `ticket` to get tokens (server-to-server)

```mermaid
sequenceDiagram
  autonumber
  participant U as User
  participant A as Your App
  participant R as Redirector
  participant I as IdP (Keycloak)

  U->>A: Visit protected page
  A->>R: 302 to /auth/{appKey}/start
  R->>I: 302 to /protocol/openid-connect/auth (state, nonce, pkce)
  I-->>U: Login UI
  I->>R: 302 to /callback/{appKey}?code&state
  R->>I: POST /token (redeem code + pkce)
  I-->>R: id_token (+ access/refresh)
  R->>A: 302 to PostLoginUrl?ticket=...
  A->>R: POST /auth/exchange (ticket)
  R-->>A: { id_token, access_token, ... }
  A-->>U: Authenticated app
```

---

## Features

- 🧭 **Centralized callback** per app via `{appKey}`
- 🔒 **Security by default**: exact-domain allowlist for forward URLs, `state`+`nonce`, PKCE, JWKS signature verification
- 🎟️ **One-time ticket handoff**: no raw tokens in query strings
- 🖥️ **Minimal Admin UI** (Razor Pages) to add/edit apps
- 🧰 Provider-agnostic: you bring `Authority`, `TokenEndpoint`, `JwksUri`
- 🚀 .NET 8, Kestrel, ready for containerization

---

## Requirements

- .NET 8 SDK
- Keycloak (or any OIDC-compliant IdP)
- Visual Studio 2022 (optional) or your editor of choice

---

## Quickstart

1) **Clone and restore**
```bash
git clone https://github.com/your-org/oidc-redirector.git
cd oidc-redirector
dotnet restore
```

2) **Configure `appsettings.json`** (see `Apps` and `Redirector` sections)
```json
{
  "Apps": {
    "cronotracker-web": {
      "Authority": "https://keycloak.example.com/realms/main",
      "ClientId": "cronotracker-web",
      "ClientSecret": "CHANGE_ME_IF_CONFIDENTIAL",
      "TokenEndpoint": "https://keycloak.example.com/realms/main/protocol/openid-connect/token",
      "JwksUri": "https://keycloak.example.com/realms/main/protocol/openid-connect/certs",
      "PostLoginUrl": "https://app.cronotracker.org/auth/finish",
      "AllowedPostLoginUrls": [ "https://app.cronotracker.org/auth/finish" ]
    }
  },
  "Redirector": {
    "PublicBaseUrl": "https://redirector.example.com",
    "StateTtlSeconds": 300,
    "TicketTtlSeconds": 120,
    "NonceRequired": true
  }
}
```

3) **Register redirect URIs in the IdP**  
For each client in Keycloak (or your IdP), add:
```
https://redirector.example.com/callback/{appKey}
```
(Yes, literally include the appKey path segment that matches your config.)

4) **Run**
```bash
dotnet run
# open http://localhost:5000/Admin
```

Use the Admin page to add/edit entries and click **Start Auth Flow** to test.

---

## Project Structure

```
Redirector/
├─ Controllers/
│  ├─ AuthController.cs        # /auth/start, /callback, /auth/exchange
│  └─ AdminController.cs       # Admin API for apps registry
├─ Models/                     # DTOs + OIDC config
├─ Pages/
│  ├─ Admin/Index.cshtml       # Admin UI
│  └─ Shared/_Layout.cshtml
├─ Services/
│  ├─ AppRegistry.cs           # In-memory app configs
│  ├─ StateStore.cs            # state/nonce/pkce (TTL)
│  ├─ TicketStore.cs           # one-time tickets (TTL)
│  ├─ JwksStore.cs             # JWKS cache
│  └─ TokenValidator.cs        # ID token validation
├─ wwwroot/css/admin.css
├─ appsettings.json
└─ Program.cs
```

---

## Endpoints

- `GET /auth/{appKey}/start?forwardUrl=<optional>&scope=<optional>`  
  Begins the login at the IdP. `forwardUrl` must be allowlisted for this `appKey`.

- `GET /callback/{appKey}`  
  The **single** redirect URI you register in your IdP for each app.

- `POST /auth/exchange`  
  Exchange a one-time `ticket` for tokens.  
  **Body (form):** `ticket=<ticketValue>`  
  **Response:**
  ```json
  {
    "id_token": "eyJhbGciOiJSUzI1NiIs...",
    "access_token": "eyJhbGciOiJSUzI1NiIs...",
    "refresh_token": "eyJhbGciOiJIUzI1NiIs...",
    "expires_in": 3600
  }
  ```

**Example exchange call:**
```bash
curl -X POST https://redirector.example.com/auth/exchange \
  -H "Content-Type: application/x-www-form-urlencoded" \
  -d "ticket=0123456789abcdef..."
```

---

## Configuring Keycloak (example)

For each **real app**:
1. In **Clients → {your client} → Settings**, add  
   `https://redirector.example.com/callback/{appKey}` to **Valid Redirect URIs**.  
2. Set **Client ID**, **Access Type** (public/confidential), and ensure **PKCE** is allowed (default is OK).  
3. Copy the following into `Apps.{appKey}` in `appsettings.json`:
   - `Authority` = realm issuer (e.g., `https://keycloak.example.com/realms/main`)
   - `TokenEndpoint` = `.../protocol/openid-connect/token`
   - `JwksUri` = `.../protocol/openid-connect/certs`
   - `ClientId`, `ClientSecret` (if confidential)
   - `PostLoginUrl` and `AllowedPostLoginUrls` for your app

> Non-Keycloak IdPs work too; just point to their **authorize**, **token**, and **JWKS** endpoints and keep the `Authority` as the expected issuer (`iss`).

---

## Security Model (important)

- **State + PKCE + Nonce**  
  - `state` binds the request to your session; prevents CSRF.  
  - **PKCE** prevents code interception; always on.  
  - `nonce` prevents token replay; validated against the ID token.  
- **Strict allowlist** for `PostLoginUrl` and `forwardUrl` → no open redirects.  
- **One-time ticket** (short TTL) keeps tokens off front-channel URLs.  
- **JWKS signature verification** + `iss`/`aud`/`exp` checks on the ID token.

**Production hardening**
- Put `StateStore` / `TicketStore` in **Redis** with TTLs.  
- Add **auth** in front of the Admin UI/API (e.g., reverse proxy auth or ASP.NET Core auth).  
- Serve only over **HTTPS**; set secure cookies/headers if you add sessions.  
- Consider an **allowlist** for `appKey` → `client_id` mappings only editable by admins.  
- Log minimally — **never** log raw tokens in production.

---

## Configuration via Environment Variables

ASP.NET Core supports env-based config. For example:

```bash
# Linux/macOS
export Redirector__PublicBaseUrl="https://redirector.example.com"
export Redirector__TicketTtlSeconds=120
# ...and so on
```

App entries can also be posted via the Admin API:
```bash
curl -X PUT https://redirector.example.com/api/admin/apps/cronotracker-web \
  -H "Content-Type: application/json" \
  -d '{
    "authority":"https://keycloak.example.com/realms/main",
    "clientId":"cronotracker-web",
    "clientSecret":"...if confidential...",
    "tokenEndpoint":"https://keycloak.example.com/realms/main/protocol/openid-connect/token",
    "jwksUri":"https://keycloak.example.com/realms/main/protocol/openid-connect/certs",
    "postLoginUrl":"https://app.cronotracker.org/auth/finish",
    "allowedPostLoginUrls":["https://app.cronotracker.org/auth/finish"]
  }'
```

---

## Docker (optional)

A simple Dockerfile you can adapt:
```dockerfile
# build
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY . .
RUN dotnet publish -c Release -o /out

# run
FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY --from=build /out .
# set ASPNETCORE_URLS if you want a non-default port
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "Redirector.dll"]
```

Run:
```bash
docker build -t oidc-redirector .
docker run -p 8080:8080 -e Redirector__PublicBaseUrl="https://redirector.example.com" oidc-redirector
```

---

## Troubleshooting

- **“Sections defined but not rendered: ‘Scripts’”**  
  Your layout must render optional sections. Ensure `_Layout.cshtml` includes:  
  `@RenderSection("Scripts", required: false)` before `</body>`.

- **502 from token endpoint**  
  Check `TokenEndpoint` is correct, client secret matches, `redirect_uri` exactly matches the one registered, and PKCE is enabled/expected.

- **“Invalid state”**  
  Likely a stale/expired state or mismatched `appKey`. Ensure the browser completes the round-trip within `StateTtlSeconds`.

- **“Blocked redirect”**  
  Your `forwardUrl` isn’t in `AllowedPostLoginUrls`. Add it in the Admin UI or config.

---

## Roadmap

- Redis implementations for `StateStore`/`TicketStore`  
- Admin authentication (OpenID login for the admin portal)  
- Background JWKS refresh with ETags  
- Optional “broker client + token exchange” pattern for non-OIDC-aware apps

---

## License

MIT — do what you want, no warranty. See `LICENSE`.

---

## Credits

Built with ❤️ and practical paranoia by developers who dislike open redirects and tokens in URLs. If you use Keycloak, you’re in good company — but this works with any OIDC-compliant provider.
