using System.Collections.Generic;

namespace Jellyfin.Plugin.Template.Services.Metadata;

/// <summary>
/// Represents a single song entry returned by the metadata API.
/// </summary>
public sealed class SongMetadataResult
{
    /// <summary>
    /// Gets or sets the external identifier.
    /// </summary>
    public string? ExternalId { get; set; }

    /// <summary>
    /// Gets or sets the song title.
    /// </summary>
    public string? Title { get; set; }

    /// <summary>
    /// Gets or sets the album title.
    /// </summary>
    public string? Album { get; set; }

    /// <summary>
    /// Gets or sets the primary artist name(s).
    /// </summary>
    public IReadOnlyList<string>? Artists { get; set; }

    /// <summary>
    /// Gets or sets the duration of the track, in seconds.
    /// </summary>
    public double? DurationSeconds { get; set; }

    /// <summary>
    /// Gets or sets the artwork URL associated with the track.
    /// </summary>
    public string? ArtworkUrl { get; set; }
}
