using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using ZapLib.Security;
using ZapLib.Utility;

namespace ZapLib.Tests
{
    [TestClass]
    public class FetchTests
    {
        private class StubHttpMessageHandler : HttpMessageHandler
        {
            private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _handler;
            public HttpRequestMessage LastRequest { get; private set; }
            public string LastRequestBody { get; private set; }

            public StubHttpMessageHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler)
            {
                _handler = handler;
            }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                LastRequest = request;
                LastRequestBody = request.Content == null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
                return await _handler(request, cancellationToken);
            }
        }

        private class EchoResponse
        {
            public string Method { get; set; }
            public string Query { get; set; }
            public string Body { get; set; }
        }

        [TestCleanup]
        public void Cleanup()
        {
            Const.Reset();
            Config.Reset();
        }

        [TestMethod]
        public async Task GetAsyncDeserializesJsonAndAppendsQueryString()
        {
            StubHttpMessageHandler handler = new StubHttpMessageHandler((req, ct) =>
            {
                EchoResponse payload = new EchoResponse
                {
                    Method = req.Method.Method,
                    Query = req.RequestUri.Query,
                    Body = ""
                };
                HttpResponseMessage resp = new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(JsonConvert.SerializeObject(payload), Encoding.UTF8, "application/json")
                };
                resp.Headers.Add("X-Custom-Count", "7");
                return Task.FromResult(resp);
            });

            using (HttpClient client = new HttpClient(handler))
            using (Fetch fetch = new Fetch(client, "https://example.local/api/items"))
            {
                EchoResponse res = await fetch.GetAsync<EchoResponse>(new { name = "ZapLib", page = 2 });
                Assert.IsNotNull(res);
                Assert.AreEqual("GET", res.Method);
                StringAssert.Contains(res.Query, "name=ZapLib");
                StringAssert.Contains(res.Query, "page=2");
                Assert.AreEqual(200, fetch.StatusCode);
                Assert.AreEqual(7, fetch.GetResponseHeader<int>("X-Custom-Count"));
            }
        }

        [TestMethod]
        public async Task PostAsyncWithValidPlatformAttachesValidSignatureHeaders()
        {
            Const.Key = "Fetch_Platform_Key_2026";
            StubHttpMessageHandler handler = new StubHttpMessageHandler(async (req, ct) =>
            {
                string body = req.Content == null ? "" : await req.Content.ReadAsStringAsync(ct);
                string sig = req.Headers.GetValues(PlatformValidator.SignatureHeader).FirstOrDefault();
                string iv = req.Headers.GetValues(PlatformValidator.IvHeader).FirstOrDefault();
                string auth = req.Headers.GetValues(PlatformValidator.AuthorizationHeader).FirstOrDefault();

                bool valid = PlatformValidator.IsValid(body, iv, auth, sig);
                return new HttpResponseMessage(valid ? HttpStatusCode.OK : HttpStatusCode.Unauthorized)
                {
                    Content = new StringContent(valid ? "{\"ok\":true}" : "{\"ok\":false}", Encoding.UTF8, "application/json")
                };
            });

            using (HttpClient client = new HttpClient(handler))
            using (Fetch fetch = new Fetch(client, "https://example.local/api/secure"))
            {
                fetch.ValidPlatform = true;
                dynamic res = await fetch.PostAsync<dynamic>(new { action = "ping", count = 3 });
                Assert.AreEqual(200, fetch.StatusCode);
                Assert.IsTrue((bool)res.ok);
            }
        }

        [TestMethod]
        public async Task PatchPutDeleteAndGetBinaryAsyncWorkProperly()
        {
            byte[] expectedBytes = { 1, 2, 3, 4, 250, 255 };
            StubHttpMessageHandler handler = new StubHttpMessageHandler((req, ct) =>
            {
                if (req.Method == HttpMethod.Get)
                {
                    return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new ByteArrayContent(expectedBytes)
                    });
                }
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(req.Method.Method, Encoding.UTF8, "text/plain")
                });
            });

            using (HttpClient client = new HttpClient(handler))
            {
                using (Fetch fBin = new Fetch(client, "https://example.local/file.bin"))
                {
                    byte[] bytes = await fBin.GetBinaryAsync();
                    CollectionAssert.AreEqual(expectedBytes, bytes);
                }

                using (Fetch fPatch = new Fetch(client, "https://example.local/item"))
                {
                    Assert.AreEqual("PATCH", await fPatch.PatchAsync(new { id = 1 }));
                }

                using (Fetch fPut = new Fetch(client, "https://example.local/item"))
                {
                    Assert.AreEqual("PUT", await fPut.PutAsync(new { id = 1 }));
                }

                using (Fetch fDel = new Fetch(client, "https://example.local/item"))
                {
                    Assert.AreEqual("DELETE", await fDel.DeleteAsync(new { id = 1 }));
                }
            }
        }

        [TestMethod]
        public async Task ExternalClientBaseAddressAndHeadersAreNotPollutedAcrossRequests()
        {
            StubHttpMessageHandler handler = new StubHttpMessageHandler((req, ct) =>
            {
                string hasHeader = req.Headers.Contains("X-Only-First") ? "yes" : "no";
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent($"{req.RequestUri.PathAndQuery}|{hasHeader}")
                });
            });

            using (HttpClient sharedClient = new HttpClient(handler) { BaseAddress = new Uri("https://example.local/") })
            {
                using (Fetch first = new Fetch(sharedClient, "api/one"))
                {
                    first.Header = new { X_Only_First = "ignored" };
                    first.Request.Headers.Add("X-Only-First", "1");
                    string r1 = await first.GetAsync(new { a = "1" });
                    Assert.AreEqual("/api/one?a=1|yes", r1);
                }

                using (Fetch second = new Fetch(sharedClient, "api/two"))
                {
                    string r2 = await second.GetAsync(new { b = "2" });
                    Assert.AreEqual("/api/two?b=2|no", r2);
                }

                Assert.AreEqual("https://example.local/", sharedClient.BaseAddress.ToString());
            }
        }

        [TestMethod]
        public async Task SendingTwiceThrowsAndUnsentAccessorsDoNotThrow()
        {
            StubHttpMessageHandler handler = new StubHttpMessageHandler((req, ct) =>
                Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("ok") }));

            using (HttpClient client = new HttpClient(handler))
            using (Fetch fetch = new Fetch(client, "https://example.local/once"))
            {
                Assert.IsNull(fetch.GetResponse());
                Assert.IsNull(fetch.GetBinaryResponse());
                Assert.AreEqual(0, fetch.StatusCode);

                Assert.IsTrue(await fetch.SendAsync());
                await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => fetch.SendAsync());
            }
        }
    }
}
