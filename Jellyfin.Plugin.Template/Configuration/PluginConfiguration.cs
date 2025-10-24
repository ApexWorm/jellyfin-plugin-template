using MediaBrowser.Model.Plugins;

namespace Jellyfin.Plugin.Template.Configuration;

/// <summary>
/// Plugin configuration.
/// </summary>
public class PluginConfiguration : BasePluginConfiguration
{
    /// <summary>
    /// Initializes a new instance of the <see cref="PluginConfiguration"/> class.
    /// </summary>
    public PluginConfiguration()
    {
        MetadataApiBaseUrl = "https://metadata.example/api";
        MetadataApiKey = string.Empty;
        YtDlpPath = "yt-dlp";
        StreamingAudioFormat = "bestaudio/best";
        DownloadFolder = "plugins/lyrics-stream/downloads";
        StreamCacheDurationMinutes = 10;
    }

    /// <summary>
    /// Gets or sets the base URL of the metadata API used for song discovery.
    /// </summary>
    public string MetadataApiBaseUrl { get; set; }

    /// <summary>
    /// Gets or sets the API key used for the metadata API.
    /// </summary>
    public string MetadataApiKey { get; set; }

    /// <summary>
    /// Gets or sets the yt-dlp executable path.
    /// </summary>
    public string YtDlpPath { get; set; }

    /// <summary>
    /// Gets or sets the preferred streaming audio format.
    /// </summary>
    public string StreamingAudioFormat { get; set; }

    /// <summary>
    /// Gets or sets the folder where liked tracks are downloaded.
    /// </summary>
    public string DownloadFolder { get; set; }

    /// <summary>
    /// Gets or sets the duration, in minutes, that stream URLs are cached for playback.
    /// </summary>
    public int StreamCacheDurationMinutes { get; set; }
}
