using Newtonsoft.Json;
using Oracle.ManagedDataAccess.Client;
using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Dynamic;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using ZapLib.Utility;

namespace ZapLib
{
    /// <summary>
    /// Oracle 連線查詢輔助工具，使用方式比照 <c>SQL</c>。
    /// 底層採用 <c>Oracle.ManagedDataAccess.Core</c>（純託管、免安裝 Oracle Client、支援跨平台 .NET 8）。
    /// 支援自動將 <c>@param</c> 轉換為 <c>:param</c>、交易、同步與原生 <c>async/await</c> 以及 <see cref="IDisposable"/> / <see cref="IAsyncDisposable"/>。
    /// </summary>
    public class OracleSQL : IDisposable, IAsyncDisposable
    {
        private static readonly ConcurrentDictionary<Type, Dictionary<string, PropertyInfo>> WritablePropertyCache =
            new ConcurrentDictionary<Type, Dictionary<string, PropertyInfo>>();

        // 跳過單引號字串常值（含 '' 跳脫），僅替換 SQL 參數前綴 @name -> :name
        private static readonly Regex ParamConvertRegex =
            new Regex(@"('(?:''|[^'])*')|(?<![\w])@(\w+)", RegexOptions.Compiled);

        /// <summary>是否已經與資料庫連線成功</summary>
        public bool IsConn { get; private set; }

        /// <summary>目前使用的資料庫交易物件（需於建構子啟用 transaction）</summary>
        public OracleTransaction Tran { get; private set; }

        /// <summary>目前使用的資料庫命令物件</summary>
        public OracleCommand Cmd { get; private set; }

        /// <summary>資料庫連線與命令逾時秒數，預設 30 秒</summary>
        public int Timeout { get; set; } = 30;

        /// <summary>追蹤碼，同一個追蹤碼代表同一個 OracleSQL 物件</summary>
        public string TraceCode { get; private set; }

        private readonly string connString;
        private readonly bool isTran;
        private OracleConnection Conn;
        private MyLog log;
        private List<string> errormessage;

        /// <summary>
        /// 初始化 OracleSQL 連線物件，嘗試從 Config 抓取指定名稱的連線字串，找不到則直接視為連線字串
        /// </summary>
        /// <param name="connectionString">指定的連線字串名稱或完整連線字串</param>
        /// <param name="transaction">是否開啟 transaction，預設 false</param>
        public OracleSQL(string connectionString, bool transaction = false)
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

            if (!string.IsNullOrWhiteSpace(connString))
            {
                try
                {
                    DbConnectionStringBuilder builder = new DbConnectionStringBuilder
                    {
                        ConnectionString = connString
                    };
                    if (builder.ContainsKey("Connect Timeout") || builder.ContainsKey("Connection Timeout"))
                    {
                        object timeoutVal = builder.ContainsKey("Connect Timeout")
                            ? builder["Connect Timeout"]
                            : builder["Connection Timeout"];
                        if (int.TryParse(timeoutVal?.ToString(), out int connStrTimeout))
                        {
                            Timeout = connStrTimeout;
                        }
                    }
                }
                catch (Exception e)
                {
                    errormessage.Add(e.ToString());
                }
            }
        }

        /// <summary>取得所有資料庫的錯誤訊息</summary>
        public string GetErrorMessage() => string.Join("\n", errormessage);

        /// <summary>取得主要的資料庫連線物件</summary>
        public OracleConnection GetConnection() => Conn;

