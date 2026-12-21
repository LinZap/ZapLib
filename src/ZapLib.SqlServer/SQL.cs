using Microsoft.Data.SqlClient;
using Newtonsoft.Json;
using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Dynamic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using ZapLib.Utility;

namespace ZapLib
{
    /// <summary>
    /// SQL Server 連線查詢輔助工具（底層採用 <c>Microsoft.Data.SqlClient</c>）。
    /// 支援同步與原生 <c>async/await</c> 操作、<see cref="IDisposable"/> / <see cref="IAsyncDisposable"/>、
    /// 交易、大量寫入（BulkCopy）、預存程序、背景不等待執行（NoWait）、AlwaysOn 讀寫分離與資料庫名稱取代。
    /// </summary>
    public class SQL : IDisposable, IAsyncDisposable
    {
        private static readonly ConcurrentDictionary<Type, Dictionary<string, PropertyInfo>> WritablePropertyCache =
            new ConcurrentDictionary<Type, Dictionary<string, PropertyInfo>>();

        /// <summary>是否已經與資料庫連線成功</summary>
        public bool IsConn { get; private set; }

        /// <summary>目前使用的資料庫交易物件（需先啟用 transaction）</summary>
        public SqlTransaction Tran { get; private set; }

        /// <summary>目前使用的資料庫命令物件</summary>
        public SqlCommand Cmd { get; private set; }

        /// <summary>資料庫連線與命令逾時秒數，預設 30 秒</summary>
        public int Timeout { get; set; } = 30;

        /// <summary>是否啟用 SSL/TLS 連線加密，預設 false（若連線字串已明確指定則以連線字串為初始值）</summary>
        public bool Encrypt { get; set; }

        /// <summary>資料庫工作負載類型，預設為 ReadWrite</summary>
        public string ApplicationIntent { get; set; } = "ReadWrite";

        /// <summary>資料庫是否在不同子網路上的可用性群組，預設 false</summary>
        public bool MultiSubnetFailover { get; set; }

        /// <summary>是否信任資料庫伺服器憑證，預設 false</summary>
        public bool TrustServerCertificate { get; set; }

        /// <summary>追蹤碼，同一個追蹤碼代表同一個 SQL 物件</summary>
        public string TraceCode { get; private set; }

        /// <summary>資料庫名稱取代規則</summary>
        public List<Tuple<string, string>> SQLDBReplaceRules { get; set; }

        /// <summary>
        /// 是否啟用 DB Always On 才有的 ApplicationIntent=ReadOnly 架構，預設為 false。
        /// 也可於 Config 中指定 EnableDBAlwaysOn 為 true。
        /// </summary>
        public bool EnableDBAlwaysOn { get; set; }

        /// <summary>
        /// 當啟用 <see cref="EnableDBAlwaysOn"/> 且 <see cref="SQLReadOnly"/> 為 true 時，
        /// 若查詢結果為 0 筆，是否自動改用 ReadWrite 重新查詢一次（避免複寫延遲），預設為 true。
        /// </summary>
        public bool EnableReadOnlyFallback { get; set; } = true;

        /// <summary>
        /// 必須設置 <see cref="EnableDBAlwaysOn"/> 為 true 時此設定才會生效（否則強制 ReadWrite）。
        /// 設為 true 時會將連線字串的 ApplicationIntent 設為 ReadOnly，預設為 false。
        /// </summary>
        public bool SQLReadOnly
        {
            get => string.Equals(ApplicationIntent, "ReadOnly", StringComparison.OrdinalIgnoreCase);
            set => ApplicationIntent = value ? "ReadOnly" : "ReadWrite";
        }

        private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(2);

        private string connString;
        private SqlConnection Conn;
        private readonly bool isTran;
        private MyLog log;
        private List<string> errormessage;
        private DbConnectionStringBuilder builder;

        /// <summary>
        /// 初始化 SQL 連線物件，將使用 Config 中的 DBHost / DBName / DBAct / DBPwd 連線資訊
        /// </summary>
        /// <param name="transaction">是否開啟 transaction</param>
        public SQL(bool transaction = false)
        {
            string dbName = Config.Get("DBName");
            string dbHost = Config.Get("DBHost");
            string dbAct = Config.Get("DBAct");
            string dbPwd = Config.Get("DBPwd");
            connString = BuildSafeCredentialConnectionString(dbHost, dbName, dbAct, dbPwd);
            isTran = transaction;
            GeneralProcessing();
        }

        /// <summary>
        /// 初始化 SQL 連線物件，將使用指定的連線資訊進行連線
        /// </summary>
        /// <param name="dbHost">資料庫位置</param>
        /// <param name="dbName">資料庫名稱</param>
        /// <param name="dbAct">連線帳號</param>
        /// <param name="dbPwd">連線密碼</param>
        /// <param name="transaction">是否開啟 transaction</param>
        public SQL(string dbHost, string dbName, string dbAct, string dbPwd, bool transaction = false)
        {
            connString = BuildSafeCredentialConnectionString(dbHost, dbName, dbAct, dbPwd);
            isTran = transaction;
            GeneralProcessing();
        }

        private static string BuildSafeCredentialConnectionString(string dbHost, string dbName, string dbAct, string dbPwd)
        {
            SqlConnectionStringBuilder csb = new SqlConnectionStringBuilder();
            if (!string.IsNullOrEmpty(dbHost)) csb.DataSource = dbHost;
            if (!string.IsNullOrEmpty(dbName)) csb.InitialCatalog = dbName;
            if (!string.IsNullOrEmpty(dbAct)) csb.UserID = dbAct;
            if (!string.IsNullOrEmpty(dbPwd)) csb.Password = dbPwd;
            return csb.ConnectionString;
        }

        /// <summary>
        /// 初始化 SQL 連線物件，嘗試從 Config 抓取指定名稱的連線字串，找不到則直接視為連線字串
        /// </summary>
        /// <param name="connectionString">指定的連線字串名稱或完整連線字串</param>
        /// <param name="transaction">是否開啟 transaction</param>
        public SQL(string connectionString, bool transaction = false)
        {
            connString = Config.GetConnectionString(connectionString) ?? connectionString ?? string.Empty;
            isTran = transaction;
            GeneralProcessing();
        }

