using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;

namespace ZapLib.Security
{
    /// <summary>
    /// ASP.NET Core 平台驗證過濾器標籤。加上該標籤的 Controller 或 Action 都會進行 S2S 平台簽章驗證，
    /// 驗證失敗將回傳 401 Unauthorized JSON，且不會進入 Action。
    /// 內部自動啟用 <c>Request.EnableBuffering()</c> 並重置 Body 串流位置，不影響後續 Model Binding。
    /// </summary>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
    public class ValidPlatformAttribute : Attribute, IAsyncAuthorizationFilter
    {
        /// <summary>
        /// ASP.NET Core 授權過濾管線入口
        /// </summary>
        /// <param name="context">授權過濾器上下文</param>
        public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));

            ValidPlatformOptions options = context.HttpContext.RequestServices
                ?.GetService<IOptions<ValidPlatformOptions>>()?.Value;

            bool valid = await ValidateHttpRequestAsync(context.HttpContext.Request, options).ConfigureAwait(false);
            if (valid) return;

            string message = options?.UnauthorizedMessage ?? "Request is not valid, please check [ValidPlatform]";
            context.Result = new JsonResult(new { error = message })
            {
                StatusCode = StatusCodes.Status401Unauthorized
            };
        }

        /// <summary>
        /// 驗證平台請求是否可被信任（已修正 v2 拼字 <c>IsVaild</c> → <c>IsValid</c>）
        /// </summary>
        /// <param name="content">HTTP Request Body 字串內容</param>
        /// <param name="iv">AES 初始化向量</param>
        /// <param name="authorization">加密授權碼</param>
        /// <param name="outerSignature">外層簽章</param>
        /// <param name="options">可選的驗證選項</param>
        /// <returns>是否通過驗證</returns>
        public bool IsValid(string content, string iv, string authorization, string outerSignature, ValidPlatformOptions options = null)
        {
            return PlatformValidator.IsValid(
                content,
                iv,
                authorization,
                outerSignature,
                options?.Key,
                options?.GodKey,
                options?.Encoding);
        }

        internal static async Task<bool> ValidateHttpRequestAsync(HttpRequest request, ValidPlatformOptions options)
        {
            if (request == null) return false;

            string outerSignature = request.Headers[PlatformValidator.SignatureHeader].ToString();
            string iv = request.Headers[PlatformValidator.IvHeader].ToString();
            string authorization = request.Headers[PlatformValidator.AuthorizationHeader].ToString();
            string content = await ReadRequestBodyAsync(request).ConfigureAwait(false);

            return PlatformValidator.IsValid(
                content,
                iv,
                authorization,
                outerSignature,
                options?.Key,
                options?.GodKey,
                options?.Encoding);
        }

        internal static async Task<string> ReadRequestBodyAsync(HttpRequest request)
        {
            if (request.Body == null) return string.Empty;

            request.EnableBuffering();
            if (request.Body.CanSeek)
            {
                request.Body.Position = 0;
            }

            string content;
            using (StreamReader reader = new StreamReader(request.Body, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, bufferSize: 1024, leaveOpen: true))
            {
                content = await reader.ReadToEndAsync().ConfigureAwait(false);
            }

            if (request.Body.CanSeek)
            {
                request.Body.Position = 0;
            }

            return content;
        }
    }
}
