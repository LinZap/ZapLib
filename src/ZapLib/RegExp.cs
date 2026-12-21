using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace ZapLib
{
    /// <summary>
    /// 正規表達式工具（內建 ReDoS 超時保護，預設逾時 2 秒）
    /// </summary>
    public class RegExp
    {
        /// <summary>預設正則比對超時時間（防止 ReDoS 攻擊）</summary>
        public static readonly TimeSpan DefaultMatchTimeout = TimeSpan.FromSeconds(2);

        private readonly Regex rgx;

        /// <summary>
        /// 建構子，初始化正規表達式物件（預設忽略大小寫並套用預設超時保護）
        /// </summary>
        /// <param name="pattern">正規表達式</param>
        public RegExp(string pattern)
            : this(pattern, RegexOptions.IgnoreCase, DefaultMatchTimeout)
        {
        }

        /// <summary>
        /// 建構子，初始化正規表達式物件（套用預設超時保護）
        /// </summary>
        /// <param name="pattern">正規表達式</param>
        /// <param name="options">正規表達式篩選選項</param>
        public RegExp(string pattern, RegexOptions options)
            : this(pattern, options, DefaultMatchTimeout)
        {
        }

        /// <summary>
        /// 建構子，初始化正規表達式物件並指定比對超時時間
        /// </summary>
        /// <param name="pattern">正規表達式</param>
        /// <param name="options">正規表達式篩選選項</param>
        /// <param name="matchTimeout">比對超時時間</param>
        public RegExp(string pattern, RegexOptions options, TimeSpan matchTimeout)
        {
            rgx = new Regex(pattern, options, matchTimeout);
        }

        /// <summary>
        /// 執行正規表達式匹配，將所有結果與群組組成陣列回傳
        /// </summary>
        /// <param name="input">欲匹配的字串</param>
        /// <returns>匹配後的結果</returns>
        public string[] Exec(string input)
        {
            if (input == null) return Array.Empty<string>();

            List<string> collector = new List<string>();
            MatchCollection matches = rgx.Matches(input);
            foreach (Match match in matches)
            {
                foreach (Group g in match.Groups)
                {
                    collector.Add(g.Value);
                }
            }
            return collector.ToArray();
        }
    }
}