        private void GeneralProcessing()
        {
            log = new MyLog { SilentMode = Config.Get("SilentMode") };
            errormessage = new List<string>();
            TraceCode = Guid.NewGuid().ToString();
            BuildSQLDBReplaceRules();

            string enableAlwaysOn = Config.Get("EnableDBAlwaysOn");
            EnableDBAlwaysOn = !string.IsNullOrWhiteSpace(enableAlwaysOn)
                               && string.Equals(enableAlwaysOn, "true", StringComparison.OrdinalIgnoreCase);

            builder = new DbConnectionStringBuilder();
            if (!string.IsNullOrWhiteSpace(connString))
            {
                try
                {
                    builder.ConnectionString = connString;
                }
                catch (Exception e)
                {
                    errormessage.Add(e.ToString());
                }
            }

            if (TryGetBuilderValue("Connect Timeout", out object timeoutObj) ||
                TryGetBuilderValue("Connection Timeout", out timeoutObj))
            {
                if (int.TryParse(timeoutObj?.ToString(), out int connStrTimeout))
                {
                    Timeout = connStrTimeout;
                }
            }

            if (TryGetBuilderValue("Encrypt", out object encObj) && bool.TryParse(encObj?.ToString(), out bool encVal))
            {
                Encrypt = encVal;
            }

            if (TryGetBuilderValue("TrustServerCertificate", out object tscObj) && bool.TryParse(tscObj?.ToString(), out bool tscVal))
            {
                TrustServerCertificate = tscVal;
            }

            if (TryGetBuilderValue("MultiSubnetFailover", out object msfObj) && bool.TryParse(msfObj?.ToString(), out bool msfVal))
            {
                MultiSubnetFailover = msfVal;
            }

            if (TryGetBuilderValue("ApplicationIntent", out object aiObj) && !string.IsNullOrWhiteSpace(aiObj?.ToString()))
            {
                ApplicationIntent = aiObj.ToString();
            }
        }

        private bool TryGetBuilderValue(string key, out object value)
        {
            if (builder != null && builder.ContainsKey(key))
            {
                value = builder[key];
                return true;
            }
            value = null;
            return false;
        }

        /// <summary>取得所有資料庫的錯誤訊息</summary>
        public string GetErrorMessage() => string.Join("\n", errormessage);

        /// <summary>取得主要的資料庫連線物件</summary>
        public SqlConnection GetConnection() => Conn;

        /// <summary>
        /// 建構連線字串，套用目前的 Timeout、Encrypt、TrustServerCertificate、MultiSubnetFailover 與 AlwaysOn 設定
        /// </summary>
        /// <returns>重新補全過的連線字串</returns>
        public string BuildConnectionString()
        {
            builder["Connect Timeout"] = Timeout;
            builder["Encrypt"] = Encrypt;
            builder["TrustServerCertificate"] = TrustServerCertificate;
            builder["MultiSubnetFailover"] = MultiSubnetFailover;
            builder["ApplicationIntent"] = EnableDBAlwaysOn ? ApplicationIntent : "ReadWrite";
            return builder.ConnectionString;
        }

        /// <summary>
        /// 手動連線資料庫，可以使用 <see cref="IsConn"/> 確認是否連線成功
        /// </summary>
        public void Connect()
        {
            Close();
            connString = BuildConnectionString();
            LogExecTime lextime = new LogExecTime($"DB Connection time\r\nTraceCode: {TraceCode}");
            try
            {
                Conn = new SqlConnection(connString);
                Conn.Open();
                Cmd = new SqlCommand
                {
                    Connection = Conn,
                    CommandTimeout = Timeout
                };
                IsConn = true;

                if (isTran)
                {
                    Tran = Conn.BeginTransaction();
                    Cmd.Transaction = Tran;
                }
            }
            catch (Exception e)
            {
                log.Write(e.ToString());
                errormessage.Add(e.ToString());
                Close();
            }
            lextime.Log();
        }

        /// <summary>
        /// 非同步手動連線資料庫，可以使用 <see cref="IsConn"/> 確認是否連線成功
        /// </summary>
        /// <param name="cancellationToken">取消權杖</param>
        public async Task ConnectAsync(CancellationToken cancellationToken = default)
        {
            await CloseAsync().ConfigureAwait(false);
            connString = BuildConnectionString();
            LogExecTime lextime = new LogExecTime($"DB Connection time\r\nTraceCode: {TraceCode}");
            try
            {
                Conn = new SqlConnection(connString);
                await Conn.OpenAsync(cancellationToken).ConfigureAwait(false);
                Cmd = new SqlCommand
                {
                    Connection = Conn,
                    CommandTimeout = Timeout
                };
                IsConn = true;

                if (isTran)
                {
                    Tran = (SqlTransaction)await Conn.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
                    Cmd.Transaction = Tran;
                }
            }
            catch (Exception e)
            {
                log.Write(e.ToString());
                errormessage.Add(e.ToString());
                await CloseAsync().ConfigureAwait(false);
            }
            lextime.Log();
        }

        /// <summary>
        /// 手動執行查詢命令，需自行控制可能發生的錯誤與關閉 <see cref="SqlDataReader"/>
        /// </summary>
        /// <param name="sql">查詢語法</param>
        /// <param name="param">語法中的參數化資料（支援匿名物件、POCO 或 Dictionary）</param>
        /// <returns>返回 <see cref="SqlDataReader"/> 物件</returns>
        public SqlDataReader Query(string sql, object param = null)
        {
            LogExecTime lextime2 = new LogExecTime($"Exec sql: {sql}\r\nParam: {SafeSerialize(param)}\r\nTraceCode: {TraceCode}");
            PrepareCommand(Cmd, sql, param, CommandType.Text);
            SqlDataReader rd = Cmd.ExecuteReader();
            lextime2.Log();
            return rd;
        }

