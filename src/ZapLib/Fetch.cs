using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using ZapLib.Security;
using ZapLib.Utility;

namespace ZapLib
{
    /// <summary>
    /// HTTP 網路請求與接收回應工具。
    /// v3 預設共用具備連線池生命週期控管的 <see cref="SocketsHttpHandler"/> 避免 Socket 耗盡，
    /// 並提供完整的原生 <c>async/await</c> 方法以及注入外部 <see cref="HttpClient"/> 的建構子。
    /// </summary>
    public class Fetch : IDisposable
    {
        private static readonly SocketsHttpHandler SharedHandler = new SocketsHttpHandler
        {
            PooledConnectionLifetime = TimeSpan.FromMinutes(2),
            UseCookies = false
        };

        private readonly bool _ownsClient;
        private HttpClientHandler _customHandler;
        private CookieContainer _cookieContainer;
        private WebProxy _webProxy;
        private readonly MyLog _log;

        /// <summary>
        /// HTTP 連線主要物件
        /// </summary>
        public HttpClient Client { get; set; }

        /// <summary>
        /// 自訂 HTTP 連線控制器。僅於需要自訂憑證、Proxy 或底層 Handler 設定時存取；未存取時會自動使用共享連線池。
        /// </summary>
        public HttpClientHandler ClientHandler
        {
            get
            {
                EnsureCustomHandler();
                return _customHandler;
            }
            set
            {
                _customHandler = value;
                if (value != null && _ownsClient)
                {
                    SwitchToCustomHandlerClient(value);
                }
            }
        }

        /// <summary>HTTP 請求主要物件</summary>
        public HttpRequestMessage Request { get; set; }

        /// <summary>HTTP 回應主要物件</summary>
        public HttpResponseMessage Response { get; private set; }

        /// <summary>網址 URL</summary>
        public string Url
        {
            get
            {
                if (Request?.RequestUri != null)
                {
                    if (Request.RequestUri.IsAbsoluteUri) return Request.RequestUri.ToString();
                    if (Client?.BaseAddress != null) return new Uri(Client.BaseAddress, Request.RequestUri).ToString();
                    return Request.RequestUri.ToString();
                }
                return Client?.BaseAddress?.ToString();
            }
            set
            {
                if (value == null) return;
                try
                {
                    if (_ownsClient || Client.BaseAddress == null)
                    {
                        Client.BaseAddress = new Uri(value);
                    }
                    else
                    {
                        Request.RequestUri = new Uri(value, UriKind.RelativeOrAbsolute);
                    }
                }
                catch (Exception e)
                {
                    _log.Write("URL is invalid : " + value);
                    _log.Write(e.ToString());
                }
            }
        }

        /// <summary>查詢字串 HTTP Query String</summary>
        public object Qs
        {
            get
            {
                Uri effective = GetEffectiveUri();
                return effective?.Query;
            }
            set
            {
                if (value == null) return;
                string queryString = QueryString.Parse(value);
                if (string.IsNullOrEmpty(queryString)) return;

                Uri effective = GetEffectiveUri();
                if (effective != null && effective.IsAbsoluteUri)
                {
                    string updated = string.Format("{0}{1}{2}{3}?{4}",
                        effective.Scheme,
                        Uri.SchemeDelimiter,
                        effective.Authority,
                        effective.AbsolutePath,
                        queryString);

                    if (_ownsClient && Request.RequestUri == null)
                    {
                        Url = updated;
                    }
                    else
                    {
                        Request.RequestUri = new Uri(updated, UriKind.Absolute);
                    }
                }
                else if (Request.RequestUri != null)
                {
                    string raw = Request.RequestUri.ToString();
                    int qIdx = raw.IndexOf('?');
                    string basePart = qIdx >= 0 ? raw.Substring(0, qIdx) : raw;
                    Request.RequestUri = new Uri($"{basePart}?{queryString}", UriKind.RelativeOrAbsolute);
                }
            }
        }

        /// <summary>HTTP 標頭 Header</summary>
        public object Header
        {
            set
            {
                Mirror.EachMembers(value, (string key, string val) =>
                {
                    if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(val)) return;
                    switch (key.ToLowerInvariant())
                    {
                        case "content-type":
                            ContentType = val;
                            break;
                        default:
                            Request.Headers.Remove(key);
                            Request.Headers.TryAddWithoutValidation(key, val);
                            break;
                    }
                });
            }
            get => Request?.Headers;
        }

