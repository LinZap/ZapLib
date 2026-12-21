using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System;
using ZapLib.Security;
using ZapLib.Utility;

namespace ZapLib
{
    /// <summary>
    /// ZapLib 與 ASP.NET Core DI / 管線整合的擴充方法
    /// </summary>
    public static class ZapLibAspNetCoreExtensions
    {
        /// <summary>
        /// 將應用程式的 <see cref="IConfiguration"/> 綁定至 <see cref="Config"/>，
        /// 並同時從設定區段 <c>ZapLib</c> 繫結 <see cref="ValidPlatformOptions"/>。
        /// </summary>
        /// <param name="services">DI 服務集合</param>
        /// <param name="configuration">應用程式設定物件</param>
        /// <returns><see cref="IServiceCollection"/></returns>
        public static IServiceCollection AddZapLib(this IServiceCollection services, IConfiguration configuration)
        {
            if (services == null) throw new ArgumentNullException(nameof(services));
            if (configuration == null) throw new ArgumentNullException(nameof(configuration));

            Config.UseConfiguration(configuration);
            services.AddZapLibPlatformAuth(options =>
            {
                options.Key = configuration["ZapLib:PlatformKey"] ?? configuration["PlatformKey"];
                options.GodKey = configuration["ZapLib:PlatformGodKey"] ?? configuration["PlatformGodKey"];
            });
            return services;
        }

        /// <summary>
        /// 註冊並設定 <see cref="ValidPlatformOptions"/>（搭配 <see cref="ValidPlatformAttribute"/>、<see cref="ValidPlatformMiddleware"/> 或 <see cref="ValidPlatformEndpointFilter"/>）
        /// </summary>
        /// <param name="services">DI 服務集合</param>
        /// <param name="configure">選項設定委派</param>
        /// <returns><see cref="IServiceCollection"/></returns>
        public static IServiceCollection AddZapLibPlatformAuth(this IServiceCollection services, Action<ValidPlatformOptions> configure = null)
        {
            if (services == null) throw new ArgumentNullException(nameof(services));
            if (configure != null)
            {
                services.Configure(configure);
            }
            else
            {
                services.AddOptions<ValidPlatformOptions>();
            }
            return services;
        }

        /// <summary>
        /// 將目前 <see cref="IApplicationBuilder"/> 內的 <see cref="IConfiguration"/> 綁定至 <see cref="Config"/>
        /// </summary>
        public static IApplicationBuilder UseZapLibConfiguration(this IApplicationBuilder app)
        {
            if (app == null) throw new ArgumentNullException(nameof(app));
            IConfiguration configuration = app.ApplicationServices.GetService<IConfiguration>();
            if (configuration != null)
            {
                Config.UseConfiguration(configuration);
            }
            return app;
        }

        /// <summary>
        /// 在 ASP.NET Core 管線中註冊 <see cref="ValidPlatformMiddleware"/>
        /// </summary>
        public static IApplicationBuilder UseValidPlatform(this IApplicationBuilder app)
        {
            if (app == null) throw new ArgumentNullException(nameof(app));
            return app.UseMiddleware<ValidPlatformMiddleware>();
        }

        /// <summary>
        /// 為 Minimal API 端點套用 <see cref="ValidPlatformEndpointFilter"/> 平台驗證
        /// </summary>
        public static RouteHandlerBuilder RequireValidPlatform(this RouteHandlerBuilder builder)
        {
            if (builder == null) throw new ArgumentNullException(nameof(builder));
            return builder.AddEndpointFilter<ValidPlatformEndpointFilter>();
        }
    }
}
