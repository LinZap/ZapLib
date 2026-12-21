using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Net;
using System.Web;

namespace ZapLib.Utility
{
    /// <summary>
    /// 萬用的查詢字串輔助工具
    /// </summary>
    public static class QueryString
    {
        /// <summary>
        /// 反序列化查詢字串，依照 key value 指定到指定型態的物件中
        /// </summary>
        /// <typeparam name="T">指定物件類型</typeparam>
        /// <param name="qs">查詢字串</param>
        /// <returns>特定型態的物件</returns>
        public static T Objectify<T>(string qs)
        {
            NameValueCollection query = HttpUtility.ParseQueryString(qs ?? string.Empty);
            try
            {
                T obj = Activator.CreateInstance<T>();
                foreach (string key in query)
                {
                    if (key == null) continue;
                    Mirror.AssignValue(ref obj, key, query[key]);
                }
                return obj;
            }
            catch
            {
                return default;
            }
        }

        /// <summary>
        /// 序列化查詢字串，依照指定的物件成員名稱與數值組合成標準 URL 編碼的查詢字串
        /// </summary>
        /// <param name="data">指定的物件</param>
        /// <returns>查詢字串</returns>
        public static string Parse(object data)
        {
            if (data == null) return string.Empty;

            List<string> pairs = new List<string>();
            Mirror.EachMembers(data, (string key, string val) =>
            {
                if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(val)) return;
                pairs.Add($"{Uri.EscapeDataString(key)}={Uri.EscapeDataString(val)}");
            });

            return string.Join("&", pairs);
        }
    }
}
