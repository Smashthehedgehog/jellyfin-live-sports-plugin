using MediaBrowser.Common.Configuration;
using MediaBrowser.Common.Plugins;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Plugins;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Serialization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SportsCenter.Core;
using SportsCenter.Sources;

namespace SportsCenter.Jellyfin;

public class PluginConfiguration : BasePluginConfiguration
{
    /// <summary>Empty until saved from the settings page; until then the URLs in SportsSourceSettings.cs are used.</summary>
    public SourceConfig[] Sources { get; set; } = [];

    public int RefreshIntervalMinutes { get; set; } = SportsSourceSettings.RefreshIntervalMinutes;

    public bool EnableLiveGames { get; set; } = SportsSourceSettings.EnableLiveGames;

    public bool EnableUpcomingGames { get; set; } = SportsSourceSettings.EnableUpcomingGames;

    public SportsOptions ToOptions() => new()
    {
        Sources = Sources,
        RefreshIntervalMinutes = RefreshIntervalMinutes,
        EnableLiveGames = EnableLiveGames,
        EnableUpcomingGames = EnableUpcomingGames,
    };
}

public class Plugin : BasePlugin<PluginConfiguration>, IHasWebPages
{
    public Plugin(IApplicationPaths paths, IXmlSerializer xml)
        : base(paths, xml)
    {
        Instance = this;
    }

    public static Plugin? Instance { get; private set; }

    public override string Name => "Sports Center";

    public override string Description => "Live and upcoming games from the sources you choose, playable in any browser.";

    public override Guid Id => Guid.Parse("6d1f3b0e-52a7-4f0c-9b7e-3c8a41d2e975");

    public IEnumerable<PluginPageInfo> GetPages() =>
    [
        new()
        {
            Name = Name,
            EmbeddedResourcePath = "SportsCenter.Jellyfin.configPage.html",
            EnableInMainMenu = true,
            MenuIcon = "sports_soccer",
        },
    ];
}

public class ServiceRegistrator : IPluginServiceRegistrator
{
    public void RegisterServices(IServiceCollection services, IServerApplicationHost applicationHost)
    {
        services.AddSingleton<IPageFetcher, SafeFetcher>();
        services.AddSingleton(provider =>
        {
            var service = new SportsService(
                () => Plugin.Instance?.Configuration.ToOptions() ?? new SportsOptions(),
                new SourceRegistry(provider.GetRequiredService<IPageFetcher>(), TimeProvider.System),
                new EventStore(Path.Combine(provider.GetRequiredService<IApplicationPaths>().DataPath, "sportscenter", "events.db")),
                TimeProvider.System,
                provider.GetRequiredService<ILogger<SportsService>>());
            if (Plugin.Instance is { } plugin)
            {
                // Saved settings apply at once, without waiting for the timer or the manual-refresh limit.
                plugin.ConfigurationChanged += (_, _) => _ = service.RefreshAsync(CancellationToken.None);
            }

            return service;
        });
        services.AddHostedService<RefreshWorker>();
        services.AddHostedService<PluginPageRegistrationService>();
    }
}
