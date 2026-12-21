using Microsoft.Extensions.Configuration;
using System;
using System.Collections.Generic;

namespace ZapLib.Utility
{
    /// <summary>
    /// 取得應用程式設定的輔助工具。
    /// v3 起改接 <see cref="IConfiguration"/>，預設自動載入執行目錄下的 <c>appsettings.json</c>、環境對應設定檔與環境變數，
    /// 亦可透過 <see cref="UseConfiguration(IConfiguration)"/> 綁定 ASP.NET Core 或 Generic Host 的設定實例。
    /// </summary>
    public static class Config
    {
        private static readonly object SyncRoot = new object();
        private static IConfiguration _configuration;

        /// <summary>
        /// 取得目前使用的 <see cref="IConfiguration"/> 實例。若尚未綁定，將延遲建立預設設定來源。
        /// </summary>
        public static IConfiguration Configuration
        {
            get
            {
                if (_configuration == null)
                {
                    lock (SyncRoot)
                    {
                        if (_configuration == null)
                        {
                            _configuration = BuildDefaultConfiguration();
                        }
                    }
                }
                return _configuration;
            }
        }

        /// <summary>
        /// 綁定外部的 <see cref="IConfiguration"/> 實例（例如 ASP.NET Core 的 <c>builder.Configuration</c>）。
        /// </summary>
        /// <param name="configuration">外部設定物件</param>
        /// <exception cref="ArgumentNullException">當 <paramref name="configuration"/> 為 null 時拋出</exception>
        public static void UseConfiguration(IConfiguration configuration)
        {
            if (configuration == null) throw new ArgumentNullException(nameof(configuration));
            lock (SyncRoot)
            {
                _configuration = configuration;
            }
        }

        /// <summary>
        /// 以記憶體字典建立並綁定 <see cref="IConfiguration"/>，常用於單元測試或純程式碼設定情境。
        /// </summary>
        /// <param name="values">鍵值對字典（支援冒號階層，例如 <c>ConnectionStrings:Default</c>、<c>ZapLib:SilentMode</c>）</param>
        /// <returns>建立並綁定完成的 <see cref="IConfiguration"/></returns>
        public static IConfiguration UseInMemory(IDictionary<string, string> values)
        {
            IConfiguration config = new ConfigurationBuilder()
                .AddInMemoryCollection(values ?? new Dictionary<string, string>())
                .Build();
            UseConfiguration(config);
            return config;
        }

        /// <summary>
        /// 重置設定實例，下一次存取時會重新建立預設的 <see cref="IConfiguration"/>。
        /// </summary>
        public static void Reset()
        {
            lock (SyncRoot)
            {
                _configuration = null;
            }
        }

        /// <summary>
        /// 重新載入設定來源（當目前 <see cref="Configuration"/> 實作 <see cref="IConfigurationRoot"/> 時生效）。
        /// </summary>
        public static void Reload()
        {
            if (Configuration is IConfigurationRoot root)
            {
                root.Reload();
            }
        }

        /// <summary>
        /// 取得指定名稱的設定值；若頂層找不到且名稱不含 <c>ZapLib:</c> 前綴，會自動嘗試查詢 <c>ZapLib:{key}</c>。取不到時回傳 null。
        /// </summary>
        /// <param name="key">設定鍵值（支援冒號階層，例如 <c>Drive:Prefix</c>）</param>
        /// <returns>設定值，若不存在則為 null</returns>
        public static string Get(string key)
        {
            if (string.IsNullOrWhiteSpace(key)) return null;
            try
            {
                IConfiguration cfg = Configuration;
                string value = cfg[key];
                if (value != null) return value;

                if (!key.StartsWith("ZapLib:", StringComparison.OrdinalIgnoreCase))
                {
                    return cfg[$"ZapLib:{key}"];
                }
                return null;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// 取得指定名稱的設定值，若不存在則回傳預設值。
        /// </summary>
        /// <param name="key">設定鍵值</param>
        /// <param name="defaultValue">找不到時的預設值</param>
        /// <returns>設定值或預設值</returns>
        public static string Get(string key, string defaultValue)
        {
            return Get(key) ?? defaultValue;
        }

        /// <summary>
        /// 取得指定名稱的設定值並轉型為型別 <typeparamref name="T"/>，找不到或轉型失敗時回傳預設值。
        /// </summary>
        /// <typeparam name="T">目標型別</typeparam>
        /// <param name="key">設定鍵值</param>
        /// <param name="defaultValue">預設值</param>
        /// <returns>轉型後的設定值或預設值</returns>
        public static T Get<T>(string key, T defaultValue = default)
        {
            string raw = Get(key);
            if (raw == null) return defaultValue;
            return Cast.To(raw, defaultValue);
        }

        /// <summary>
        /// 取得指定區段 (<see cref="IConfigurationSection"/>)。
        /// </summary>
        /// <param name="key">區段名稱</param>
        /// <returns>對應的設定區段</returns>
        public static IConfigurationSection GetSection(string key)
        {
            return Configuration.GetSection(key ?? string.Empty);
        }

        /// <summary>
        /// 取得目前所有扁平化後的設定鍵值對（忽略無葉節點值的父區段）。
        /// </summary>
        /// <returns>包含所有設定鍵值的字典（不分大小寫）</returns>
        public static Dictionary<string, string> GetAll()
        {
            Dictionary<string, string> result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                foreach (KeyValuePair<string, string> kv in Configuration.AsEnumerable())
                {
                    if (kv.Value != null)
                    {
                        result[kv.Key] = kv.Value;
                    }
                }
            }
            catch
            {
                // 保持容錯風格，讀取失敗時回傳已收集結果
            }
            return result;
        }

        /// <summary>
        /// 取得 <c>ConnectionStrings</c> 區段中指定名稱的資料庫連線字串，取不到時回傳 null。
        /// </summary>
        /// <param name="name">連線字串名稱</param>
        /// <returns>連線字串，找不到時為 null</returns>
        public static string GetConnectionString(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            try
            {
                return Configuration.GetConnectionString(name);
            }
            catch
            {
                return null;
            }
        }

        private static IConfiguration BuildDefaultConfiguration()
        {
            string env = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT")
                         ?? Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");

            ConfigurationBuilder builder = new ConfigurationBuilder();
            builder.SetBasePath(AppContext.BaseDirectory);
            builder.AddJsonFile("appsettings.json", optional: true, reloadOnChange: true);

            if (!string.IsNullOrWhiteSpace(env))
            {
                builder.AddJsonFile($"appsettings.{env}.json", optional: true, reloadOnChange: true);
            }

            builder.AddEnvironmentVariables();
            return builder.Build();
        }
    }
}
