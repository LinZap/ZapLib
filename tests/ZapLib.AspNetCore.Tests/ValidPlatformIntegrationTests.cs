using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using ZapLib.Security;
using ZapLib.Utility;

namespace ZapLib.AspNetCore.Tests
{
    public class EchoPayload
    {
        public string Name { get; set; }
        public int Count { get; set; }
    }

    [ApiController]
    [Route("api/protected")]
    public class ProtectedTestController : ControllerBase
    {
        [HttpPost("echo")]
        [ValidPlatform]
        public IActionResult Echo([FromBody] EchoPayload payload)
        {
            return Ok(new { echoedName = payload?.Name, echoedCount = payload?.Count });
        }
    }

    [TestClass]
    public class ValidPlatformIntegrationTests
    {
        [TestInitialize]
        public void Setup()
        {
            Const.Reset();
            Config.Reset();
        }

        [TestCleanup]
        public void Cleanup()
        {
            Const.Reset();
            Config.Reset();
        }

        private static TestServer CreateServer(Dictionary<string, string> configValues, bool useMiddleware = false)
        {
            IConfiguration configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(configValues)
                .Build();

            IWebHostBuilder builder = new WebHostBuilder()
                .UseConfiguration(configuration)
                .ConfigureServices(services =>
                {
                    services.AddZapLib(configuration);
                    services.AddRouting();
                    services.AddControllers().AddApplicationPart(typeof(ProtectedTestController).Assembly);
                })
                .Configure(app =>
                {
                    app.UseRouting();
                    if (useMiddleware)
                    {
                        app.UseValidPlatform();
                    }
                    app.UseEndpoints(endpoints =>
                    {
                        endpoints.MapControllers();
                        endpoints.MapPost("/minimal/echo", (EchoPayload payload) =>
                            Results.Ok(new { echoedName = payload.Name, echoedCount = payload.Count }))
                            .RequireValidPlatform();
                        endpoints.MapPost("/mw/echo", (EchoPayload payload) =>
                            Results.Ok(new { echoedName = payload.Name, echoedCount = payload.Count }));
                    });
                });

            return new TestServer(builder);
        }

        [TestMethod]
        public async Task ControllerValidPlatformAcceptsSignedFetchRequestAndPreservesBodyForModelBinding()
        {
            const string sharedKey = "AspNetCore_S2S_SharedKey_2026!";
            using (TestServer server = CreateServer(new Dictionary<string, string>
            {
                { "ZapLib:PlatformKey", sharedKey },
                { "Drive:Prefix", "/drive" }
            }))
            using (HttpClient client = server.CreateClient())
            {
                // AddZapLib binds Config automatically
                Assert.AreEqual("/drive", Config.Get("Drive:Prefix"));
                Assert.AreEqual(sharedKey, Const.Key);

                using (Fetch fetch = new Fetch(client, "api/protected/echo"))
                {
                    fetch.ValidPlatform = true;
                    dynamic result = await fetch.PostAsync<dynamic>(new EchoPayload { Name = "ZapLibV3", Count = 42 });

                    Assert.AreEqual(200, fetch.StatusCode);
                    Assert.IsNotNull(result);
                    Assert.AreEqual("ZapLibV3", (string)result.echoedName);
                    Assert.AreEqual(42, (int)result.echoedCount);
                }
            }
        }

        [TestMethod]
        public async Task ControllerValidPlatformRejectsUnsignedAndTamperedRequestsWith401Json()
        {
            using (TestServer server = CreateServer(new Dictionary<string, string>
            {
                { "ZapLib:PlatformKey", "SecretKey_A" }
            }))
            using (HttpClient client = server.CreateClient())
            {
                // 1. Unsigned request -> 401
                HttpResponseMessage unsignedResp = await client.PostAsync(
                    "/api/protected/echo",
                    new StringContent(JsonConvert.SerializeObject(new EchoPayload { Name = "NoHeader", Count = 1 }), Encoding.UTF8, "application/json"));

                Assert.AreEqual(HttpStatusCode.Unauthorized, unsignedResp.StatusCode);
                string unsignedJson = await unsignedResp.Content.ReadAsStringAsync();
                StringAssert.Contains(unsignedJson, "Request is not valid, please check [ValidPlatform]");

                // 2. Signed with valid key, then body tampered -> 401
                string originalBody = JsonConvert.SerializeObject(new EchoPayload { Name = "Original", Count = 1 });
                Dictionary<string, string> headers = PlatformValidator.CreateHeaders(originalBody, "SecretKey_A");

                using (HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Post, "/api/protected/echo"))
                {
                    foreach (KeyValuePair<string, string> kv in headers) req.Headers.Add(kv.Key, kv.Value);
                    req.Content = new StringContent(JsonConvert.SerializeObject(new EchoPayload { Name = "Tampered", Count = 99 }), Encoding.UTF8, "application/json");

                    HttpResponseMessage tamperedResp = await client.SendAsync(req);
                    Assert.AreEqual(HttpStatusCode.Unauthorized, tamperedResp.StatusCode);
                }
            }
        }