        /// <summary>
        /// 非同步手動執行查詢命令，需自行控制可能發生的錯誤與關閉 <see cref="SqlDataReader"/>
        /// </summary>
        /// <param name="sql">查詢語法</param>
        /// <param name="param">語法中的參數化資料</param>
        /// <param name="cancellationToken">取消權杖</param>
        /// <returns>返回 <see cref="SqlDataReader"/> 物件</returns>
        public async Task<SqlDataReader> QueryAsync(string sql, object param = null, CancellationToken cancellationToken = default)
        {
            LogExecTime lextime2 = new LogExecTime($"Exec sql: {sql}\r\nParam: {SafeSerialize(param)}\r\nTraceCode: {TraceCode}");
            PrepareCommand(Cmd, sql, param, CommandType.Text);
            SqlDataReader rd = await Cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            lextime2.Log();
            return rd;
        }

        /// <summary>
        /// 自動開啟連線並執行查詢語法，執行完畢後自動關閉連線
        /// </summary>
        /// <typeparam name="T">將返回資料綁定到指定類型</typeparam>
        /// <param name="sql">查詢語法</param>
        /// <param name="param">語法中的參數化資料</param>
        /// <param name="isfetchall">是否取出所有資料，預設為 true，否則只取出 1 筆</param>
        /// <returns>綁定查詢結果的資料模型陣列，失敗時回傳 null</returns>
        public T[] QuickQuery<T>(string sql, object param = null, bool isfetchall = true)
        {
            T[] data = null;
            Connect();
            if (IsConn)
            {
                try
                {
                    using (SqlDataReader stmt = Query(sql, param))
                    {
                        if (stmt != null)
                        {
                            data = fetch<T>(stmt, isfetchall);
                        }
                    }
                    if (isTran) Tran?.Commit();
                }
                catch (Exception e)
                {
                    RecordErrorAndRollback(sql, param, e);
                }
                finally
                {
                    Close();
                }

                if (EnableDBAlwaysOn && EnableReadOnlyFallback && SQLReadOnly && data != null && data.Length == 0)
                {
                    SQLReadOnly = false;
                    return QuickQuery<T>(sql, param, isfetchall);
                }
            }
            return data;
        }

        /// <summary>
        /// 非同步自動開啟連線並執行查詢語法，執行完畢後自動關閉連線
        /// </summary>
        /// <typeparam name="T">將返回資料綁定到指定類型</typeparam>
        /// <param name="sql">查詢語法</param>
        /// <param name="param">語法中的參數化資料</param>
        /// <param name="isfetchall">是否取出所有資料，預設為 true，否則只取出 1 筆</param>
        /// <param name="cancellationToken">取消權杖</param>
        /// <returns>綁定查詢結果的資料模型陣列，失敗時回傳 null</returns>
        public async Task<T[]> QuickQueryAsync<T>(string sql, object param = null, bool isfetchall = true, CancellationToken cancellationToken = default)
        {
            T[] data = null;
            await ConnectAsync(cancellationToken).ConfigureAwait(false);
            if (IsConn)
            {
                try
                {
                    using (SqlDataReader stmt = await QueryAsync(sql, param, cancellationToken).ConfigureAwait(false))
                    {
                        if (stmt != null)
                        {
                            data = await fetchAsync<T>(stmt, isfetchall, cancellationToken).ConfigureAwait(false);
                        }
                    }
                    if (isTran && Tran != null) await Tran.CommitAsync(cancellationToken).ConfigureAwait(false);
                }
                catch (Exception e)
                {
                    await RecordErrorAndRollbackAsync(sql, param, e, cancellationToken).ConfigureAwait(false);
                }
                finally
                {
                    await CloseAsync().ConfigureAwait(false);
                }

                if (EnableDBAlwaysOn && EnableReadOnlyFallback && SQLReadOnly && data != null && data.Length == 0)
                {
                    SQLReadOnly = false;
                    return await QuickQueryAsync<T>(sql, param, isfetchall, cancellationToken).ConfigureAwait(false);
                }
            }
            return data;
        }

        /// <summary>
        /// 自動開啟連線並執行查詢語法，以動態物件陣列回傳結果，執行完畢後自動關閉連線
        /// </summary>
        /// <param name="sql">查詢語法</param>
        /// <param name="param">語法中的參數化資料</param>
        /// <param name="isfetchall">是否取出所有資料，預設為 true，否則只取出 1 筆</param>
        /// <returns>綁定查詢結果的動態資料陣列，失敗時回傳 null</returns>
        public dynamic[] QuickDynamicQuery(string sql, object param = null, bool isfetchall = true)
        {
            dynamic[] data = null;
            Connect();
            if (IsConn)
            {
                try
                {
                    using (SqlDataReader stmt = Query(sql, param))
                    {
                        if (stmt != null)
                        {
                            data = dynamicFetch(stmt, isfetchall);
                        }
                    }
                    if (isTran) Tran?.Commit();
                }
                catch (Exception e)
                {
                    RecordErrorAndRollback(sql, param, e);
                }
                finally
                {
                    Close();
                }

                if (EnableDBAlwaysOn && EnableReadOnlyFallback && SQLReadOnly && data != null && data.Length == 0)
                {
                    SQLReadOnly = false;
                    return QuickDynamicQuery(sql, param, isfetchall);
                }
            }
            return data;
        }

        /// <summary>
        /// 非同步自動開啟連線並執行查詢語法，以動態物件陣列回傳結果，執行完畢後自動關閉連線
        /// </summary>
        /// <param name="sql">查詢語法</param>
        /// <param name="param">語法中的參數化資料</param>
        /// <param name="isfetchall">是否取出所有資料，預設為 true，否則只取出 1 筆</param>
        /// <param name="cancellationToken">取消權杖</param>
        /// <returns>綁定查詢結果的動態資料陣列，失敗時回傳 null</returns>
        public async Task<dynamic[]> QuickDynamicQueryAsync(string sql, object param = null, bool isfetchall = true, CancellationToken cancellationToken = default)
        {
            dynamic[] data = null;
            await ConnectAsync(cancellationToken).ConfigureAwait(false);
            if (IsConn)
            {
                try
                {
                    using (SqlDataReader stmt = await QueryAsync(sql, param, cancellationToken).ConfigureAwait(false))
                    {
                        if (stmt != null)
                        {
                            data = await dynamicFetchAsync(stmt, isfetchall, cancellationToken).ConfigureAwait(false);
                        }
                    }
                    if (isTran && Tran != null) await Tran.CommitAsync(cancellationToken).ConfigureAwait(false);
                }
                catch (Exception e)
                {
                    await RecordErrorAndRollbackAsync(sql, param, e, cancellationToken).ConfigureAwait(false);
                }
                finally
                {
                    await CloseAsync().ConfigureAwait(false);
                }

                if (EnableDBAlwaysOn && EnableReadOnlyFallback && SQLReadOnly && data != null && data.Length == 0)
                {
                    SQLReadOnly = false;
                    return await QuickDynamicQueryAsync(sql, param, isfetchall, cancellationToken).ConfigureAwait(false);
                }
            }
            return data;
        }

