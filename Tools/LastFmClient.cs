namespace Moodwave.Tools;

using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Moodwave.Models;

public class LastFmClient
{
    private readonly HttpClient _httpClient;
    private readonly string _baseUrl;
    private readonly string _user;
    private readonly string _apiKey;

    // Rate limiting: at most 4 requests per second (minimum 250ms between requests)
    private static readonly SemaphoreSlim _rateLimiter = new(1, 1);
    private static DateTime _lastRequestTime = DateTime.MinValue;
    private static readonly TimeSpan MinInterval = TimeSpan.FromMilliseconds(250);

    public LastFmClient(string baseUrl, string user, string apiKey, HttpClient? httpClient = null)
    {
        _baseUrl = baseUrl.TrimEnd('/');
        _user = user;
        _apiKey = apiKey;

        _httpClient = httpClient ?? new HttpClient();
        if (!_httpClient.DefaultRequestHeaders.UserAgent.Any())
        {
            _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("MoodwaveDataGrabber/1.0");
        }
    }

    public async Task<string> GetRecentTracksAsync(int page, int limit, long? from, long? to, CancellationToken ct)
    {
        var urlBuilder = new System.Text.StringBuilder();
        urlBuilder.Append(_baseUrl);
        urlBuilder.Append("?method=user.getrecenttracks");
        urlBuilder.Append("&user=").Append(Uri.EscapeDataString(_user));
        urlBuilder.Append("&api_key=").Append(Uri.EscapeDataString(_apiKey));
        urlBuilder.Append("&page=").Append(page);
        urlBuilder.Append("&limit=").Append(limit);
        urlBuilder.Append("&format=json");

        if (from.HasValue)
        {
            urlBuilder.Append("&from=").Append(from.Value);
        }

        if (to.HasValue)
        {
            urlBuilder.Append("&to=").Append(to.Value);
        }

        return await ExecuteWithRetryAsync(urlBuilder.ToString(), ct);
    }

    public async Task<string> GetUserInfoAsync(CancellationToken ct)
    {
        var urlBuilder = new System.Text.StringBuilder();
        urlBuilder.Append(_baseUrl);
        urlBuilder.Append("?method=user.getinfo");
        urlBuilder.Append("&user=").Append(Uri.EscapeDataString(_user));
        urlBuilder.Append("&api_key=").Append(Uri.EscapeDataString(_apiKey));
        urlBuilder.Append("&format=json");

        return await ExecuteWithRetryAsync(urlBuilder.ToString(), ct);
    }

    /// <summary>
    /// artist.getTopTags / album.getTopTags / track.getTopTags with autocorrect=1.
    /// For Album and Track, <paramref name="name"/> is the album or track title.
    /// Goes through the same shared rate limiter and retry logic as every other call.
    /// </summary>
    public async Task<string> GetTopTagsAsync(TagLevel level, string artist, string? name, CancellationToken ct)
    {
        var urlBuilder = new System.Text.StringBuilder();
        urlBuilder.Append(_baseUrl);
        switch (level)
        {
            case TagLevel.Artist:
                urlBuilder.Append("?method=artist.gettoptags");
                break;
            case TagLevel.Album:
                urlBuilder.Append("?method=album.gettoptags");
                urlBuilder.Append("&album=").Append(Uri.EscapeDataString(name ?? string.Empty));
                break;
            case TagLevel.Track:
                urlBuilder.Append("?method=track.gettoptags");
                urlBuilder.Append("&track=").Append(Uri.EscapeDataString(name ?? string.Empty));
                break;
        }
        urlBuilder.Append("&artist=").Append(Uri.EscapeDataString(artist));
        urlBuilder.Append("&autocorrect=1");
        urlBuilder.Append("&api_key=").Append(Uri.EscapeDataString(_apiKey));
        urlBuilder.Append("&format=json");

        return await ExecuteWithRetryAsync(urlBuilder.ToString(), ct);
    }

    private async Task<string> ExecuteWithRetryAsync(string url, CancellationToken ct)
    {
        int maxAttempts = 5;
        int[] delaysSeconds = { 1, 2, 4, 8, 16 };

        for (int attempt = 1; attempt <= maxAttempts; attempt++)
        {
            ct.ThrowIfCancellationRequested();

            // Enforce rate limit (max 4 req/sec)
            await _rateLimiter.WaitAsync(ct);
            try
            {
                var elapsed = DateTime.UtcNow - _lastRequestTime;
                if (elapsed < MinInterval)
                {
                    await Task.Delay(MinInterval - elapsed, ct);
                }
                _lastRequestTime = DateTime.UtcNow;
            }
            finally
            {
                _rateLimiter.Release();
            }

            HttpResponseMessage response;
            try
            {
                response = await _httpClient.GetAsync(url, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                if (attempt == maxAttempts) throw;
                await Task.Delay(TimeSpan.FromSeconds(delaysSeconds[attempt - 1]), ct);
                continue;
            }

            string content = await response.Content.ReadAsStringAsync(ct);

            if (!response.IsSuccessStatusCode)
            {
                // Last.fm often sends its error JSON with a 4xx status (e.g. error 6 "not found").
                // Fall through to the error handling below so the Last.fm code isn't lost.
                bool hasLastFmError = TryExtractLastFmError(content, out _, out _);

                // Retryable HTTP 5xx errors
                if (!hasLastFmError && (int)response.StatusCode >= 500 && attempt < maxAttempts)
                {
                    await Task.Delay(TimeSpan.FromSeconds(delaysSeconds[attempt - 1]), ct);
                    continue;
                }

                if (!hasLastFmError)
                    throw new HttpRequestException($"Last.fm returned HTTP status {response.StatusCode}");
            }

            // Check for Last.fm API error JSON (HTTP 200 or 4xx)
            if (TryExtractLastFmError(content, out int errorCode, out string errorMessage))
            {
                // Retryable Last.fm error codes: 8 (Operation failed), 11 (Service offline), 16 (The service is temporarily unavailable), 29 (Rate limit exceeded)
                if ((errorCode == 8 || errorCode == 11 || errorCode == 16 || errorCode == 29) && attempt < maxAttempts)
                {
                    await Task.Delay(TimeSpan.FromSeconds(delaysSeconds[attempt - 1]), ct);
                    continue;
                }

                throw new LastFmApiException(errorCode, errorMessage);
            }

            return content;
        }

        throw new HttpRequestException("Failed to complete Last.fm request after maximum retry attempts.");
    }

    private static bool TryExtractLastFmError(string json, out int errorCode, out string message)
    {
        errorCode = 0;
        message = string.Empty;

        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("error", out var errorProp))
            {
                errorCode = errorProp.GetInt32();
                message = doc.RootElement.TryGetProperty("message", out var msgProp) 
                    ? msgProp.GetString() ?? "Unknown Last.fm error" 
                    : "Unknown Last.fm error";
                return true;
            }
        }
        catch
        {
            // If JSON parsing fails here, let the caller parser deal with it or surface as is
        }

        return false;
    }
}