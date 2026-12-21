using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Newtonsoft.Json;
using System;
using System.Threading.Tasks;

namespace ZapLib.Security
{
    /// <summary>
    /// ASP.NET Core 平台驗證中介軟體，可套用於整個管線或透過 <c>MapWhen</c> 套用於特定 API 路徑
    /// </summary>
    public class ValidPlatformMiddleware
    {
        private readonly RequestDelegate _next;

        /// <summary>建構子</summary>
        /// <param name="next">下一個請求委派</param>
        public ValidPlatformMiddleware(RequestDelegate next)
        {
            _next = next ?? throw new ArgumentNullException(nameof(next));
        }

        /// <summary>執行請求驗證</summary>
        public async Task InvokeAsync(HttpContext context)
        {
            ValidPlatformOptions options = context.RequestServices
                ?.GetService<IOptions<ValidPlatformOptions>>()?.Value;
            bool valid = await ValidPlatformAttribute.ValidateHttpRequestAsync(context.Request, options).ConfigureAwait(false);
            if (!valid)
            {
                string message = options?.UnauthorizedMessage ?? "Request is not valid, please check [ValidPlatform]";
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                context.Response.ContentType = "application/json; charset=utf-8";
                string payload = JsonConvert.SerializeObject(new { error = message });
                await context.Response.WriteAsync(payload).ConfigureAwait(false);
                return;
            }

            await _next(context).ConfigureAwait(false);
        }
    }
}
