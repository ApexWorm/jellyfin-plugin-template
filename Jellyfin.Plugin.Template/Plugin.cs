using System;
using System.Collections.Generic;
using System.Globalization;
using Jellyfin.Plugin.Template.Configuration;
using Jellyfin.Plugin.Template.Providers;
using Jellyfin.Plugin.Template.Services.Metadata;
using Jellyfin.Plugin.Template.Services.Playback;
using Jellyfin.Plugin.Template.UserData;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Common.Plugins;
using MediaBrowser.Controller.Entities.Audio;
using MediaBrowser.Controller.Plugins;
using MediaBrowser.Controller.Providers;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Serialization;
using Microsoft.Extensions.DependencyInjection;

namespace Jellyfin.Plugin.Template;

/// <summary>
/// The main plugin.
/// </summary>
public class Plugin : BasePlugin<PluginConfiguration>, IHasWebPages
{
    /// <summary>
    /// Initializes a new instance of the <see cref="Plugin"/> class.
    /// </summary>
    /// <param name="applicationPaths">Instance of the <see cref="IApplicationPaths"/> interface.</param>
    /// <param name="xmlSerializer">Instance of the <see cref="IXmlSerializer"/> interface.</param>
    public Plugin(IApplicationPaths applicationPaths, IXmlSerializer xmlSerializer)
        : base(applicationPaths, xmlSerializer)
    {
        Instance = this;
    }

    /// <inheritdoc />
    public override string Name => "Lyrics Stream";

    /// <inheritdoc />
    public override Guid Id => Guid.Parse("52d86cf4-5ad6-4fdf-89c9-702cc4c1640f");

    /// <inheritdoc />
    public override string Description => "Streams songs by resolving YouTube audio with yt-dlp and downloads liked tracks automatically.";

    /// <inheritdoc />
    public override void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<SongMetadataClient>();
        services.AddSingleton<YtDlpService>();
        services.AddSingleton<SongStreamManager>();
        services.AddSingleton<LyricsStreamMediaSourceProvider>();
        services.AddSingleton<IMediaSourceProvider>(provider => provider.GetRequiredService<LyricsStreamMediaSourceProvider>());
        services.AddSingleton<LyricsStreamMetadataProvider>();
        services.AddSingleton<IRemoteMetadataProvider<Audio, SongInfo>>(provider => provider.GetRequiredService<LyricsStreamMetadataProvider>());
        services.AddSingleton<IRemoteSearchProvider<Audio, SongInfo>>(provider => provider.GetRequiredService<LyricsStreamMetadataProvider>());
        services.AddSingleton<IServerEntryPoint, LikedTrackDownloadListener>();
    }

    /// <summary>
    /// Gets the current plugin instance.
    /// </summary>
    public static Plugin? Instance { get; private set; }

    /// <inheritdoc />
    public IEnumerable<PluginPageInfo> GetPages()
    {
        return
        [
            new PluginPageInfo
            {
                Name = Name,
                EmbeddedResourcePath = string.Format(CultureInfo.InvariantCulture, "{0}.Configuration.configPage.html", GetType().Namespace)
            }
        ];
    }
}
