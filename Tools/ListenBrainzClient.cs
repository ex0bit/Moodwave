namespace Moodwave.Tools;

using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;

/// <summary>The two ListenBrainz calls the sync needs (an interface so the sync can be tested without network).</summary>
public interface IListenBrainzApi
{
    /// <summary>Up to <paramref name="count"/> listens with listened_at &lt; maxTs, newest first.</summary>
    Task<string> GetListensAsync(long maxTs, int count, CancellationToken ct);

    Task<string> GetListenCountAsync(CancellationToken ct);
}

/// <summary>
/// ListenBrainz HTTP client. Listens are public, so no token is needed; with a token (Settings → User token)
/// requests count against the user's own rate limit. Honors X-RateLimit-Remaining / X-RateLimit-Reset-In,
/// retries 429, 5xx and connection failures with growing pauses.
/// </summary>
public class ListenBrainzClient : IListenBrainzApi
{
    public const string DefaultBaseUrl = "https://api.listenbrainz.org";
    public const int MaxListensPerRequest = 1000;

    private static readonly int[] RetryDelaysSeconds = { 2, 5, 15, 30, 60, 120 };

    private readonly HttpClient _http;
    private readonly string _baseUrl;
    private readonly string _user;

    public ListenBrainzClient(string user, string? token = null, string? baseUrl = null, HttpClient? httpClient = null)
    {
        _user = user;
        _baseUrl = (string.IsNullOrWhiteSpace(baseUrl) ? DefaultBaseUrl : baseUrl).TrimEnd('/');
        _http = httpClient ?? new HttpClient { Timeout = TimeSpan.FromMinutes(3) };
        if (!_http.DefaultRequestHeaders.UserAgent.Any())
            _http.DefaultRequestHeaders.UserAgent.ParseAdd("MoodwaveDataGrabber/1.0");
        if (!string.IsNullOrWhiteSpace(token))
            _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Token", token);
    }

    public Task<string> GetListensAsync(long maxTs, int count, CancellationToken ct) =>
        GetAsync($"/1/user/{Uri.EscapeDataString(_user)}/listens?max_ts={maxTs}&count={Math.Clamp(count, 1, MaxListensPerRequest)}", ct);

    public Task<string> GetListenCountAsync(CancellationToken ct) =>
        GetAsync($"/1/user/{Uri.EscapeDataString(_user)}/listen-count", ct);

    private async Task<string> GetAsync(string path, CancellationToken ct)
    {
        for (int attempt = 0; ; attempt++)
        {
            HttpResponseMessage response;
            try
            {
                response = await _http.GetAsync(_baseUrl + path, ct);
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
            {
                if (attempt >= RetryDelaysSeconds.Length) throw;
                await Task.Delay(TimeSpan.FromSeconds(RetryDelaysSeconds[attempt]), ct);
                continue;
            }

            using (response)
            {
                string body = await response.Content.ReadAsStringAsync(ct);
                if (response.IsSuccessStatusCode)
                {
                    if (Header(response, "X-RateLimit-Remaining") is <= 0 && Header(response, "X-RateLimit-Reset-In") is long wait)
                        await Task.Delay(TimeSpan.FromSeconds(wait + 1), ct);
                    return body;
                }

                bool retryable = response.StatusCode == HttpStatusCode.TooManyRequests || (int)response.StatusCode >= 500;
                if (!retryable || attempt >= RetryDelaysSeconds.Length)
                    throw new ListenBrainzApiException((int)response.StatusCode, body.Length > 300 ? body[..300] : body);

                long delay = response.StatusCode == HttpStatusCode.TooManyRequests && Header(response, "X-RateLimit-Reset-In") is long r
                    ? r + 1
                    : RetryDelaysSeconds[attempt];
                await Task.Delay(TimeSpan.FromSeconds(delay), ct);
            }
        }
    }

    private static long? Header(HttpResponseMessage r, string name) =>
        r.Headers.TryGetValues(name, out var values) && long.TryParse(values.FirstOrDefault(), out long v) ? v : null;
}