        /// <summary>
        /// 自動開啟連線並執行無查詢結果集的 SQL（INSERT / UPDATE / DELETE），回傳受影響筆數；執行失敗時回傳 -1
        /// </summary>
        /// <param name="sql">SQL 指令</param>
        /// <param name="param">語法中的參數化資料</param>
        /// <returns>受影響資料筆數，失敗時回傳 -1</returns>
        public int QuickExecute(string sql, object param = null)
        {
            int affected = -1;
            Connect();
            if (IsConn)
            {
                LogExecTime lextime = new LogExecTime($"Exec sql: {sql}\r\nParam: {SafeSerialize(param)}\r\nTraceCode: {TraceCode}");
                try
                {
                    PrepareCommand(Cmd, sql, param, CommandType.Text);
                    affected = Cmd.ExecuteNonQuery();
                    if (isTran) Tran?.Commit();
                }
                catch (Exception e)
                {
                    RecordErrorAndRollback(sql, param, e);
                    affected = -1;
                }
                finally
                {
                    Close();
                    lextime.Log();
                }
            }
            return affected;
        }

        /// <summary>
        /// 非同步自動開啟連線並執行無查詢結果集的 SQL（INSERT / UPDATE / DELETE），回傳受影響筆數；執行失敗時回傳 -1
        /// </summary>
        /// <param name="sql">SQL 指令</param>
        /// <param name="param">語法中的參數化資料</param>
        /// <param name="cancellationToken">取消權杖</param>
        /// <returns>受影響資料筆數，失敗時回傳 -1</returns>
        public async Task<int> QuickExecuteAsync(string sql, object param = null, CancellationToken cancellationToken = default)
        {
            int affected = -1;
            await ConnectAsync(cancellationToken).ConfigureAwait(false);
            if (IsConn)
            {
                LogExecTime lextime = new LogExecTime($"Exec sql: {sql}\r\nParam: {SafeSerialize(param)}\r\nTraceCode: {TraceCode}");
                try
                {
                    PrepareCommand(Cmd, sql, param, CommandType.Text);
                    affected = await Cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
                    if (isTran && Tran != null) await Tran.CommitAsync(cancellationToken).ConfigureAwait(false);
                }
                catch (Exception e)
                {
                    await RecordErrorAndRollbackAsync(sql, param, e, cancellationToken).ConfigureAwait(false);
                    affected = -1;
                }
                finally
                {
                    await CloseAsync().ConfigureAwait(false);
                    lextime.Log();
                }
            }
            return affected;
        }

        /// <summary>
        /// 自動開啟連線並執行預存程序，執行完畢後自動關閉連線
        /// </summary>
        /// <typeparam name="T">將輸出參數綁定到指定類型</typeparam>
        /// <param name="sql">預存程序名稱</param>
        /// <param name="param">語法中的參數化資料</param>
        /// <returns>綁定預存程序輸出數值的資料模型</returns>
        public T QuickExec<T>(string sql, object param = null)
        {
            T obj = default;
            Connect();
            if (IsConn)
            {
                try
                {
                    obj = ExecInternal<T>(sql, param);
                    if (isTran) Tran?.Commit();
                }
                catch (Exception e)
                {
                    RecordErrorAndRollback(sql, param, e);
                }
                finally
                {
                    Close();
                }
            }
            return obj;
        }

        /// <summary>
        /// 非同步自動開啟連線並執行預存程序，執行完畢後自動關閉連線
        /// </summary>
        /// <typeparam name="T">將輸出參數綁定到指定類型</typeparam>
        /// <param name="sql">預存程序名稱</param>
        /// <param name="param">語法中的參數化資料</param>
        /// <param name="cancellationToken">取消權杖</param>
        /// <returns>綁定預存程序輸出數值的資料模型</returns>
        public async Task<T> QuickExecAsync<T>(string sql, object param = null, CancellationToken cancellationToken = default)
        {
            T obj = default;
            await ConnectAsync(cancellationToken).ConfigureAwait(false);
            if (IsConn)
            {
                try
                {
                    obj = await ExecInternalAsync<T>(sql, param, cancellationToken).ConfigureAwait(false);
                    if (isTran && Tran != null) await Tran.CommitAsync(cancellationToken).ConfigureAwait(false);
                }
                catch (Exception e)
                {
                    await RecordErrorAndRollbackAsync(sql, param, e, cancellationToken).ConfigureAwait(false);
                }
                finally
                {
                    await CloseAsync().ConfigureAwait(false);
                }
            }
            return obj;
        }

        /// <summary>
        /// 在背景執行一般 SQL 指令，呼叫後立即返回，不等待執行結果。
        /// 背景任務會建立獨立的連線、命令與交易物件，不會共用目前實例的 Conn / Cmd / Tran。
        /// </summary>
        /// <param name="sql">SQL 指令</param>
        /// <param name="param">語法中的參數化資料</param>
        public void QuickExecuteNoWait(string sql, object param = null)
        {
            RunNoWait("QuickExecuteNoWait", sql, param, CommandType.Text);
        }