        /// <summary>
        /// 手動連線資料庫，可以使用 <see cref="IsConn"/> 確認是否連線成功
        /// </summary>
        public void Connect()
        {
            Close();
            LogExecTime lextime = new LogExecTime($"Oracle DB Connection time\r\nTraceCode: {TraceCode}");
            try
            {
                Conn = new OracleConnection(connString);
                Conn.Open();
                Cmd = new OracleCommand
                {
                    Connection = Conn,
                    CommandTimeout = Timeout,
                    BindByName = true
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
            LogExecTime lextime = new LogExecTime($"Oracle DB Connection time\r\nTraceCode: {TraceCode}");
            try
            {
                Conn = new OracleConnection(connString);
                await Conn.OpenAsync(cancellationToken).ConfigureAwait(false);
                Cmd = new OracleCommand
                {
                    Connection = Conn,
                    CommandTimeout = Timeout,
                    BindByName = true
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
                await CloseAsync().ConfigureAwait(false);
            }
            lextime.Log();
        }

        /// <summary>
        /// 手動執行查詢命令（參數可使用 <c>@name</c> 寫法，將自動轉為 Oracle 的 <c>:name</c>）
        /// </summary>
        public OracleDataReader Query(string sql, object param = null)
        {
            LogExecTime lextime2 = new LogExecTime($"Exec Oracle sql: {sql}\r\nParam: {SafeSerialize(param)}\r\nTraceCode: {TraceCode}");
            PrepareCommand(Cmd, sql, param);
            OracleDataReader rd = Cmd.ExecuteReader();
            lextime2.Log();
            return rd;
        }

        /// <summary>
        /// 非同步手動執行查詢命令（參數可使用 <c>@name</c> 寫法，將自動轉為 Oracle 的 <c>:name</c>）
        /// </summary>
        public async Task<OracleDataReader> QueryAsync(string sql, object param = null, CancellationToken cancellationToken = default)
        {
            LogExecTime lextime2 = new LogExecTime($"Exec Oracle sql: {sql}\r\nParam: {SafeSerialize(param)}\r\nTraceCode: {TraceCode}");
            PrepareCommand(Cmd, sql, param);
            OracleDataReader rd = (OracleDataReader)await Cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            lextime2.Log();
            return rd;
        }

        /// <summary>
        /// 自動開啟連線並執行查詢語法，執行完畢後自動關閉連線
        /// </summary>
        public T[] QuickQuery<T>(string sql, object param = null, bool isfetchall = true)
        {
            T[] data = null;
            Connect();
            if (IsConn)
            {
                try
                {
                    using (OracleDataReader stmt = Query(sql, param))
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
            }
            return data;
        }

        /// <summary>
        /// 非同步自動開啟連線並執行查詢語法，執行完畢後自動關閉連線
        /// </summary>
        public async Task<T[]> QuickQueryAsync<T>(string sql, object param = null, bool isfetchall = true, CancellationToken cancellationToken = default)
        {
            T[] data = null;
            await ConnectAsync(cancellationToken).ConfigureAwait(false);
            if (IsConn)
            {
                try
                {
                    using (OracleDataReader stmt = await QueryAsync(sql, param, cancellationToken).ConfigureAwait(false))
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
            }
            return data;
        }

        /// <summary>
        /// 自動開啟連線並執行查詢語法，以動態資料陣列回傳結果，執行完畢後自動關閉連線
        /// </summary>
        public dynamic[] QuickDynamicQuery(string sql, object param = null, bool isfetchall = true)
        {
            dynamic[] data = null;
            Connect();
            if (IsConn)
            {
                try
                {
                    using (OracleDataReader stmt = Query(sql, param))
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
            }
            return data;
        }

        /// <summary>
        /// 非同步自動開啟連線並執行查詢語法，以動態資料陣列回傳結果，執行完畢後自動關閉連線
        /// </summary>
        public async Task<dynamic[]> QuickDynamicQueryAsync(string sql, object param = null, bool isfetchall = true, CancellationToken cancellationToken = default)
        {
            dynamic[] data = null;
            await ConnectAsync(cancellationToken).ConfigureAwait(false);
            if (IsConn)
            {
                try
                {
                    using (OracleDataReader stmt = await QueryAsync(sql, param, cancellationToken).ConfigureAwait(false))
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
            }
            return data;
        }

        /// <summary>
        /// 自動開啟連線並執行無查詢結果集的 SQL（INSERT / UPDATE / DELETE），回傳受影響筆數；失敗時回傳 -1
        /// </summary>
        public int QuickExecute(string sql, object param = null)
        {
            int affected = -1;
            Connect();
            if (IsConn)
            {
                LogExecTime lextime = new LogExecTime($"Exec Oracle sql: {sql}\r\nParam: {SafeSerialize(param)}\r\nTraceCode: {TraceCode}");
                try
                {
                    PrepareCommand(Cmd, sql, param);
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
        /// 非同步自動開啟連線並執行無查詢結果集的 SQL（INSERT / UPDATE / DELETE），回傳受影響筆數；失敗時回傳 -1
        /// </summary>
        public async Task<int> QuickExecuteAsync(string sql, object param = null, CancellationToken cancellationToken = default)
        {
            int affected = -1;
            await ConnectAsync(cancellationToken).ConfigureAwait(false);
            if (IsConn)
            {
                LogExecTime lextime = new LogExecTime($"Exec Oracle sql: {sql}\r\nParam: {SafeSerialize(param)}\r\nTraceCode: {TraceCode}");
                try
                {
                    PrepareCommand(Cmd, sql, param);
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
        /// 手動執行取出查詢結果的資料，並綁定到指定的資料模型中
        /// </summary>
        public T[] fetch<T>(OracleDataReader r, bool fetchAll = true)
        {
            if (r == null) return null;
            List<T> data = new List<T>();
            Dictionary<string, PropertyInfo> propMap = GetWritableProperties(typeof(T));
            LogExecTime lxt = new LogExecTime($"Oracle Collect Data (fetch<T>)\r\nTraceCode: {TraceCode}");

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
        public async Task<T[]> fetchAsync<T>(OracleDataReader r, bool fetchAll = true, CancellationToken cancellationToken = default)
        {
            if (r == null) return null;
            List<T> data = new List<T>();
            Dictionary<string, PropertyInfo> propMap = GetWritableProperties(typeof(T));
            LogExecTime lxt = new LogExecTime($"Oracle Collect Data (fetchAsync<T>)\r\nTraceCode: {TraceCode}");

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
        public dynamic[] dynamicFetch(OracleDataReader r, bool fetchAll = true)
        {
            if (r == null) return null;
            List<dynamic> data = new List<dynamic>();
            LogExecTime lxt = new LogExecTime($"Oracle Collect Data (dynamicFetch)\r\nTraceCode: {TraceCode}");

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
        public async Task<dynamic[]> dynamicFetchAsync(OracleDataReader r, bool fetchAll = true, CancellationToken cancellationToken = default)
        {
            if (r == null) return null;
            List<dynamic> data = new List<dynamic>();
            LogExecTime lxt = new LogExecTime($"Oracle Collect Data (dynamicFetchAsync)\r\nTraceCode: {TraceCode}");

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
        /// 將 SQL 語法中的 <c>@name</c> 參數改寫為 Oracle 的 <c>:name</c>（自動跳過單引號字串常值與電子郵件符號）
        /// </summary>
        /// <param name="sql">原始 SQL 語法</param>
        /// <returns>轉換後的 Oracle SQL 語法</returns>
        public static string ConvertParamPrefix(string sql)
        {
            if (string.IsNullOrEmpty(sql)) return sql;
            return ParamConvertRegex.Replace(sql, m =>
                m.Groups[1].Success ? m.Groups[1].Value : ":" + m.Groups[2].Value);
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

        private void PrepareCommand(OracleCommand cmd, string sql, object param)
        {
            string oracleSql = ConvertParamPrefix(sql);
            cmd.CommandText = oracleSql;
            cmd.CommandType = CommandType.Text;
            cmd.CommandTimeout = Timeout;
            cmd.BindByName = true;
            cmd.Parameters.Clear();
            SetParaInput(cmd, param);
        }

        private static void SetParaInput(OracleCommand cmd, object param)
        {
            if (param == null) return;

            if (param is IDictionary dict)
            {
                foreach (DictionaryEntry entry in dict)
                {
                    string name = entry.Key?.ToString();
                    if (string.IsNullOrWhiteSpace(name)) continue;
                    BindOracleParam(cmd, name, entry.Value ?? DBNull.Value);
                }
                return;
            }

            foreach (PropertyInfo prop in param.GetType().GetProperties())
            {
                if (prop.GetIndexParameters().Length > 0) continue;
                object value = prop.GetValue(param, null) ?? DBNull.Value;
                BindOracleParam(cmd, prop.Name, value);
            }
        }

        private static void BindOracleParam(OracleCommand cmd, string name, object value)
        {
            if (!Regex.IsMatch(cmd.CommandText ?? string.Empty, $@":{Regex.Escape(name)}(?![\w])", RegexOptions.IgnoreCase))
                return;

            cmd.Parameters.Add(new OracleParameter(name, value));
        }

        private void RecordErrorAndRollback(string sql, object param, Exception e)
        {
            string msg = "Oracle SQL Error:" + sql + " para:" + SafeSerialize(param);
            log.Write(msg);
            errormessage.Add(msg);
            errormessage.Add(e.ToString());
            log.Write(e.ToString());

            if (isTran && Tran != null)
            {
                try { Tran.Rollback(); }
                catch (Exception x)
                {
                    string rbMsg = "Oracle SQL Error: Can not rollback, " + sql + " para:" + SafeSerialize(param);
                    log.Write(rbMsg);
                    errormessage.Add(rbMsg);
                    errormessage.Add(x.ToString());
                    log.Write(x.ToString());
                }
            }
        }

        private async Task RecordErrorAndRollbackAsync(string sql, object param, Exception e, CancellationToken cancellationToken)
        {
            string msg = "Oracle SQL Error:" + sql + " para:" + SafeSerialize(param);
            log.Write(msg);
            errormessage.Add(msg);
            errormessage.Add(e.ToString());
            log.Write(e.ToString());

            if (isTran && Tran != null)
            {
                try { await Tran.RollbackAsync(cancellationToken).ConfigureAwait(false); }
                catch (Exception x)
                {
                    string rbMsg = "Oracle SQL Error: Can not rollback, " + sql + " para:" + SafeSerialize(param);
                    log.Write(rbMsg);
                    errormessage.Add(rbMsg);
                    errormessage.Add(x.ToString());
                    log.Write(x.ToString());
                }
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

        private static T MaterializeRow<T>(OracleDataReader r, Dictionary<string, PropertyInfo> propMap)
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

        private static dynamic MaterializeDynamicRow(OracleDataReader r)
        {
            IDictionary<string, object> dict = new ExpandoObject();
            for (int i = 0; i < r.FieldCount; i++)
            {
                object value = r.GetValue(i);
                dict[r.GetName(i)] = Convert.IsDBNull(value) ? null : value;
            }
            return dict;
        }

        private static string SafeSerialize(object param)
        {
            try { return JsonConvert.SerializeObject(param); }
            catch (Exception e) { return "[Can not serialize param: " + e + "]"; }
        }
    }
}