        [TestMethod]
        public async Task MinimalApiEndpointFilterAndMiddlewareValidateAndSupportGodKey()
        {
            const string sharedKey = "Minimal_And_MW_Key!";
            const string godKey = "ConfiguredGodKey_123!";

            using (TestServer server = CreateServer(new Dictionary<string, string>
            {
                { "ZapLib:PlatformKey", sharedKey },
                { "ZapLib:PlatformGodKey", godKey }
            }, useMiddleware: true))
            using (HttpClient client = server.CreateClient())
            {
                // Minimal API with Fetch.ValidPlatform
                using (Fetch fetch = new Fetch(client, "minimal/echo"))
                {
                    fetch.ValidPlatform = true;
                    dynamic res = await fetch.PostAsync<dynamic>(new EchoPayload { Name = "Minimal", Count = 7 });
                    Assert.AreEqual(200, fetch.StatusCode);
                    Assert.AreEqual("Minimal", (string)res.echoedName);
                    Assert.AreEqual(7, (int)res.echoedCount);
                }

                // Middleware with GodKey bypass
                using (HttpRequestMessage mwReq = new HttpRequestMessage(HttpMethod.Post, "/mw/echo"))
                {
                    mwReq.Headers.Add(PlatformValidator.AuthorizationHeader, godKey);
                    mwReq.Content = new StringContent(JsonConvert.SerializeObject(new EchoPayload { Name = "GodBypass", Count = 1 }), Encoding.UTF8, "application/json");

                    HttpResponseMessage mwResp = await client.SendAsync(mwReq);
                    Assert.AreEqual(HttpStatusCode.OK, mwResp.StatusCode);
                    string body = await mwResp.Content.ReadAsStringAsync();
                    StringAssert.Contains(body, "GodBypass");
                }

                // Middleware rejects invalid token
                using (HttpRequestMessage badReq = new HttpRequestMessage(HttpMethod.Post, "/mw/echo"))
                {
                    badReq.Headers.Add(PlatformValidator.AuthorizationHeader, "wrong-god-key");
                    badReq.Content = new StringContent(JsonConvert.SerializeObject(new EchoPayload { Name = "Bad", Count = 0 }), Encoding.UTF8, "application/json");

                    HttpResponseMessage badResp = await client.SendAsync(badReq);
                    Assert.AreEqual(HttpStatusCode.Unauthorized, badResp.StatusCode);
                }
            }
        }

        [TestMethod]
        public async Task ValidPlatformRejectsOversizedBodyToPreventMemoryDoS()
        {
            const string key = "BodyLimitTestKey_2026!";
            IConfiguration configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string>())
                .Build();

            IWebHostBuilder builder = new WebHostBuilder()
                .UseConfiguration(configuration)
                .ConfigureServices(services =>
                {
                    services.AddZapLibPlatformAuth(opts =>
                    {
                        opts.Key = key;
                        opts.MaxBodySizeBytes = 64; // Tiny limit for unit test
                    });
                    services.AddRouting();
                    services.AddControllers().AddApplicationPart(typeof(ProtectedTestController).Assembly);
                })
                .Configure(app =>
                {
                    app.UseRouting();
                    app.UseEndpoints(endpoints => endpoints.MapControllers());
                });

            using (TestServer server = new TestServer(builder))
            using (HttpClient client = server.CreateClient())
            {
                string largeBody = JsonConvert.SerializeObject(new EchoPayload { Name = new string('A', 200), Count = 1 });
                Dictionary<string, string> headers = PlatformValidator.CreateHeaders(largeBody, key);

                using (HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Post, "/api/protected/echo"))
                {
                    foreach (KeyValuePair<string, string> kv in headers) req.Headers.Add(kv.Key, kv.Value);
                    req.Content = new StringContent(largeBody, Encoding.UTF8, "application/json");

                    HttpResponseMessage resp = await client.SendAsync(req);
                    Assert.AreEqual(HttpStatusCode.Unauthorized, resp.StatusCode);
                }
            }
        }

        [TestMethod]
        public void AttributeIsValidDirectCallWorks()
        {
            Const.Key = "DirectCallKey_2026";
            string content = "{\"hello\":\"world\"}";
            Dictionary<string, string> headers = PlatformValidator.CreateHeaders(content);

            ValidPlatformAttribute attr = new ValidPlatformAttribute();
            Assert.IsTrue(attr.IsValid(
                content,
                headers[PlatformValidator.IvHeader],
                headers[PlatformValidator.AuthorizationHeader],
                headers[PlatformValidator.SignatureHeader]));
        }
    }
}