        /// <summary>
        /// 在背景執行 Stored Procedure，呼叫後立即返回，不等待執行結果。
        /// 背景任務會建立獨立的連線、命令與交易物件，不會共用目前實例的 Conn / Cmd / Tran。
        /// </summary>
        /// <param name="spName">Stored Procedure 名稱</param>
        /// <param name="param">語法中的參數化資料</param>
        public void QuickExecNoWait(string spName, object param = null)
        {
            RunNoWait("QuickExecNoWait", spName, param, CommandType.StoredProcedure);
        }

        /// <summary>
        /// 自動開啟連線並執行大量資料寫入作業，執行完畢後自動關閉連線
        /// </summary>
        /// <param name="data">儲存大量資料的資料表物件</param>
        /// <param name="tableName">寫入的資料表名稱</param>
        /// <returns>是否寫入成功</returns>
        public bool QuickBulkCopy(DataTable data, string tableName)
        {
            if (data == null) return false;
            bool result = false;
            Connect();
            if (IsConn)
            {
                LogExecTime lextime2 = new LogExecTime($"Exec BulkCopy: {tableName}\r\nRows.Count: {data.Rows.Count}\r\nTraceCode: {TraceCode}");
                try
                {
                    using (SqlBulkCopy bcp = new SqlBulkCopy(Conn, SqlBulkCopyOptions.FireTriggers, isTran ? Tran : null))
                    {
                        bcp.BulkCopyTimeout = Timeout;
                        bcp.DestinationTableName = tableName;
                        foreach (DataColumn col in data.Columns)
                        {
                            bcp.ColumnMappings.Add(col.ColumnName, col.ColumnName);
                        }
                        bcp.WriteToServer(data);
                    }
                    if (isTran) Tran?.Commit();
                    result = true;
                }
                catch (Exception e)
                {
                    log.Write("SQL BCP Error: " + tableName);
                    errormessage.Add("SQL BCP Error: " + tableName);
                    errormessage.Add(e.ToString());
                    log.Write(e.ToString());
                    TryRollback(tableName, null);
                }
                finally
                {
                    Close();
                    lextime2.Log();
                }
            }
            return result;
        }

        /// <summary>
        /// 非同步自動開啟連線並執行大量資料寫入作業，執行完畢後自動關閉連線
        /// </summary>
        /// <param name="data">儲存大量資料的資料表物件</param>
        /// <param name="tableName">寫入的資料表名稱</param>
        /// <param name="cancellationToken">取消權杖</param>
        /// <returns>是否寫入成功</returns>
        public async Task<bool> QuickBulkCopyAsync(DataTable data, string tableName, CancellationToken cancellationToken = default)
        {
            if (data == null) return false;
            bool result = false;
            await ConnectAsync(cancellationToken).ConfigureAwait(false);
            if (IsConn)
            {
                LogExecTime lextime2 = new LogExecTime($"Exec BulkCopy: {tableName}\r\nRows.Count: {data.Rows.Count}\r\nTraceCode: {TraceCode}");
                try
                {
                    using (SqlBulkCopy bcp = new SqlBulkCopy(Conn, SqlBulkCopyOptions.FireTriggers, isTran ? Tran : null))
                    {
                        bcp.BulkCopyTimeout = Timeout;
                        bcp.DestinationTableName = tableName;
                        foreach (DataColumn col in data.Columns)
                        {
                            bcp.ColumnMappings.Add(col.ColumnName, col.ColumnName);
                        }
                        await bcp.WriteToServerAsync(data, cancellationToken).ConfigureAwait(false);
                    }
                    if (isTran && Tran != null) await Tran.CommitAsync(cancellationToken).ConfigureAwait(false);
                    result = true;
                }
                catch (Exception e)
                {
                    log.Write("SQL BCP Error: " + tableName);
                    errormessage.Add("SQL BCP Error: " + tableName);
                    errormessage.Add(e.ToString());
                    log.Write(e.ToString());
                    await TryRollbackAsync(tableName, null, cancellationToken).ConfigureAwait(false);
                }
                finally
                {
                    await CloseAsync().ConfigureAwait(false);
                    lextime2.Log();
                }
            }
            return result;
        }

        /// <summary>
        /// 手動執行取出查詢結果的資料，並綁定到指定的資料模型中
        /// </summary>
        /// <typeparam name="T">將資料綁定到指定類型</typeparam>
        /// <param name="r">資料讀取物件</param>
        /// <param name="fetchAll">是否取出所有資料，預設為 true，否則只取出 1 筆</param>
        /// <returns>綁定資料的模型陣列</returns>
        public T[] fetch<T>(SqlDataReader r, bool fetchAll = true)
        {
            if (r == null) return null;
            List<T> data = new List<T>();
            Dictionary<string, PropertyInfo> propMap = GetWritableProperties(typeof(T));
            LogExecTime lxt = new LogExecTime($"SQL Collect Data (fetch<T>)\r\nTraceCode: {TraceCode}");

            while (r.Read())
            {
                data.Add(MaterializeRow<T>(r, propMap));
                if (!fetchAll) break;
            }

            T[] resarray = data.ToArray();
            lxt.Log();
            return resarray;
        }

        /// <summary>
        /// 非同步手動取出查詢結果並綁定到指定資料模型中
        /// </summary>
        public async Task<T[]> fetchAsync<T>(SqlDataReader r, bool fetchAll = true, CancellationToken cancellationToken = default)
        {
            if (r == null) return null;
            List<T> data = new List<T>();
            Dictionary<string, PropertyInfo> propMap = GetWritableProperties(typeof(T));
            LogExecTime lxt = new LogExecTime($"SQL Collect Data (fetchAsync<T>)\r\nTraceCode: {TraceCode}");

            while (await r.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                data.Add(MaterializeRow<T>(r, propMap));
                if (!fetchAll) break;
            }

            T[] resarray = data.ToArray();
            lxt.Log();
            return resarray;
        }

