using Microsoft.Data.SqlClient;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace ZapLib
{
    /// <summary>
    /// Expand SQL Script，將依據封裝的陣列把 SQL prepare statement 參數 <c>@var</c> 拆解成 <c>@var0, @var1, @var2, ...</c>
    /// </summary>
    public class ExpParam : ISQLParam
    {
        private readonly IEnumerable data;

        /// <summary>
        /// 建構子，接收要展開的集合或陣列
        /// </summary>
        /// <param name="data">集合或陣列資料</param>
        public ExpParam(IEnumerable data)
        {
            this.data = data;
        }

        /// <summary>
        /// 依據封裝的集合展開 SQL 參數並綁定到 <see cref="SqlCommand"/>
        /// </summary>
        /// <param name="cmd">資料庫指令物件</param>
        /// <param name="name">Param 的名稱</param>
        /// <param name="attr">使用者定義的要強制指定的 SQL 類型標籤</param>
        public void CustomParamProcessing(SqlCommand cmd, string name, ISQLTypeAttribute attr)
        {
            List<string> expandParamNames = new List<string>();
            int idx = 0;

            if (data != null)
            {
                foreach (object ele in data)
                {
                    string new_name = $"@{name}{idx}";
                    SqlParameter p = cmd.Parameters.AddWithValue(new_name, ele ?? DBNull.Value);
                    if (attr != null)
                    {
                        p.SqlDbType = attr.GetSQLType();
                        if (attr.Size != 0) p.Size = attr.Size;
                    }
                    expandParamNames.Add(new_name);
                    idx++;
                }
            }

            if (idx == 0)
            {
                SqlParameter p = cmd.Parameters.AddWithValue($"@{name}", DBNull.Value);
                if (attr != null)
                {
                    p.SqlDbType = attr.GetSQLType();
                    if (attr.Size != 0) p.Size = attr.Size;
                }
            }
            else
            {
                cmd.CommandText = ReplaceSql(cmd.CommandText, name, expandParamNames);
            }
        }

        /// <summary>
        /// 將包含指定參數名稱的 SQL 轉換成展開型態的 SQL
        /// </summary>
        /// <param name="sql">包含參數的 SQL</param>
        /// <param name="paramName">參數名稱</param>
        /// <param name="expandParamNames">需要展開的新參數，例如: [@name0, @name1, ...]</param>
        /// <returns>展開後的 SQL 語法</returns>
        public string ReplaceSql(string sql, string paramName, List<string> expandParamNames)
        {
            if (string.IsNullOrEmpty(sql) || string.IsNullOrEmpty(paramName) || expandParamNames == null || expandParamNames.Count == 0)
                return sql;

            return Regex.Replace(
                sql,
                @"\(\s*@" + Regex.Escape(paramName) + @"\s*\)",
                $"({string.Join(",", expandParamNames)}) ",
                RegexOptions.None,
                TimeSpan.FromSeconds(2));
        }
    }
}
