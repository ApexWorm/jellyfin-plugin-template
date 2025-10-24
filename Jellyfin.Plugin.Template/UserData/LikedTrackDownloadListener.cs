using System;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.Template.Services.Playback;
using MediaBrowser.Controller.Entities.Audio;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Plugins;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.Template.UserData;

/// <summary>
/// Watches for user "like" actions and triggers downloads for the affected tracks.
/// </summary>
public sealed class LikedTrackDownloadListener : IServerEntryPoint
{
    private readonly IUserDataManager _userDataManager;
    private readonly SongStreamManager _streamManager;
    private readonly ILogger<LikedTrackDownloadListener> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="LikedTrackDownloadListener"/> class.
    /// </summary>
    /// <param name="userDataManager">User data manager.</param>
    /// <param name="streamManager">Stream manager.</param>
    /// <param name="logger">Logger.</param>
    public LikedTrackDownloadListener(IUserDataManager userDataManager, SongStreamManager streamManager, ILogger<LikedTrackDownloadListener> logger)
    {
        _userDataManager = userDataManager;
        _streamManager = streamManager;
        _logger = logger;
    }

    /// <inheritdoc />
    public void Run()
    {
        _userDataManager.UserDataSaved += OnUserDataSaved;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _userDataManager.UserDataSaved -= OnUserDataSaved;
    }

    private void OnUserDataSaved(object? sender, UserDataSaveEventArgs e)
    {
        if (e.Item is not Audio audio)
        {
            return;
        }

        if (!e.UserData.IsFavorite)
        {
            return;
        }

        _logger.LogInformation("Favorite toggled for {SongTitle}; triggering download.", audio.Name);
        _ = Task.Run(async () =>
        {
            try
            {
                await _streamManager.DownloadAsync(audio, CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to download liked track {SongTitle}.", audio.Name);
            }
        });
    }
}
