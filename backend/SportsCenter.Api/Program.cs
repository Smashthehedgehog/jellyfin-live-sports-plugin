using Microsoft.AspNetCore.Authentication;
using SportsCenter.Api;
using SportsCenter.Core;
using SportsCenter.Sources;

if (args is ["check", ..])
{
    using var fetcher = new SafeFetcher();
    return await SourceCheck.RunAsync(args[1..], fetcher, Console.Out);
}

var builder = WebApplication.CreateBuilder(args);
var dataDir = builder.Configuration["DATA_DIR"] ?? "data";
var configFile = Path.GetFullPath(builder.Configuration["SOURCES_FILE"] ?? "config/sports-sources.json");
var jellyfinUrl = builder.Configuration["JELLYFIN_URL"]
    ?? throw new InvalidOperationException("Set JELLYFIN_URL, for example http://jellyfin_server_1:8096");

builder.Configuration.AddJsonFile(configFile, optional: true, reloadOnChange: true);
builder.Services.AddMemoryCache();
builder.Services.AddHttpClient(JellyfinAuthHandler.Scheme, c =>
{
    c.BaseAddress = new Uri(jellyfinUrl.TrimEnd('/') + "/");
    c.Timeout = TimeSpan.FromSeconds(10);
});
builder.Services.AddAuthentication(JellyfinAuthHandler.Scheme)
    .AddScheme<AuthenticationSchemeOptions, JellyfinAuthHandler>(JellyfinAuthHandler.Scheme, null);
builder.Services.AddAuthorization();
builder.Services.AddControllers().AddApplicationPart(typeof(SportsController).Assembly);

builder.Services.AddSingleton<IPageFetcher, SafeFetcher>();
builder.Services.AddSingleton(provider => new SportsService(
    () => builder.Configuration.Get<SportsOptions>() ?? new SportsOptions(),
    new SourceRegistry(provider.GetRequiredService<IPageFetcher>(), TimeProvider.System),
    new EventStore(Path.Combine(dataDir, "events.db")),
    TimeProvider.System,
    provider.GetRequiredService<ILogger<SportsService>>()));
builder.Services.AddHostedService<RefreshWorker>();

var app = builder.Build();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.Run();
return 0;
