using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.Template.Services.Playback;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Audio;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Dto;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.MediaSources;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.Template.Providers;

/// <summary>
/// Media source provider that resolves playback to a remote yt-dlp stream.
/// </summary>
public class LyricsStreamMediaSourceProvider : IMediaSourceProvider
{
    private readonly SongStreamManager _streamManager;
    private readonly ILogger<LyricsStreamMediaSourceProvider> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="LyricsStreamMediaSourceProvider"/> class.
    /// </summary>
    /// <param name="streamManager">Manager responsible for interacting with yt-dlp.</param>
    /// <param name="logger">Logger instance.</param>
    public LyricsStreamMediaSourceProvider(SongStreamManager streamManager, ILogger<LyricsStreamMediaSourceProvider> logger)
    {
        _streamManager = streamManager;
        _logger = logger;
    }

    /// <inheritdoc />
    public string Name => Plugin.Instance?.Name ?? "Lyrics Stream";

    /// <inheritdoc />
    public MediaSourceType MediaSourceType => MediaSourceType.Default;

    /// <inheritdoc />
    public bool Supports(BaseItem item)
        => item is Audio audio && audio.GetProviderId(Constants.ProviderId) is not null;

    /// <inheritdoc />
    public async Task<IEnumerable<MediaSourceInfo>> GetMediaSources(BaseItem item, CancellationToken cancellationToken)
    {
        if (item is not Audio audio)
        {
            return Array.Empty<MediaSourceInfo>();
        }

        var streamUrl = await _streamManager.GetStreamUrlAsync(audio, cancellationToken).ConfigureAwait(false);
        if (streamUrl is null)
        {
            _logger.LogWarning("Unable to resolve stream URL for {SongTitle}.", audio.Name);
            return Array.Empty<MediaSourceInfo>();
        }

        var mediaSource = new MediaSourceInfo
        {
            Id = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{Constants.ProviderId}-{audio.Id}"),
            Name = Name,
            Path = streamUrl.ToString(),
            Protocol = MediaProtocol.Http,
            IsRemote = true,
            RequiresOpening = false,
            SupportsDirectPlay = true,
            SupportsDirectStream = true,
            RequiresClosing = false,
            MediaStreams = new List<MediaStream>(),
            Container = "m4a"
        };

        return new[] { mediaSource };
    }

    /// <inheritdoc />
    public Task<IEnumerable<MediaSourceInfo>> GetMediaSources(BaseItem item, IProgress<double> progress, CancellationToken cancellationToken)
        => GetMediaSources(item, cancellationToken);
}
