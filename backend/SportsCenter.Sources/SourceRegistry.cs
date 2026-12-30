using SportsCenter.Core;

namespace SportsCenter.Sources;

/// <summary>Maps the adapter name in a source's settings to its code. Add new site adapters here.</summary>
public sealed class SourceRegistry(IPageFetcher fetcher, TimeProvider clock) : ISourceRegistry
{
    public ISportsSource Create(SourceConfig config) => config.Adapter switch
    {
        "schema-org" => new SchemaOrgAdapter(config, fetcher, clock),
        "json-feed" => new JsonFeedAdapter(config, fetcher),
        _ => throw new FormatException($"There is no adapter called '{config.Adapter}'."),
    };
}
