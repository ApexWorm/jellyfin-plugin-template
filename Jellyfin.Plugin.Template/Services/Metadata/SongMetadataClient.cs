using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.Template.Configuration;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.Template.Services.Metadata;

/// <summary>
/// Client used to communicate with the external metadata API that powers search results.
/// </summary>
public class SongMetadataClient : IDisposable
{
    private readonly ILogger<SongMetadataClient> _logger;
    private readonly HttpClient _httpClient;

    /// <summary>
    /// Initializes a new instance of the <see cref="SongMetadataClient"/> class.
    /// </summary>
    /// <param name="logger">Logger instance.</param>
    public SongMetadataClient(ILogger<SongMetadataClient> logger)
    {
        _logger = logger;
        _httpClient = new HttpClient();
    }

    /// <summary>
    /// Searches the metadata API for tracks that match the supplied query string.
    /// </summary>
    /// <param name="query">The search query provided by the user.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A collection of <see cref="SongMetadataResult"/> objects.</returns>
    public async Task<IReadOnlyList<SongMetadataResult>> SearchAsync(string query, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return Array.Empty<SongMetadataResult>();
        }

        var configuration = Plugin.Instance?.Configuration ?? new PluginConfiguration();
        if (string.IsNullOrWhiteSpace(configuration.MetadataApiBaseUrl))
        {
            _logger.LogWarning("Metadata API base URL is not configured. Unable to execute search for query '{Query}'.", query);
            return Array.Empty<SongMetadataResult>();
        }

        var builder = new StringBuilder();
        builder.Append(configuration.MetadataApiBaseUrl.TrimEnd('/'));
        builder.Append("/search?");
        builder.Append("q=");
        builder.Append(Uri.EscapeDataString(query));

        using var request = new HttpRequestMessage(HttpMethod.Get, builder.ToString());
        if (!string.IsNullOrWhiteSpace(configuration.MetadataApiKey))
        {
            request.Headers.TryAddWithoutValidation("X-Api-Key", configuration.MetadataApiKey);
        }

        try
        {
            using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Metadata API returned status code {StatusCode} for query '{Query}'.", response.StatusCode, query);
                return Array.Empty<SongMetadataResult>();
            }

            await using var contentStream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            var payload = await JsonSerializer.DeserializeAsync<SearchResponse>(contentStream, cancellationToken: cancellationToken).ConfigureAwait(false);
            return payload?.Results ?? Array.Empty<SongMetadataResult>();
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Metadata search failed for query '{Query}'.", query);
            return Array.Empty<SongMetadataResult>();
        }
    }

    private sealed record SearchResponse(IReadOnlyList<SongMetadataResult> Results);

    /// <inheritdoc />
    public void Dispose()
    {
        _httpClient.Dispose();
        GC.SuppressFinalize(this);
    }
}
