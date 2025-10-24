using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.Template.Services.Metadata;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Audio;
using MediaBrowser.Controller.Providers;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.Providers;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.Template.Providers;

/// <summary>
/// Remote metadata provider that delegates search to an external metadata API.
/// </summary>
public class LyricsStreamMetadataProvider : IRemoteMetadataProvider<Audio, SongInfo>, IRemoteSearchProvider<Audio, SongInfo>, IHasOrder
{
    private readonly SongMetadataClient _metadataClient;
    private readonly ILogger<LyricsStreamMetadataProvider> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="LyricsStreamMetadataProvider"/> class.
    /// </summary>
    /// <param name="metadataClient">Metadata client.</param>
    /// <param name="logger">Logger instance.</param>
    public LyricsStreamMetadataProvider(SongMetadataClient metadataClient, ILogger<LyricsStreamMetadataProvider> logger)
    {
        _metadataClient = metadataClient;
        _logger = logger;
    }

    /// <inheritdoc />
    public string Name => Plugin.Instance?.Name ?? "Lyrics Stream";

    /// <inheritdoc />
    public int Order => 0;

    /// <inheritdoc />
    public async Task<IEnumerable<RemoteSearchResult>> GetSearchResults(RemoteSearchQuery<SongInfo> searchInfo, CancellationToken cancellationToken)
    {
        var query = BuildSearchTerm(searchInfo);
        var results = await _metadataClient.SearchAsync(query, cancellationToken).ConfigureAwait(false);
        if (results.Count == 0)
        {
            _logger.LogDebug("No remote metadata results returned for query '{Query}'.", query);
        }
        return results.Select(result =>
        {
            var remoteResult = new RemoteSearchResult
            {
                Name = result.Title ?? searchInfo.Name,
                Album = result.Album,
                RunTimeTicks = result.DurationSeconds.HasValue ? (long?)TimeSpan.FromSeconds(result.DurationSeconds.Value).Ticks : null,
                ImageUrl = result.ArtworkUrl,
                SearchProviderName = Name
            };

            if (!string.IsNullOrWhiteSpace(result.ExternalId))
            {
                remoteResult.ProviderIds ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                remoteResult.ProviderIds[Constants.ProviderId] = result.ExternalId;
            }

            return remoteResult;
        }).ToList();
    }

    /// <inheritdoc />
    public async Task<MetadataResult<Audio>> GetMetadata(SongInfo info, CancellationToken cancellationToken)
    {
        var query = BuildSearchTerm(info);
        var searchResults = await _metadataClient.SearchAsync(query, cancellationToken).ConfigureAwait(false);
        var first = searchResults.FirstOrDefault();

        var result = new MetadataResult<Audio>
        {
            Item = new Audio(),
            HasMetadata = first is not null
        };

        if (first is null)
        {
            _logger.LogDebug("No metadata found for query '{Query}'.", query);
            return result;
        }

        result.Item.Name = first.Title ?? info.Name ?? string.Empty;
        result.Item.Album = first.Album ?? info.Album;
        if (first.Artists is not null && first.Artists.Count > 0)
        {
            result.Item.Artists = first.Artists.ToArray();
            result.Item.AlbumArtist = first.Artists[0];
        }
        else if (info.Artists is not null)
        {
            result.Item.Artists = info.Artists.ToArray();
            result.Item.AlbumArtist = info.Artists.FirstOrDefault();
        }

        if (!string.IsNullOrWhiteSpace(first.ExternalId))
        {
            result.Item.SetProviderId(Constants.ProviderId, first.ExternalId);
        }

        result.Provider = Name;
        return result;
    }

    /// <inheritdoc />
    public Task<IEnumerable<ImageType>> GetSupportedImages(BaseItem item)
    {
        IEnumerable<ImageType> images = new[] { ImageType.Primary };
        return Task.FromResult(images);
    }

    private static string BuildSearchTerm(SongInfo searchInfo)
    {
        if (!string.IsNullOrWhiteSpace(searchInfo.SearchTerm))
        {
            return searchInfo.SearchTerm;
        }

        var parts = new List<string?>
        {
            searchInfo.Name,
            searchInfo.Album,
            searchInfo.AlbumArtist
        };

        if (searchInfo.Artists is not null)
        {
            parts.AddRange(searchInfo.Artists);
        }

        return string.Join(" ", parts.Where(p => !string.IsNullOrWhiteSpace(p))) + " lyrics";
    }
}
