using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace ZapLib.Utility.SQLString
{
    /// <summary>
    /// SQL 中 Order By 語法白名單防注入處理工具
    /// </summary>
    public static class OrderBy
    {
        private static readonly Regex ColumnOrderRegex = new Regex(
            @"^\s*([a-zA-Z_]\w*(?:\.[a-zA-Z_]\w*)?)(?:\s+(\w+))?",
            RegexOptions.IgnoreCase | RegexOptions.Compiled,
            TimeSpan.FromSeconds(1));

        /// <summary>
        /// 從 WhiteList 建立的欄位白名單中，檢查排序的 SQL 語法是否合法且皆為指定的欄位；如果排序的 SQL 語法為空則回傳預設值
        /// </summary>
        /// <param name="sort_columns">排序 SQL 語法，例如：colA desc, colB asc, ...</param>
        /// <param name="def_val">預設排序 SQL 語法，預設為空字串</param>
        /// <returns>白名單過濾後的排序 SQL 語法</returns>
        public delegate string CheckSortColumn(string sort_columns, string def_val = "");

        /// <summary>
        /// 建立 SQL 排序語法檢查功能，回傳一個可重複呼叫且執行緒安全的 <see cref="CheckSortColumn"/> 委派方法，
        /// 清理並過濾出符合白名單規定的排序欄位
        /// </summary>
        /// <param name="whitelist">可供排序的欄位名稱白名單</param>
        /// <returns>清理 SQL 排序語法的方法 <see cref="CheckSortColumn"/></returns>
        public static CheckSortColumn WhiteList(params string[] whitelist)
        {
            if (whitelist == null || whitelist.Length < 1)
                return (string sort_columns, string def_val) => def_val;

            HashSet<string> allowedSet = new HashSet<string>(
                whitelist.Where(item => !string.IsNullOrWhiteSpace(item)).Select(item => item.Trim().ToLowerInvariant()),
                StringComparer.OrdinalIgnoreCase);

            return (string sort_columns, string def_val) =>
            {
                if (string.IsNullOrWhiteSpace(sort_columns)) return def_val;

                List<string> checkedColumnList = new List<string>();
                HashSet<string> usedColumns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                string[] columnArray = sort_columns.ToLowerInvariant().Split(',');

                foreach (string column in columnArray)
                {
                    Match match = ColumnOrderRegex.Match(column);
                    if (!match.Success) continue;

                    string columnName = match.Groups[1].Value;
                    string order = match.Groups[2].Value;

                    if (allowedSet.Contains(columnName) && usedColumns.Add(columnName))
                    {
                        string sortScript = columnName;
                        if (order == "desc" || order == "asc")
                        {
                            sortScript += " " + order;
                        }
                        checkedColumnList.Add(sortScript);
                    }
                }

                return string.Join(",", checkedColumnList);
            };
        }
    }
}
