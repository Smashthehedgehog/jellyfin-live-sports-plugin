using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace SportsCenter.Core;

/// <summary>The REST API. Jellyfin hosts it through the plugin; SportsCenter.Api hosts the same class standalone.</summary>
[ApiController]
[Authorize]
[Route("api/sports")]
public sealed class SportsController(SportsService service) : ControllerBase
{
    // Jellyfin's own default is PascalCase, so the format is set here to be the same in both hosts.
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    [HttpGet("events")]
    public IActionResult Events() => Listing(service.GetEvents());

    [HttpGet("events/live")]
    public IActionResult Live() => Listing(service.GetEvents().Where(e => EventStatus.IsInPlay(e.Status)));

    [HttpGet("events/upcoming")]
    public IActionResult Upcoming() => Listing(service.GetEvents().Where(e => e.Status == EventStatus.Upcoming));

    [HttpGet("events/{id}")]
    public IActionResult Event(string id) => service.GetEvent(id) is { } e ? Send(Public(e)) : NotFound();

    [HttpGet("events/{id}/playback")]
    public async Task<IActionResult> Playback(string id, CancellationToken ct) =>
        await service.GetPlaybackAsync(id, ct).ConfigureAwait(false) is { } p ? Send(p) : NotFound();

    [HttpGet("search")]
    public IActionResult Search([FromQuery] string q = "") => Listing(service.Search(q.Length > 100 ? q[..100] : q));

    [HttpGet("categories")]
    public IActionResult Categories() => Send(service.GetEvents().GroupBy(e => e.Category)
        .Select(g => new { name = g.Key, count = g.Count() }).OrderBy(c => c.name));

    [HttpGet("sources")]
    public IActionResult Sources() => Send(service.GetSourceStates());

    [HttpPost("refresh")]
    public async Task<IActionResult> Refresh(CancellationToken ct) =>
        await service.TryManualRefreshAsync(ct).ConfigureAwait(false) ? NoContent() : StatusCode(StatusCodes.Status429TooManyRequests);

    [AllowAnonymous]
    [HttpGet("health")]
    public IActionResult Health() => Send(new { status = "ok", refreshedAt = service.RefreshedAt });

    private static JsonResult Send(object value) => new(value, Json);

    private static SportsEvent Public(SportsEvent e) => e with { PlaybackUrl = null, StreamType = null };

    private IActionResult Listing(IEnumerable<SportsEvent> events) =>
        Send(new { refreshedAt = service.RefreshedAt, events = events.Select(Public) });
}
