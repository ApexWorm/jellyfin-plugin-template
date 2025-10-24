using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.Template.Configuration;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.Template.Services.Playback;

/// <summary>
/// Wrapper around the yt-dlp command line tool to fetch streaming URLs and downloads.
/// </summary>
public sealed class YtDlpService
{
    private readonly ILogger<YtDlpService> _logger;
    private readonly ConcurrentDictionary<string, CachedStream> _streamCache = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Initializes a new instance of the <see cref="YtDlpService"/> class.
    /// </summary>
    /// <param name="logger">Logger instance.</param>
    public YtDlpService(ILogger<YtDlpService> logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// Retrieves a streaming URL for the supplied search query.
    /// </summary>
    /// <param name="query">The search query to hand to yt-dlp.</param>
    /// <param name="format">yt-dlp format string.</param>
    /// <param name="cacheDuration">How long the resolved URL should be cached.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The resolved streaming URI.</returns>
    public async Task<Uri?> GetStreamUrlAsync(string query, string format, TimeSpan cacheDuration, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return null;
        }

        var configuration = Plugin.Instance?.Configuration ?? new PluginConfiguration();
        var cacheKey = string.Create(CultureInfo.InvariantCulture, $"{query}|{format}");
        if (_streamCache.TryGetValue(cacheKey, out var cached) && cached.IsValid)
        {
            return cached.Url;
        }

        var arguments = BuildArgumentList(
            "--no-playlist",
            "--ignore-config",
            "--default-search", "ytsearch",
            "--format", format,
            "--get-url",
            string.Create(CultureInfo.InvariantCulture, $"ytsearch1:{query}"));

        var output = await RunYtDlpAsync(configuration.YtDlpPath, arguments, cancellationToken).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(output))
        {
            return null;
        }

        var url = output.Trim().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (url.Length == 0)
        {
            return null;
        }

        if (Uri.TryCreate(url[0], UriKind.Absolute, out var result))
        {
            _streamCache[cacheKey] = new CachedStream(result, DateTimeOffset.UtcNow.Add(cacheDuration));
            return result;
        }

        _logger.LogWarning("yt-dlp returned an invalid URL for query '{Query}'.", query);
        return null;
    }

    /// <summary>
    /// Downloads the entire track using yt-dlp and saves it at the provided path.
    /// </summary>
    /// <param name="query">Search query.</param>
    /// <param name="format">Preferred download format.</param>
    /// <param name="destinationFile">Destination file path.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    public async Task<bool> DownloadAsync(string query, string format, string destinationFile, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return false;
        }

        var configuration = Plugin.Instance?.Configuration ?? new PluginConfiguration();
        Directory.CreateDirectory(Path.GetDirectoryName(destinationFile) ?? string.Empty);

        var arguments = BuildArgumentList(
            "--no-playlist",
            "--ignore-config",
            "--default-search", "ytsearch",
            "--format", format,
            "--output", destinationFile,
            string.Create(CultureInfo.InvariantCulture, $"ytsearch1:{query}"));

        var output = await RunYtDlpAsync(configuration.YtDlpPath, arguments, cancellationToken).ConfigureAwait(false);
        if (!File.Exists(destinationFile))
        {
            _logger.LogWarning("yt-dlp did not create an output file for query '{Query}'. Output: {Output}", query, output);
            return false;
        }

        return true;
    }

    private static IReadOnlyList<string> BuildArgumentList(params string[] values) => values;

    private async Task<string> RunYtDlpAsync(string executablePath, IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(executablePath))
        {
            throw new InvalidOperationException("yt-dlp path has not been configured.");
        }

        var startInfo = new ProcessStartInfo
        {
            FileName = executablePath,
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        var outputBuilder = new StringBuilder();
        var errorBuilder = new StringBuilder();

        using var process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };

        process.OutputDataReceived += (_, args) =>
        {
            if (!string.IsNullOrEmpty(args.Data))
            {
                outputBuilder.AppendLine(args.Data);
            }
        };

        process.ErrorDataReceived += (_, args) =>
        {
            if (!string.IsNullOrEmpty(args.Data))
            {
                errorBuilder.AppendLine(args.Data);
            }
        };

        try
        {
            if (!process.Start())
            {
                throw new InvalidOperationException("Failed to start yt-dlp process.");
            }

            process.BeginOutputReadLine();
            process.BeginErrorReadLine();

            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);

            if (process.ExitCode != 0)
            {
                var error = errorBuilder.ToString();
                _logger.LogWarning("yt-dlp exited with code {ExitCode}. Error: {Error}", process.ExitCode, error);
            }
        }
        catch (OperationCanceledException)
        {
            try
            {
                if (!process.HasExited)
                {
                    process.Kill(true);
                }
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Failed to kill yt-dlp process after cancellation.");
            }

            throw;
        }

        return outputBuilder.ToString();
    }

    private sealed record CachedStream(Uri Url, DateTimeOffset Expires)
    {
        public bool IsValid => DateTimeOffset.UtcNow <= Expires;
    }
}
