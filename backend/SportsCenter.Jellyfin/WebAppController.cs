using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.StaticFiles;

namespace SportsCenter.Jellyfin;

/// <summary>Serves the built frontend at /SportsCenter/. The files are public; the data behind them needs a sign-in.</summary>
[ApiController]
[AllowAnonymous]
[Route("SportsCenter")]
public sealed class WebAppController : ControllerBase
{
    // Keep in step with deployment/nginx.conf.template.
    private const string Csp = "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' https: http: data:; "
        + "connect-src 'self' https: http:; media-src https: http: blob:; worker-src blob:; frame-src https: http:; object-src 'none'; base-uri 'none'";

    private static readonly FileExtensionContentTypeProvider ContentTypes = new();

    [HttpGet("{**path}")]
    public IActionResult Get(string? path)
    {
        if (string.IsNullOrEmpty(path))
        {
            // The page uses relative links, so it must be opened with the trailing slash.
            if (!Request.Path.Value!.EndsWith('/'))
            {
                return Redirect($"{Request.PathBase}{Request.Path}/");
            }

            path = "index.html";
        }

        var stream = typeof(WebAppController).Assembly.GetManifestResourceStream("web/" + path);
        if (stream is null)
        {
            return NotFound();
        }

        // Everything in assets/ has a content hash in its name.
        Response.Headers.CacheControl = path.StartsWith("assets/", StringComparison.Ordinal) ? "public, max-age=31536000, immutable" : "no-cache";
        Response.Headers.ContentSecurityPolicy = Csp;
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(stream, ContentTypes.TryGetContentType(path, out var type) ? type : "application/octet-stream");
    }
}