        /// <summary>
        /// 手動執行取出查詢結果的資料，並綁定到動態資料中
        /// </summary>
        /// <param name="r">資料讀取物件</param>
        /// <param name="fetchAll">是否取出所有資料，預設為 true，否則只取出 1 筆</param>
        /// <returns>綁定資料的動態資料陣列</returns>
        public dynamic[] dynamicFetch(SqlDataReader r, bool fetchAll = true)
        {
            if (r == null) return null;
            List<dynamic> data = new List<dynamic>();
            LogExecTime lxt = new LogExecTime($"SQL Collect Data (dynamicFetch)\r\nTraceCode: {TraceCode}");

            while (r.Read())
            {
                data.Add(MaterializeDynamicRow(r));
                if (!fetchAll) break;
            }

            dynamic[] resdata = data.ToArray();
            lxt.Log();
            return resdata;
        }

        /// <summary>
        /// 非同步手動取出查詢結果並綁定到動態資料中
        /// </summary>
        public async Task<dynamic[]> dynamicFetchAsync(SqlDataReader r, bool fetchAll = true, CancellationToken cancellationToken = default)
        {
            if (r == null) return null;
            List<dynamic> data = new List<dynamic>();
            LogExecTime lxt = new LogExecTime($"SQL Collect Data (dynamicFetchAsync)\r\nTraceCode: {TraceCode}");

            while (await r.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                data.Add(MaterializeDynamicRow(r));
                if (!fetchAll) break;
            }

            dynamic[] resdata = data.ToArray();
            lxt.Log();
            return resdata;
        }

        /// <summary>
        /// 手動關閉並釋放資料庫連線、命令與交易物件
        /// </summary>
        public void Close()
        {
            IsConn = false;
            try { Cmd?.Dispose(); } catch { }
            try { Tran?.Dispose(); } catch { }
            try
            {
                if (Conn != null)
                {
                    if (Conn.State != ConnectionState.Closed) Conn.Close();
                    Conn.Dispose();
                }
            }
            catch { }

            Cmd = null;
            Tran = null;
            Conn = null;
        }

        /// <summary>
        /// 非同步關閉並釋放資料庫連線、命令與交易物件
        /// </summary>
        public async ValueTask CloseAsync()
        {
            IsConn = false;
            if (Cmd != null)
            {
                try { await Cmd.DisposeAsync().ConfigureAwait(false); } catch { }
                Cmd = null;
            }
            if (Tran != null)
            {
                try { await Tran.DisposeAsync().ConfigureAwait(false); } catch { }
                Tran = null;
            }
            if (Conn != null)
            {
                try
                {
                    if (Conn.State != ConnectionState.Closed)
                        await Conn.CloseAsync().ConfigureAwait(false);
                    await Conn.DisposeAsync().ConfigureAwait(false);
                }
                catch { }
                Conn = null;
            }
        }

        /// <summary>釋放資料庫資源</summary>
        public void Dispose()
        {
            Close();
            GC.SuppressFinalize(this);
        }