        /// <summary>HTTP Cookie</summary>
        public object Cookie
        {
            set
            {
                Uri effective = GetEffectiveUri();
                if (effective == null || !effective.IsAbsoluteUri) return;
                Mirror.EachMembers(value, (string key, string val) =>
                {
                    if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(val)) return;
                    _cookieContainer.Add(new Cookie(key, val) { Domain = effective.Host });
                });
            }
            get
            {
                Uri effective = GetEffectiveUri();
                return effective == null || !effective.IsAbsoluteUri ? null : _cookieContainer.GetCookies(effective);
            }
        }

        /// <summary>能夠接受的回應內容類型</summary>
        public string Accept
        {
            get => Request?.Headers.Accept?.ToString();
            set
            {
                if (Request != null && !string.IsNullOrWhiteSpace(value))
                    Request.Headers.Accept.TryParseAdd(value);
            }
        }

        /// <summary>請求體的多媒體類型，在非 GET 請求時，它將影響資料編碼格式</summary>
        public string ContentType { get; set; }

        /// <summary>是否加入平台驗證 Header 資料（需已設定 <see cref="Const.Key"/> 或 <c>ZapLib:PlatformKey</c>）</summary>
        public bool ValidPlatform { get; set; }

        /// <summary>HTTP 回應狀態碼，在送出請求之前一律為 0</summary>
        public int StatusCode => Response == null ? 0 : (int)Response.StatusCode;

        /// <summary>網路代理，預設為 null</summary>
        public string Proxy
        {
            set
            {
                _webProxy.Address = string.IsNullOrWhiteSpace(value) ? null : new Uri(value);
                _webProxy.BypassProxyOnLocal = !string.IsNullOrWhiteSpace(value);
            }
            get => _webProxy?.Address?.ToString();
        }

        /// <summary>發送請求的資料的編碼格式，預設為 UTF8</summary>
        public Encoding RequestEncoding { get; set; } = Encoding.UTF8;

        /// <summary>方法 <see cref="GetBinary"/> 讀取串流的緩衝區大小，預設 81920 bytes</summary>
        public int MaxDownloadSize { get; set; } = 81920;

        /// <summary>
        /// 建構子，初始化必要物件（預設共用連線池以避免 Socket 耗盡）
        /// </summary>
        /// <param name="uri">連線的 URL</param>
        public Fetch(string uri = null)
        {
            _ownsClient = true;
            _cookieContainer = new CookieContainer();
            _webProxy = new WebProxy();
            Client = new HttpClient(SharedHandler, disposeHandler: false);
            Request = new HttpRequestMessage();
            _log = new MyLog { SilentMode = Config.Get("SilentMode") };
            Url = uri;
        }

        /// <summary>
        /// 建構子，使用外部注入的 <see cref="HttpClient"/>（例如透過 <c>IHttpClientFactory</c> 建立）。
        /// 釋放此 <see cref="Fetch"/> 實例時不會釋放外部傳入的 <see cref="HttpClient"/>。
        /// </summary>
        /// <param name="client">外部管理的 HttpClient</param>
        /// <param name="uri">連線的 URL（若 client 未設 BaseAddress 時套用）</param>
        public Fetch(HttpClient client, string uri = null)
        {
            Client = client ?? throw new ArgumentNullException(nameof(client));
            _ownsClient = false;
            _cookieContainer = new CookieContainer();
            _webProxy = new WebProxy();
            Request = new HttpRequestMessage();
            _log = new MyLog { SilentMode = Config.Get("SilentMode") };
            if (!string.IsNullOrWhiteSpace(uri))
            {
                if (Client.BaseAddress == null)
                {
                    Url = uri;
                }
                else
                {
                    Request.RequestUri = new Uri(uri, UriKind.RelativeOrAbsolute);
                }
            }
        }

        #region Sync HTTP Methods

        /// <summary>發送 HTTP GET 請求，失敗時回傳 null</summary>
        public string Get(object qs = null) => GetAsync(qs).GetAwaiter().GetResult();

        /// <summary>發送 HTTP GET 請求並反序列化為 <typeparamref name="T"/>，失敗時回傳 default</summary>
        public T Get<T>(object qs = null) => GetAsync<T>(qs).GetAwaiter().GetResult();

        /// <summary>發送 HTTP GET 並以位元組陣列回傳，失敗時回傳 null</summary>
        public byte[] GetBinary(object qs = null) => GetBinaryAsync(qs).GetAwaiter().GetResult();

        /// <summary>發送 HTTP POST 請求，失敗時回傳 null</summary>
        public string Post(object data = null, object qs = null, object files = null) => PostAsync(data, qs, files).GetAwaiter().GetResult();

        /// <summary>發送 HTTP POST 請求並反序列化為 <typeparamref name="T"/>，失敗時回傳 default</summary>
        public T Post<T>(object data = null, object qs = null, object files = null) => PostAsync<T>(data, qs, files).GetAwaiter().GetResult();

        /// <summary>發送 HTTP DELETE 請求，失敗時回傳 null</summary>
        public string Delete(object data = null, object qs = null, object files = null) => DeleteAsync(data, qs, files).GetAwaiter().GetResult();

        /// <summary>發送 HTTP DELETE 請求並反序列化為 <typeparamref name="T"/>，失敗時回傳 default</summary>
        public T Delete<T>(object data = null, object qs = null, object files = null) => DeleteAsync<T>(data, qs, files).GetAwaiter().GetResult();

        /// <summary>發送 HTTP PUT 請求，失敗時回傳 null</summary>
        public string Put(object data = null, object qs = null, object files = null) => PutAsync(data, qs, files).GetAwaiter().GetResult();

        /// <summary>發送 HTTP PUT 請求並反序列化為 <typeparamref name="T"/>，失敗時回傳 default</summary>
        public T Put<T>(object data = null, object qs = null, object files = null) => PutAsync<T>(data, qs, files).GetAwaiter().GetResult();

        /// <summary>發送 HTTP PATCH 請求，失敗時回傳 null</summary>
        public string Patch(object data = null, object qs = null, object files = null) => PatchAsync(data, qs, files).GetAwaiter().GetResult();

        /// <summary>發送 HTTP PATCH 請求並反序列化為 <typeparamref name="T"/>，失敗時回傳 default</summary>
        public T Patch<T>(object data = null, object qs = null, object files = null) => PatchAsync<T>(data, qs, files).GetAwaiter().GetResult();

        /// <summary>手動送出請求（每個 Fetch 實例僅可發送一次）</summary>
        public bool Send() => SendAsync().GetAwaiter().GetResult();

        #endregion

        #region Async HTTP Methods

        /// <summary>非同步發送 HTTP GET 請求，失敗時回傳 null</summary>
        public async Task<string> GetAsync(object qs = null, CancellationToken cancellationToken = default)
        {
            Qs = qs;
            Request.Method = HttpMethod.Get;
            return await SendAsync(cancellationToken).ConfigureAwait(false)
                ? await Response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false)
                : null;
        }

        /// <summary>非同步發送 HTTP GET 請求並反序列化為 <typeparamref name="T"/>，失敗時回傳 default</summary>
        public async Task<T> GetAsync<T>(object qs = null, CancellationToken cancellationToken = default)
        {
            Qs = qs;
            Request.Method = HttpMethod.Get;
            Accept = "application/json";
            return await SendAsync(cancellationToken).ConfigureAwait(false)
                ? JsonConvert.DeserializeObject<T>(await Response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false))
                : default;
        }

        /// <summary>非同步發送 HTTP GET 並以位元組陣列回傳，失敗時回傳 null</summary>
        public async Task<byte[]> GetBinaryAsync(object qs = null, CancellationToken cancellationToken = default)
        {
            Qs = qs;
            Request.Method = HttpMethod.Get;
            if (await SendAsync(cancellationToken).ConfigureAwait(false))
            {
                try
                {
                    using (MemoryStream ms = new MemoryStream())
                    using (Stream stream = await Response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false))
                    {
                        int bufferSize = MaxDownloadSize > 0 ? MaxDownloadSize : 81920;
                        await stream.CopyToAsync(ms, bufferSize, cancellationToken).ConfigureAwait(false);
                        return ms.ToArray();
                    }
                }
                catch { }
            }
            return null;
        }

        /// <summary>非同步發送 HTTP POST 請求，失敗時回傳 null</summary>
        public async Task<string> PostAsync(object data = null, object qs = null, object files = null, CancellationToken cancellationToken = default)
        {
            Qs = qs;
            if (files != null) ContentType = "multipart/form-data";
            Request.Method = HttpMethod.Post;
            SetRequestContent(data, files);
            return await SendAsync(cancellationToken).ConfigureAwait(false)
                ? await Response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false)
                : null;
        }

        /// <summary>非同步發送 HTTP POST 請求並反序列化為 <typeparamref name="T"/>，失敗時回傳 default</summary>
        public async Task<T> PostAsync<T>(object data = null, object qs = null, object files = null, CancellationToken cancellationToken = default)
        {
            Qs = qs;
            Accept = "application/json";
            Request.Method = HttpMethod.Post;
            SetRequestContent(data, files);
            return await SendAsync(cancellationToken).ConfigureAwait(false)
                ? JsonConvert.DeserializeObject<T>(await Response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false))
                : default;
        }

        /// <summary>非同步發送 HTTP DELETE 請求，失敗時回傳 null</summary>
        public async Task<string> DeleteAsync(object data = null, object qs = null, object files = null, CancellationToken cancellationToken = default)
        {
            Qs = qs;
            Request.Method = HttpMethod.Delete;
            SetRequestContent(data, files);
            return await SendAsync(cancellationToken).ConfigureAwait(false)
                ? await Response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false)
                : null;
        }

        /// <summary>非同步發送 HTTP DELETE 請求並反序列化為 <typeparamref name="T"/>，失敗時回傳 default</summary>
        public async Task<T> DeleteAsync<T>(object data = null, object qs = null, object files = null, CancellationToken cancellationToken = default)
        {
            Qs = qs;
            Accept = "application/json";
            Request.Method = HttpMethod.Delete;
            SetRequestContent(data, files);
            return await SendAsync(cancellationToken).ConfigureAwait(false)
                ? JsonConvert.DeserializeObject<T>(await Response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false))
                : default;
        }

        /// <summary>非同步發送 HTTP PUT 請求，失敗時回傳 null</summary>
        public async Task<string> PutAsync(object data = null, object qs = null, object files = null, CancellationToken cancellationToken = default)
        {
            Qs = qs;
            Request.Method = HttpMethod.Put;
            SetRequestContent(data, files);
            return await SendAsync(cancellationToken).ConfigureAwait(false)
                ? await Response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false)
                : null;
        }

        /// <summary>非同步發送 HTTP PUT 請求並反序列化為 <typeparamref name="T"/>，失敗時回傳 default</summary>
        public async Task<T> PutAsync<T>(object data = null, object qs = null, object files = null, CancellationToken cancellationToken = default)
        {
            Qs = qs;
            Accept = "application/json";
            Request.Method = HttpMethod.Put;
            SetRequestContent(data, files);
            return await SendAsync(cancellationToken).ConfigureAwait(false)
                ? JsonConvert.DeserializeObject<T>(await Response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false))
                : default;
        }

        /// <summary>非同步發送 HTTP PATCH 請求，失敗時回傳 null</summary>
        public async Task<string> PatchAsync(object data = null, object qs = null, object files = null, CancellationToken cancellationToken = default)
        {
            Qs = qs;
            if (files != null) ContentType = "multipart/form-data";
            Request.Method = HttpMethod.Patch;
            SetRequestContent(data, files);
            return await SendAsync(cancellationToken).ConfigureAwait(false)
                ? await Response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false)
                : null;
        }

        /// <summary>非同步發送 HTTP PATCH 請求並反序列化為 <typeparamref name="T"/>，失敗時回傳 default</summary>
        public async Task<T> PatchAsync<T>(object data = null, object qs = null, object files = null, CancellationToken cancellationToken = default)
        {
            Qs = qs;
            Accept = "application/json";
            Request.Method = HttpMethod.Patch;
            SetRequestContent(data, files);
            return await SendAsync(cancellationToken).ConfigureAwait(false)
                ? JsonConvert.DeserializeObject<T>(await Response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false))
                : default;
        }

        /// <summary>
        /// 非同步手動送出請求（注意：每個 Fetch 實例只能發送一次請求）
        /// </summary>
        /// <param name="cancellationToken">取消權杖</param>
        /// <returns>是否收到 2xx 成功回應</returns>
        public async Task<bool> SendAsync(CancellationToken cancellationToken = default)
        {
            if (StatusCode != 0) throw new InvalidOperationException("Every Fetch instance can only send a request once.");

            if (ValidPlatform)
            {
                await ProcValidPlatformAsync(cancellationToken).ConfigureAwait(false);
            }

            if (_ownsClient && !string.IsNullOrWhiteSpace(Proxy))
            {
                EnsureCustomHandler();
                _customHandler.Proxy = _webProxy;
                _customHandler.UseProxy = true;
            }

            ApplyCookiesToRequest();

            try
            {
                Response = await Client.SendAsync(Request, cancellationToken).ConfigureAwait(false);
                if (!Response.IsSuccessStatusCode)
                {
                    _log.Write("Fail WebRequest URL: " + (Request.RequestUri?.ToString() ?? Url));
                    string errBody = await GetResponseAsync(cancellationToken).ConfigureAwait(false);
                    _log.Write($"Fail WebRequest Data: {errBody}");
                }
                return Response.IsSuccessStatusCode;
            }
            catch (Exception e)
            {
                _log.Write("Fail WebRequest URL: " + (Request.RequestUri?.ToString() ?? Url));
                _log.Write($"Fail WebRequest Data: {e}");
            }
            return false;
        }

        #endregion

        #region Response Helpers

        /// <summary>以純文字方式取得發送請求後的回應結果，尚未發送請求前為 null</summary>
        public string GetResponse() => GetResponseAsync().GetAwaiter().GetResult();

        /// <summary>非同步以純文字方式取得回應結果，尚未發送請求前為 null</summary>
        public Task<string> GetResponseAsync(CancellationToken cancellationToken = default) =>
            Response?.Content == null
                ? Task.FromResult<string>(null)
                : Response.Content.ReadAsStringAsync(cancellationToken);

        /// <summary>以 byte[] 方式取得發送請求後的回應結果，尚未發送請求前為 null</summary>
        public byte[] GetBinaryResponse() => GetBinaryResponseAsync().GetAwaiter().GetResult();

        /// <summary>非同步以 byte[] 方式取得回應結果，尚未發送請求前為 null</summary>
        public Task<byte[]> GetBinaryResponseAsync(CancellationToken cancellationToken = default) =>
            Response?.Content == null
                ? Task.FromResult<byte[]>(null)
                : Response.Content.ReadAsByteArrayAsync(cancellationToken);

        /// <summary>取得發送請求後的所有 HTTP Header 資料</summary>
        public HttpResponseHeaders GetResponseHeaders() => Response?.Headers;

        /// <summary>取得發送請求後指定 key 名稱的 HTTP Header 資料，找不到則回傳 null</summary>
        public string GetResponseHeader(string key)
        {
            if (Response != null && !string.IsNullOrWhiteSpace(key))
            {
                if (Response.Headers.TryGetValues(key, out IEnumerable<string> val))
                    return val.FirstOrDefault();
                if (Response.Content?.Headers != null && Response.Content.Headers.TryGetValues(key, out IEnumerable<string> contentVal))
                    return contentVal.FirstOrDefault();
            }
            return null;
        }

        /// <summary>取得指定 HTTP Header 並轉型為 <typeparamref name="T"/>，找不到或轉型失敗則回傳預設值</summary>
        public T GetResponseHeader<T>(string key, T defaultVal = default)
        {
            string val = GetResponseHeader(key);
            return val == null ? defaultVal : Cast.To(val, defaultVal);
        }

        #endregion

        #region Content Builders

        /// <summary>將資料編碼成 Multipart Form</summary>
        public MultipartFormDataContent BuildMultipartFormDataContent(object data = null, object files = null)
        {
            if (data == null && files == null) return null;
            MultipartFormDataContent form = new MultipartFormDataContent();
            if (data != null)
            {
                Mirror.EachMembers(data, (string key, string val) =>
                {
                    if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(val)) return;
                    form.Add(new StringContent(val), key);
                });
            }
            if (files != null)
            {
                Mirror.EachMembers(files, (string key, string val) =>
                {
                    if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(val)) return;
                    if (!File.Exists(val)) return;
                    form.Add(new StreamContent(File.OpenRead(val)), key, Path.GetFileName(val));
                });
            }
            return form;
        }

        /// <summary>將資料編碼成 Url Encoded Form</summary>
        public FormUrlEncodedContent BuildFormUrlEncodedContent(object data)
        {
            if (data == null) return null;
            List<KeyValuePair<string, string>> kvCollection = new List<KeyValuePair<string, string>>();
            Mirror.EachMembers(data, (string key, string val) =>
            {
                if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(val)) return;
                kvCollection.Add(new KeyValuePair<string, string>(key, val));
            });
            return new FormUrlEncodedContent(kvCollection);
        }

        /// <summary>將資料編碼成純文字格式</summary>
        public StringContent BuildStringContent(string data = null) =>
            data == null ? null : new StringContent(data, RequestEncoding, ContentType);

        /// <summary>設定 Request.Content 的資料</summary>
        public void SetRequestContent(object data = null, object files = null)
        {
            if (string.IsNullOrWhiteSpace(ContentType)) ContentType = "application/json";
            if (files != null) ContentType = "multipart/form-data";

            switch (ContentType)
            {
                case "application/x-www-form-urlencoded":
                    Request.Content = BuildFormUrlEncodedContent(data);
                    break;
                case "multipart/form-data":
                    Request.Content = BuildMultipartFormDataContent(data, files);
                    break;
                case "text/json":
                case "application/json":
                    Request.Content = BuildStringContent(JsonConvert.SerializeObject(data));
                    break;
                default:
                    Request.Content = BuildStringContent(Cast.To<string>(data));
                    break;
            }
        }

        #endregion

        private async Task ProcValidPlatformAsync(CancellationToken cancellationToken)
        {
            string content = Request.Content == null
                ? string.Empty
                : await Request.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            Dictionary<string, string> headers = PlatformValidator.CreateHeaders(content);
            Header = headers;
        }

        private Uri GetEffectiveUri()
        {
            if (Request?.RequestUri != null)
            {
                if (Request.RequestUri.IsAbsoluteUri) return Request.RequestUri;
                if (Client?.BaseAddress != null) return new Uri(Client.BaseAddress, Request.RequestUri);
                return Request.RequestUri;
            }
            return Client?.BaseAddress;
        }

        private void ApplyCookiesToRequest()
        {
            if (_customHandler != null) return;
            Uri targetUri = GetEffectiveUri();
            if (targetUri == null || !targetUri.IsAbsoluteUri) return;

            string cookieHeader = _cookieContainer.GetCookieHeader(targetUri);
            if (!string.IsNullOrWhiteSpace(cookieHeader))
            {
                Request.Headers.Remove("Cookie");
                Request.Headers.TryAddWithoutValidation("Cookie", cookieHeader);
            }
        }

        private void EnsureCustomHandler()
        {
            if (_customHandler != null) return;
            _customHandler = new HttpClientHandler
            {
                CookieContainer = _cookieContainer
            };
            if (_ownsClient)
            {
                SwitchToCustomHandlerClient(_customHandler);
            }
        }

        private void SwitchToCustomHandlerClient(HttpClientHandler handler)
        {
            HttpClient oldClient = Client;
            HttpClient newClient = new HttpClient(handler, disposeHandler: true);
            if (oldClient != null)
            {
                newClient.BaseAddress = oldClient.BaseAddress;
                newClient.Timeout = oldClient.Timeout;
                foreach (KeyValuePair<string, IEnumerable<string>> h in oldClient.DefaultRequestHeaders)
                {
                    newClient.DefaultRequestHeaders.TryAddWithoutValidation(h.Key, h.Value);
                }
                oldClient.Dispose();
            }
            Client = newClient;
        }

        /// <summary>
        /// 釋放 Fetch 所建立的資源（不會釋放共享連線池或外部注入的 HttpClient）
        /// </summary>
        public void Dispose()
        {
            Response?.Dispose();
            Request?.Dispose();
            if (_ownsClient)
            {
                Client?.Dispose();
            }
            GC.SuppressFinalize(this);
        }
    }
}
