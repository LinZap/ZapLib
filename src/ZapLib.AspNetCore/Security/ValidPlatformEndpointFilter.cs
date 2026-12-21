using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using System.Threading.Tasks;

namespace ZapLib.Security
{
    /// <summary>
    /// ASP.NET Core Minimal API 專用的平台驗證端點過濾器（<see cref="IEndpointFilter"/>）
    /// </summary>
    public class ValidPlatformEndpointFilter : IEndpointFilter
    {
        /// <summary>
        /// 執行端點請求驗證，不通過時直接回傳 401 Unauthorized JSON
        /// </summary>
        public async ValueTask<object> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
        {
            ValidPlatformOptions options = context.HttpContext.RequestServices
                ?.GetService<IOptions<ValidPlatformOptions>>()?.Value;

            bool valid = await ValidPlatformAttribute.ValidateHttpRequestAsync(context.HttpContext.Request, options).ConfigureAwait(false);
            if (!valid)
            {
                string message = options?.UnauthorizedMessage ?? "Request is not valid, please check [ValidPlatform]";
                return Results.Json(new { error = message }, statusCode: StatusCodes.Status401Unauthorized);
            }

            return await next(context).ConfigureAwait(false);
        }
    }
}