        /// <summary>非同步釋放資料庫資源</summary>
        public async ValueTask DisposeAsync()
        {
            await CloseAsync().ConfigureAwait(false);
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// 若 Config 中啟用 SQLDBReplace，會依取代規則在 SQL 執行前替換目標資料庫名稱（支援 xxx.dbo、[xxx].[dbo]、[xxx].dbo、xxx.[dbo]）。
        /// </summary>
        /// <param name="sql">原始 SQL 語法</param>
        /// <returns>取代後的 SQL 語法</returns>
        public string SQLDBReplace(string sql) => ApplySQLDBReplace(sql, SQLDBReplaceRules);

        private void PrepareCommand(SqlCommand cmd, string sql, object param, CommandType commandType)
        {
            sql = SQLDBReplace(sql);
            cmd.CommandText = sql;
            cmd.CommandType = commandType;
            cmd.CommandTimeout = Timeout;
            cmd.Parameters.Clear();
            SetParaInput(cmd, param);
        }

        private T ExecInternal<T>(string sql, object param)
        {
            LogExecTime lextime2 = new LogExecTime($"Exec sql: {sql}\r\nParam: {SafeSerialize(param)}\r\nTraceCode: {TraceCode}");
            PrepareCommand(Cmd, sql, param, CommandType.StoredProcedure);
            Dictionary<string, SqlParameter> tmpOutputParams = SetParaOutput<T>(Cmd);
            Cmd.ExecuteNonQuery();
            lextime2.Log();
            return GetParaOutput<T>(tmpOutputParams);
        }

        private async Task<T> ExecInternalAsync<T>(string sql, object param, CancellationToken cancellationToken)
        {
            LogExecTime lextime2 = new LogExecTime($"Exec sql: {sql}\r\nParam: {SafeSerialize(param)}\r\nTraceCode: {TraceCode}");
            PrepareCommand(Cmd, sql, param, CommandType.StoredProcedure);
            Dictionary<string, SqlParameter> tmpOutputParams = SetParaOutput<T>(Cmd);
            await Cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            lextime2.Log();
            return GetParaOutput<T>(tmpOutputParams);
        }

        private void RunNoWait(string methodName, string commandText, object param, CommandType commandType)
        {
            string traceCode = TraceCode;
            int timeout = Timeout;
            bool transaction = isTran;
            List<Tuple<string, string>> sqlDBReplaceRules = SQLDBReplaceRules == null ? null : new List<Tuple<string, string>>(SQLDBReplaceRules);

            try
            {
                string backgroundConnectionString = BuildConnectionString();
                _ = Task.Run(() => ExecuteNoWait(methodName, commandText, param, commandType, backgroundConnectionString, timeout, transaction, traceCode, sqlDBReplaceRules));
            }
            catch (Exception e)
            {
                WriteNoWaitError(methodName, commandText, param, traceCode, e);
            }
        }

        private static void ExecuteNoWait(string methodName, string commandText, object param, CommandType commandType,
            string connectionString, int timeout, bool transaction, string traceCode, List<Tuple<string, string>> sqlDBReplaceRules)
        {
            string execText = ApplySQLDBReplace(commandText, sqlDBReplaceRules);
            LogExecTime lextime = new LogExecTime($"Exec sql NoWait ({methodName}): {commandText}\r\nParam: {SafeSerialize(param)}\r\nTraceCode: {traceCode}");

            try
            {
                using (SqlConnection conn = new SqlConnection(connectionString))
                using (SqlCommand cmd = conn.CreateCommand())
                {
                    conn.Open();
                    cmd.CommandText = execText;
                    cmd.CommandType = commandType;
                    cmd.CommandTimeout = timeout;

                    SqlTransaction tran = null;
                    try
                    {
                        if (transaction)
                        {
                            tran = conn.BeginTransaction();
                            cmd.Transaction = tran;
                        }

                        SetParaInput(cmd, param);
                        cmd.ExecuteNonQuery();
                        tran?.Commit();
                    }
                    catch
                    {
                        if (tran != null)
                        {
                            try { tran.Rollback(); }
                            catch (Exception rollbackException)
                            {
                                WriteNoWaitError(methodName + " Rollback", commandText, param, traceCode, rollbackException);
                            }
                        }
                        throw;
                    }
                    finally
                    {
                        tran?.Dispose();
                    }
                }
            }
            catch (Exception e)
            {
                WriteNoWaitError(methodName, commandText, param, traceCode, e);
            }
            finally
            {
                lextime.Log();
            }
        }

        private static void WriteNoWaitError(string methodName, string commandText, object param, string traceCode, Exception e)
        {
            MyLog noWaitLog = new MyLog { SilentMode = Config.Get("SilentMode") };
            noWaitLog.Write("SQL " + methodName + " Error: " + commandText +
                " para:" + SafeSerialize(param) +
                "\r\nTraceCode: " + traceCode +
                "\r\n" + e);
        }

        private void RecordErrorAndRollback(string sql, object param, Exception e)
        {
            string msg = "SQL Error:" + sql + " para:" + SafeSerialize(param);
            log.Write(msg);
            errormessage.Add(msg);
            errormessage.Add(e.ToString());
            log.Write(e.ToString());
            TryRollback(sql, param);
        }

        private async Task RecordErrorAndRollbackAsync(string sql, object param, Exception e, CancellationToken cancellationToken)
        {
            string msg = "SQL Error:" + sql + " para:" + SafeSerialize(param);
            log.Write(msg);
            errormessage.Add(msg);
            errormessage.Add(e.ToString());
            log.Write(e.ToString());
            await TryRollbackAsync(sql, param, cancellationToken).ConfigureAwait(false);
        }

        private void TryRollback(string sql, object param)
        {
            if (!isTran || Tran == null) return;
            try
            {
                Tran.Rollback();
            }
            catch (Exception x)
            {
                string msg = "SQL Error: Can not rollback, " + sql + " para:" + SafeSerialize(param);
                log.Write(msg);
                errormessage.Add(msg);
                errormessage.Add(x.ToString());
                log.Write(x.ToString());
            }
        }

        private async Task TryRollbackAsync(string sql, object param, CancellationToken cancellationToken)
        {
            if (!isTran || Tran == null) return;
            try
            {
                await Tran.RollbackAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (Exception x)
            {
                string msg = "SQL Error: Can not rollback, " + sql + " para:" + SafeSerialize(param);
                log.Write(msg);
                errormessage.Add(msg);
                errormessage.Add(x.ToString());
                log.Write(x.ToString());
            }
        }

        private static Dictionary<string, PropertyInfo> GetWritableProperties(Type type)
        {
            return WritablePropertyCache.GetOrAdd(type, t =>
            {
                Dictionary<string, PropertyInfo> map = new Dictionary<string, PropertyInfo>(StringComparer.OrdinalIgnoreCase);
                foreach (PropertyInfo prop in t.GetProperties(BindingFlags.Public | BindingFlags.Instance))
                {
                    if (prop.CanWrite && prop.GetIndexParameters().Length == 0 && !map.ContainsKey(prop.Name))
                    {
                        map[prop.Name] = prop;
                    }
                }
                return map;
            });
        }

        private static T MaterializeRow<T>(SqlDataReader r, Dictionary<string, PropertyInfo> propMap)
        {
            T obj = Activator.CreateInstance<T>();
            for (int i = 0; i < r.FieldCount; i++)
            {
                if (!propMap.TryGetValue(r.GetName(i), out PropertyInfo prop)) continue;
                object rawValue = r.GetValue(i);
                object value = Convert.IsDBNull(rawValue) ? null : rawValue;

                if (value == null)
                {
                    if (Cast.CanBeNull(prop.PropertyType))
                    {
                        prop.SetValue(obj, null, null);
                    }
                }
                else if (prop.PropertyType.IsInstanceOfType(value))
                {
                    prop.SetValue(obj, value, null);
                }
                else
                {
                    prop.SetValue(obj, Cast.To(value, prop.PropertyType), null);
                }
            }
            return obj;
        }

        private static dynamic MaterializeDynamicRow(SqlDataReader r)
        {
            IDictionary<string, object> dict = new ExpandoObject();
            for (int i = 0; i < r.FieldCount; i++)
            {
                object value = r.GetValue(i);
                dict[r.GetName(i)] = Convert.IsDBNull(value) ? null : value;
            }
            return dict;
        }

        internal static void SetParaInput(SqlCommand cmd, object param)
        {
            if (param == null) return;

            if (param is IDictionary dict)
            {
                foreach (DictionaryEntry entry in dict)
                {
                    string name = entry.Key?.ToString();
                    if (string.IsNullOrWhiteSpace(name)) continue;
                    BindSingleParameter(cmd, name, entry.Value ?? DBNull.Value, null);
                }
                return;
            }

            foreach (PropertyInfo prop in param.GetType().GetProperties())
            {
                if (prop.GetIndexParameters().Length > 0) continue;
                ISQLTypeAttribute customTypeAttr = Mirror.GetCustomAttributes<ISQLTypeAttribute>(prop).FirstOrDefault();
                object value = prop.GetValue(param, null) ?? DBNull.Value;
                BindSingleParameter(cmd, prop.Name, value, customTypeAttr);
            }
        }

        private static void BindSingleParameter(SqlCommand cmd, string name, object value, ISQLTypeAttribute customTypeAttr)
        {
            if (value is ISQLParam customParam)
            {
                customParam.CustomParamProcessing(cmd, name, customTypeAttr);
                return;
            }

            bool shouldBind = cmd.CommandType == CommandType.StoredProcedure ||
                              Regex.IsMatch(cmd.CommandText ?? string.Empty, $@"@{Regex.Escape(name)}(?![\w])", RegexOptions.IgnoreCase, RegexTimeout);

            if (!shouldBind) return;

            SqlParameter p = cmd.Parameters.AddWithValue($"@{name}", value);
            if (customTypeAttr != null)
            {
                p.SqlDbType = customTypeAttr.GetSQLType();
                if (customTypeAttr.Size != 0) p.Size = customTypeAttr.Size;
            }
        }

        private static Dictionary<string, SqlParameter> SetParaOutput<T>(SqlCommand cmd)
        {
            Dictionary<string, SqlParameter> tmpOutputParams = new Dictionary<string, SqlParameter>();
            foreach (PropertyInfo prop in typeof(T).GetProperties())
            {
                if (prop.GetIndexParameters().Length > 0) continue;
                object defaultVal = prop.PropertyType.IsValueType ? Activator.CreateInstance(prop.PropertyType) : null;
                SqlParameter param = cmd.Parameters.AddWithValue($"@{prop.Name}", defaultVal ?? DBNull.Value);
                param.Direction = ParameterDirection.Output;
                tmpOutputParams.Add(prop.Name, param);

                ISQLTypeAttribute customTypeAttr = Mirror.GetCustomAttributes<ISQLTypeAttribute>(prop).FirstOrDefault();
                if (customTypeAttr != null)
                {
                    param.SqlDbType = customTypeAttr.GetSQLType();
                    if (customTypeAttr.Size != 0) param.Size = customTypeAttr.Size;
                }
            }
            return tmpOutputParams;
        }

        private T GetParaOutput<T>(Dictionary<string, SqlParameter> tmpOutputParams)
        {
            T obj = Activator.CreateInstance<T>();
            if (tmpOutputParams == null) return obj;

            Dictionary<string, PropertyInfo> propMap = GetWritableProperties(typeof(T));
            foreach (KeyValuePair<string, SqlParameter> item in tmpOutputParams)
            {
                if (!propMap.TryGetValue(item.Key, out PropertyInfo prop)) continue;
                object value = item.Value.Value;
                if (value == null || Convert.IsDBNull(value)) value = null;

                try
                {
                    if (value == null)
                    {
                        if (Cast.CanBeNull(prop.PropertyType)) prop.SetValue(obj, null, null);
                    }
                    else if (prop.PropertyType.IsInstanceOfType(value))
                    {
                        prop.SetValue(obj, value, null);
                    }
                    else
                    {
                        prop.SetValue(obj, Cast.To(value, prop.PropertyType), null);
                    }
                }
                catch (Exception e)
                {
                    log.Write("can not convert type mapping to Model: " + e);
                    errormessage.Add("can not convert type mapping to Model: " + e);
                }
            }
            return obj;
        }

        private static string SafeSerialize(object param) => LogSanitizer.SerializeSafe(param);

        private static string ApplySQLDBReplace(string sql, List<Tuple<string, string>> rules)
        {
            if (rules == null || string.IsNullOrEmpty(sql)) return sql;
            string tmpsql = sql;
            foreach (Tuple<string, string> rule in rules)
            {
                (string pattern, string repto) = rule;
                tmpsql = Regex.Replace(tmpsql, pattern, repto, RegexOptions.IgnoreCase | RegexOptions.Multiline, RegexTimeout);
            }
            return tmpsql;
        }

        /// <summary>
        /// 從 Config 建立 SQL DB Replace Rules，同時相容扁平設定（<c>SQLDBReplace=true</c> + <c>SQLDBReplace:OldDb=NewDb</c>）
        /// 與現代 appsettings.json 階層設定（<c>SQLDBReplace:Enabled=true</c> + <c>SQLDBReplace:Rules:OldDb=NewDb</c> 或 <c>ZapLib:SQLDBReplace:...</c>）。
        /// </summary>
        private void BuildSQLDBReplaceRules()
        {
            bool enabled = string.Equals(Config.Get("SQLDBReplace"), "true", StringComparison.OrdinalIgnoreCase)
                           || string.Equals(Config.Get("SQLDBReplace:Enabled"), "true", StringComparison.OrdinalIgnoreCase);
            if (!enabled) return;

            Dictionary<string, string> configs = Config.GetAll();
            if (configs == null || configs.Count == 0) return;

            Dictionary<string, string> rulePairs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            foreach (KeyValuePair<string, string> kv in configs)
            {
                if (string.IsNullOrWhiteSpace(kv.Value)) continue;

                string key = kv.Key;
                string repfrom = ExtractDbReplaceKey(key);
                if (string.IsNullOrWhiteSpace(repfrom)) continue;

                rulePairs[repfrom] = kv.Value.Trim();
            }

            if (rulePairs.Count == 0) return;

            SQLDBReplaceRules = new List<Tuple<string, string>>();
            foreach (KeyValuePair<string, string> pair in rulePairs)
            {
                string pattern = $@"[\[\r\n ]+{Regex.Escape(pair.Key)} *\]*[\t\r\n ]*\.[\t\r\n ]*\[*dbo *\]*";
                string repto = $" {pair.Value}.dbo";
                SQLDBReplaceRules.Add(new Tuple<string, string>(pattern, repto));
            }
        }

        private static string ExtractDbReplaceKey(string fullKey)
        {
            string normalized = fullKey;
            if (normalized.StartsWith("ZapLib:", StringComparison.OrdinalIgnoreCase))
            {
                normalized = normalized.Substring("ZapLib:".Length);
            }

            if (!normalized.StartsWith("SQLDBReplace:", StringComparison.OrdinalIgnoreCase))
                return null;

            string rest = normalized.Substring("SQLDBReplace:".Length);
            if (string.Equals(rest, "Enabled", StringComparison.OrdinalIgnoreCase))
                return null;

            if (rest.StartsWith("Rules:", StringComparison.OrdinalIgnoreCase))
            {
                rest = rest.Substring("Rules:".Length);
            }

            return string.IsNullOrWhiteSpace(rest) ? null : rest;
        }
    }
}
