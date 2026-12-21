using Newtonsoft.Json;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;

namespace ZapLib.Utility
{
    /// <summary>
    /// 日誌安全序列化工具，於將參數物件寫入日誌前自動遮罩常見敏感欄位（密碼、金鑰、Token 等），避免敏感資料外洩（CWE-532）。
    /// </summary>
    public static class LogSanitizer
    {
        private static readonly string[] SensitiveKeyTokens =
        {
            "password",
            "passwd",
            "pwd",
            "secret",
            "token",
            "apikey",
            "api_key",
            "credential",
            "connectionstring",
            "connstr",
            "authorization",
            "privatekey",
            "private_key"
        };

        /// <summary>遮罩後的替代文字</summary>
        public const string MaskedValue = "***";

        /// <summary>
        /// 判斷欄位名稱是否屬於敏感資料名稱（不分大小寫）
        /// </summary>
        public static bool IsSensitiveKey(string key)
        {
            if (string.IsNullOrWhiteSpace(key)) return false;
            string normalized = key.Trim().ToLowerInvariant();
            foreach (string token in SensitiveKeyTokens)
            {
                if (normalized.Contains(token, StringComparison.Ordinal))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// 將物件安全序列化為 JSON 字串供日誌紀錄使用，並自動遮罩敏感欄位值
        /// </summary>
        public static string SerializeSafe(object param)
        {
            if (param == null) return "null";

            try
            {
                object sanitized = SanitizeObject(param, depth: 0);
                return JsonConvert.SerializeObject(sanitized);
            }
            catch (Exception e)
            {
                return "[Can not serialize param: " + e.GetType().Name + "]";
            }
        }

        private static object SanitizeObject(object value, int depth)
        {
            if (value == null || value == DBNull.Value) return null;
            if (depth >= 3) return value.ToString();

            Type type = value.GetType();
            if (type.IsPrimitive || value is string || value is decimal || value is DateTime || value is DateTimeOffset || value is Guid || type.IsEnum)
            {
                return value;
            }

            if (value is IDictionary dict)
            {
                Dictionary<string, object> result = new Dictionary<string, object>();
                foreach (DictionaryEntry entry in dict)
                {
                    string key = entry.Key?.ToString() ?? string.Empty;
                    result[key] = IsSensitiveKey(key) ? MaskedValue : SanitizeObject(entry.Value, depth + 1);
                }
                return result;
            }

            if (value is IEnumerable enumerable)
            {
                List<object> list = new List<object>();
                int count = 0;
                foreach (object item in enumerable)
                {
                    if (count >= 50)
                    {
                        list.Add("...(truncated)");
                        break;
                    }
                    list.Add(SanitizeObject(item, depth + 1));
                    count++;
                }
                return list;
            }

            Dictionary<string, object> map = new Dictionary<string, object>();
            foreach (PropertyInfo prop in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (!prop.CanRead || prop.GetIndexParameters().Length > 0) continue;
                if (IsSensitiveKey(prop.Name))
                {
                    map[prop.Name] = MaskedValue;
                    continue;
                }

                try
                {
                    map[prop.Name] = SanitizeObject(prop.GetValue(value, null), depth + 1);
                }
                catch
                {
                    map[prop.Name] = "[unreadable]";
                }
            }
            return map;
        }
    }
}
