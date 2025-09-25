using Microsoft.AspNetCore.Mvc;
using Redirector.Models;
using Redirector.Services;

namespace Redirector.Controllers;

// Bare-bones admin API for the UI. Add auth in front of this in prod.
[ApiController]
[Route("api/admin/apps")]
public sealed class AdminController : ControllerBase
{
    private readonly AppRegistry _apps;

    public AdminController(AppRegistry apps) => _apps = apps;

    [HttpGet]
    public IActionResult List() => Ok(_apps.All());

    [HttpPut("{appKey}")]
    public IActionResult Upsert([FromRoute] string appKey, [FromBody] OidcClientConfig cfg)
    {
        _apps.Upsert(appKey, cfg);
        return NoContent();
    }

    [HttpDelete("{appKey}")]
    public IActionResult Delete([FromRoute] string appKey)
    {
        var ok = _apps.Remove(appKey);
        return ok ? NoContent() : NotFound();
    }
}
