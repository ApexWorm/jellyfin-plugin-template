using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.Template.Configuration;
using Jellyfin.Plugin.Template.Services.Metadata;
using Microsoft.Extensions.Logging;
using MediaBrowser.Controller.Entities.Audio;

namespace Jellyfin.Plugin.Template.Services.Playback;

/// <summary>
/// Coordinates fetching stream URLs and downloads for remote songs.
/// </summary>
public sealed class SongStreamManager
{
    private static readonly Regex InvalidFileCharacters = new(@"[\\/:*?""<>|]", RegexOptions.Compiled);

    private readonly SongMetadataClient _metadataClient;
    private readonly YtDlpService _ytDlpService;
    private readonly ILogger<SongStreamManager> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="SongStreamManager"/> class.
    /// </summary>
    /// <param name="metadataClient">Client used to query the metadata API.</param>
    /// <param name="ytDlpService">Service used to talk to yt-dlp.</param>
    /// <param name="logger">Logger instance.</param>
    public SongStreamManager(SongMetadataClient metadataClient, YtDlpService ytDlpService, ILogger<SongStreamManager> logger)
    {
        _metadataClient = metadataClient;
        _ytDlpService = ytDlpService;
        _logger = logger;
    }

    /// <summary>
    /// Gets a streaming URL for the supplied <see cref="Audio"/> item.
    /// </summary>
    /// <param name="audio">Audio item representing the song.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The streaming URI or <c>null</c> if it could not be resolved.</returns>
    public async Task<Uri?> GetStreamUrlAsync(Audio audio, CancellationToken cancellationToken)
    {
        var configuration = Plugin.Instance?.Configuration ?? new PluginConfiguration();
        var query = await GetSearchQueryAsync(audio, cancellationToken).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(query))
        {
            return null;
        }

        var cacheDuration = TimeSpan.FromMinutes(Math.Max(1, configuration.StreamCacheDurationMinutes));
        return await _ytDlpService.GetStreamUrlAsync(query, configuration.StreamingAudioFormat, cacheDuration, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Downloads the full media file for the supplied <see cref="Audio"/> item.
    /// </summary>
    /// <param name="audio">Audio item.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    public async Task DownloadAsync(Audio audio, CancellationToken cancellationToken)
    {
        var configuration = Plugin.Instance?.Configuration ?? new PluginConfiguration();
        var query = await GetSearchQueryAsync(audio, cancellationToken).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(query))
        {
            _logger.LogWarning("Unable to build yt-dlp query for {SongTitle}.", audio.Name);
            return;
        }

        var destinationFile = GetDestinationPath(audio, configuration);
        var success = await _ytDlpService.DownloadAsync(query, configuration.StreamingAudioFormat, destinationFile, cancellationToken).ConfigureAwait(false);
        if (!success)
        {
            _logger.LogWarning("Download failed for {SongTitle}.", audio.Name);
        }
    }

    private async Task<string?> GetSearchQueryAsync(Audio audio, CancellationToken cancellationToken)
    {
        var basicQuery = BuildDefaultQuery(audio);
        var results = await _metadataClient.SearchAsync(basicQuery, cancellationToken).ConfigureAwait(false);
        var bestMatch = results.FirstOrDefault();
        if (bestMatch is null)
        {
            return basicQuery;
        }

        if (string.IsNullOrWhiteSpace(bestMatch.Title))
        {
            return basicQuery;
        }

        var parts = bestMatch.Artists is not null && bestMatch.Artists.Count > 0
            ? string.Join(" ", bestMatch.Artists)
            : string.Empty;

        return string.Join(" ", new[]
        {
            bestMatch.Title,
            parts,
            string.IsNullOrWhiteSpace(bestMatch.Album) ? null : bestMatch.Album,
            "lyrics"
        }.Where(v => !string.IsNullOrWhiteSpace(v)));
    }

    private static string BuildDefaultQuery(Audio audio)
    {
        var artist = audio.Artists?.FirstOrDefault() ?? audio.AlbumArtist ?? string.Empty;
        var album = audio.Album ?? string.Empty;
        return string.Join(" ", new[] { audio.Name, artist, album, "lyrics" }.Where(v => !string.IsNullOrWhiteSpace(v)));
    }

    private static string GetDestinationPath(Audio audio, PluginConfiguration configuration)
    {
        var root = Plugin.Instance?.ApplicationPaths?.DataPath ?? AppContext.BaseDirectory;
        var folder = configuration.DownloadFolder;
        if (string.IsNullOrWhiteSpace(folder))
        {
            folder = "plugins/lyrics-stream/downloads";
        }

        var sanitizedArtist = Sanitize(audio.Artists?.FirstOrDefault() ?? audio.AlbumArtist ?? "Unknown Artist");
        var sanitizedTitle = Sanitize(audio.Name ?? "Unknown Song");

        var directory = Path.Combine(root, folder, sanitizedArtist);
        Directory.CreateDirectory(directory);

        return Path.Combine(directory, sanitizedTitle + ".m4a");
    }

    private static string Sanitize(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "Unknown";
        }

        return InvalidFileCharacters.Replace(value, "_");
    }
}
