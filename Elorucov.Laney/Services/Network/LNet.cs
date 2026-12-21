using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;

namespace Elorucov.Laney.Services.Network {

    public class LNet {
        static HttpClient _client;
        static HttpClient _nocookieclient;

        public static CookieContainer Cookies { get; private set; }

        public static event EventHandler<string> DebugLog;
        private static void Log(string text) {
            Debug.WriteLine($"LNet: {text}");
            DebugLog?.Invoke(null, text);
        }

        public static async Task<HttpResponseMessage> GetAsync(Uri uri,
            Dictionary<string, string> parameters = null,
            Dictionary<string, string> headers = null,
            CancellationTokenSource cts = null,
            bool dontSendCookies = false, bool throwExIfNonSuccessResponse = true) {
            return await InternalSendRequestAsync(uri, parameters, cts, headers, HttpMethod.Get, dontSendCookies, throwExIfNonSuccessResponse);
        }

        public static async Task<HttpResponseMessage> PostAsync(Uri uri,
            Dictionary<string, string> parameters = null,
            Dictionary<string, string> headers = null,
            CancellationTokenSource cts = null,
            bool dontSendCookies = false, bool throwExIfNonSuccessResponse = true) {
            return await InternalSendRequestAsync(uri, parameters, cts, headers, HttpMethod.Post, dontSendCookies, throwExIfNonSuccessResponse);
        }

        private static async Task<HttpResponseMessage> InternalSendRequestAsync(Uri uri, Dictionary<string, string> parameters, CancellationTokenSource cts, Dictionary<string, string> headers = null, HttpMethod httpMethod = null, bool dontSendCookies = false, bool throwExIfNonSuccessResponse = false) {
            if (httpMethod == null) httpMethod = HttpMethod.Get;

            Uri fixedUri = uri;
            string host = String.Empty;
            var handler = new HttpClientHandler() {
                AllowAutoRedirect = true,
                AutomaticDecompression = DecompressionMethods.Deflate | DecompressionMethods.GZip,
                MaxConnectionsPerServer = 99
            };

            if (!dontSendCookies) {
                if (Cookies == null) Cookies = new CookieContainer();
                string[] domains = new string[] { "https://vk.ru", "https://m.vk.ru", "https://oauth.vk.ru", "https://login.vk.ru" };

                Windows.Web.Http.Filters.HttpBaseProtocolFilter f = new Windows.Web.Http.Filters.HttpBaseProtocolFilter();
                foreach (string domain in domains) {
                    Uri domainUri = new Uri(domain);
                    Windows.Web.Http.HttpCookieCollection c = f.CookieManager.GetCookies(domainUri);
                    foreach (Windows.Web.Http.HttpCookie hc in c) {
                        // if (hc.Name != "remixsid" && hc.Name != "remixstlid" && hc.Name != "remixlang") continue;
                        Cookie cookie = new Cookie() {
                            Name = hc.Name,
                            Domain = hc.Domain,
                            Path = hc.Path,
                            Secure = hc.Secure,
                            HttpOnly = hc.HttpOnly,
                            Value = hc.Value
                        };
                        cookie.Expires = hc.Expires.Value.DateTime;
                        Cookies.Add(domainUri, cookie);
                    }
                }
                handler.CookieContainer = Cookies;
            }

            HttpRequestMessage hrm = new HttpRequestMessage(httpMethod, fixedUri);
            if (!string.IsNullOrEmpty(host)) hrm.Headers.Host = host;
            if (headers != null) foreach (var header in headers) {
                hrm.Headers.Add(header.Key, header.Value);
            }
            if (parameters != null) hrm.Content = new FormUrlEncodedContent(parameters);

            if (_client == null) _client = new HttpClient(handler, false) { Timeout = TimeSpan.FromSeconds(60) };
            if (dontSendCookies && _nocookieclient == null) _nocookieclient = new HttpClient(handler, false) { Timeout = TimeSpan.FromSeconds(60) };

            HttpClient cc = _client;
            if (dontSendCookies) _client = _nocookieclient;
            cc.DefaultRequestHeaders.CacheControl = new CacheControlHeaderValue { NoCache = true };

            if (cc.DefaultRequestHeaders.Contains("User-Agent")) cc.DefaultRequestHeaders.Remove("User-Agent");
            cc.DefaultRequestHeaders.Add("User-Agent", headers != null && headers.ContainsKey("User-Agent") ? headers["User-Agent"] : ApplicationInfo.UserAgent);

            Log($"Sending request to {fixedUri.AbsoluteUri}. User-Agent: \"{cc.DefaultRequestHeaders.UserAgent}\"");
            var stopwatch = Stopwatch.StartNew();
            var result = cts == null ? await cc.SendAsync(hrm, HttpCompletionOption.ResponseHeadersRead) : await cc.SendAsync(hrm, HttpCompletionOption.ResponseHeadersRead, cts.Token);
            if (throwExIfNonSuccessResponse) result.EnsureSuccessStatusCode();
            stopwatch.Stop();
            Log($"Response received. Code: {result.StatusCode}, request took {stopwatch.ElapsedMilliseconds} ms.");
            return result;
        }
    }
}