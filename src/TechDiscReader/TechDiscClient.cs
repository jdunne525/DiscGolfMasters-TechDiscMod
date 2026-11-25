// The TechDisc V2 HTTP calls, as the documentation describes them.
//
// Base URL https://api.techdisc.com; Authorization: Bearer &lt;play token&gt; on every request;
// every response is Cache-Control: no-store, so nothing here caches or replays a body.
// The per-account budget is 60 requests/minute and 1,000/hour, and the wait and stream
// operations allow three active requests each - this client never runs two at once, and
// the watch loop costs about one request per minute.
//
// The wait request must be given an HTTP timeout longer than its 60-second hold, or the
// client gives up on a request the server is still serving correctly.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using TechDiscInput;

namespace TechDiscReader
{
    public sealed class ApiResult
    {
        public int Status;
        public string Body;
        public double RetryAfterSec;
        public string Error;

        public bool Ok => Status >= 200 && Status < 300;
        public bool NoContent => Status == 204;

        public Dictionary<string, object> Json() => MiniJson.ParseObject(Body);

        public string ErrorMessage()
        {
            if (!string.IsNullOrEmpty(Error)) return Error;
            var j = Json();
            var e = j == null ? null : MiniJson.Text(j, "error");
            return e ?? $"HTTP {Status}";
        }
    }

    public sealed class TechDiscClient : IDisposable
    {
        public const string DefaultBaseUrl = "https://api.techdisc.com";

        private readonly HttpClient _http;
        private readonly string _token;
        public string BaseUrl { get; }

        /// <param name="waitTimeoutSec">HTTP timeout; must exceed the API's 60 s wait.</param>
        public TechDiscClient(string baseUrl, string token, int waitTimeoutSec = 95)
        {
            BaseUrl = string.IsNullOrWhiteSpace(baseUrl) ? DefaultBaseUrl : baseUrl.TrimEnd('/');
            _token = token ?? "";
            var handler = new HttpClientHandler
            {
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,
            };
            _http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(waitTimeoutSec) };
            _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        }

        public bool HasToken => !string.IsNullOrWhiteSpace(_token);

        public Task<ApiResult> GetTimeAsync(CancellationToken ct = default) =>
            GetAsync("/v2/time", ct);

        public Task<ApiResult> GetDiscsAsync(CancellationToken ct = default) =>
            GetAsync("/v2/discs", ct);

        public Task<ApiResult> GetLatestAsync(CancellationToken ct = default) =>
            GetAsync("/v2/throws/latest", ct);

        public Task<ApiResult> GetThrowByIdAsync(string id, CancellationToken ct = default) =>
            GetAsync("/v2/throws/" + Uri.EscapeDataString(id ?? ""), ct);

        /// <summary>
        /// The long poll. Pass exactly one cursor kind: "after_time=&lt;digits&gt;" from
        /// GET /v2/time or from a consumed throw's throwTime, or "after_id=&lt;id&gt;".
        /// Sending both is a 400 - OpenAPI cannot express the mutual exclusion, so the
        /// client has to enforce it.
        /// </summary>
        public Task<ApiResult> WaitForThrowAsync(string cursor, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(cursor)) return GetAsync("/v2/throws/latest/wait", ct);
            if (cursor.Contains("after_time") && cursor.Contains("after_id"))
                throw new ArgumentException("a wait takes at most one cursor: after_time or after_id, never both");
            return GetAsync("/v2/throws/latest/wait?" + cursor, ct);
        }

        private async Task<ApiResult> GetAsync(string path, CancellationToken ct)
        {
            var r = new ApiResult();
            using (var req = new HttpRequestMessage(HttpMethod.Get, BaseUrl + path))
            {
                if (HasToken)
                    req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _token);
                try
                {
                    using (var resp = await _http.SendAsync(req, HttpCompletionOption.ResponseContentRead, ct))
                    {
                        r.Status = (int)resp.StatusCode;
                        r.Body = resp.Content == null ? "" : await resp.Content.ReadAsStringAsync(ct);
                        if (resp.Headers.TryGetValues("Retry-After", out var values))
                        {
                            var s = First(values);
                            if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var sec))
                                r.RetryAfterSec = sec;
                        }
                    }
                }
                catch (OperationCanceledException) when (!ct.IsCancellationRequested)
                {
                    r.Status = 0;
                    r.Error = "timed out (client timeout " + _http.Timeout.TotalSeconds + "s)";
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception e)
                {
                    r.Status = 0;
                    r.Error = "request failed: " + e.Message;
                }
            }
            return r;
        }

        private static string First(IEnumerable<string> values)
        {
            foreach (var v in values) return v;
            return null;
        }

        public void Dispose() => _http.Dispose();
    }
}
