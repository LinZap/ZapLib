using System;
using System.IO;
using System.Text;
using ZapLib.Model;
using ZapLib.Utility;

namespace ZapLib
{
    /// <summary>
    /// 跨平台檔案日誌與事件紀錄工具
    /// </summary>
    public class MyLog
    {
        private static readonly object WriteLock = new object();
        private static readonly object ForceLogLock = new object();
        private static readonly Encoding Utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

        /// <summary>
        /// 日誌存放路徑
        /// </summary>
        public string Path { get; set; }

        /// <summary>
        /// 日誌名稱，預設以 yyyyMMdd.txt 進行命名，每天產生一個檔案
        /// </summary>
        public string Name { get; set; }

        /// <summary>
        /// 是否啟用安靜模式，預設為 null；設為 "true" 後本類別將不再寫檔
        /// </summary>
        public string SilentMode { get; set; }

        /// <summary>
        /// 目前是否處於安靜模式
        /// </summary>
        public bool IsSilent => bool.TryParse(SilentMode, out bool silent) && silent;

        /// <summary>
        /// 讀取 log 的批次大小（byte），預設 2048 bytes
        /// </summary>
        public int PageSize { get; set; } = 2048;

        /// <summary>
        /// 最後一次 Log 檔案寫入位置
        /// </summary>
        public string LastWritePath { get; set; }

        /// <summary>
        /// 建構子，預設以今天 yyyyMMdd.txt 形式命名
        /// </summary>
        public MyLog() { }

        /// <summary>
        /// 建構子，可指定 log 檔案名稱
        /// </summary>
        /// <param name="Name">日誌檔名，預設今天 yyyyMMdd.txt</param>
        public MyLog(string Name)
        {
            this.Name = Name;
        }

        /// <summary>
        /// 將訊息寫入實體日誌檔案；優先採用指定路徑，其次採用 Config 設定中的 MyLog，最後採用 Config 設定中的 Storage
        /// </summary>
        /// <param name="msg">訊息</param>
        public void Write(string msg)
        {
            if (IsSilent) return;

            string lastpath = GetLastPath();
            if (lastpath == null) return;

            string time = DateTime.Now.ToString("HH:mm:ss");
            string txt = $"[{time}] {msg}{Environment.NewLine}";

            _write(lastpath, txt);
        }

        /// <summary>
        /// 取得最終的 log 檔案位置，如果目錄不存在、未設定或偵測到路徑穿越（Path Traversal）則回傳 null
        /// </summary>
        /// <returns>log 檔案完整路徑</returns>
        private string GetLastPath()
        {
            string logfile = Path ?? Config.Get("MyLog") ?? Config.Get("Storage");
            if (string.IsNullOrWhiteSpace(logfile) || !Directory.Exists(logfile)) return null;

            string name = Name ?? (DateTime.Now.ToString("yyyyMMdd") + ".txt");
            if (string.IsNullOrWhiteSpace(name)) return null;

            string normalizedName = name.Replace('\\', '/');
            if (normalizedName.Contains("..", StringComparison.Ordinal) || System.IO.Path.IsPathRooted(name))
            {
                return null;
            }

            string baseFullPath = System.IO.Path.GetFullPath(logfile)
                .TrimEnd(System.IO.Path.DirectorySeparatorChar, System.IO.Path.AltDirectorySeparatorChar)
                + System.IO.Path.DirectorySeparatorChar;
            string combinedFullPath = System.IO.Path.GetFullPath(System.IO.Path.Combine(logfile, normalizedName));

            StringComparison comparison = OperatingSystem.IsWindows()
                ? StringComparison.OrdinalIgnoreCase
                : StringComparison.Ordinal;

            if (!combinedFullPath.StartsWith(baseFullPath, comparison))
            {
                return null;
            }

            return combinedFullPath;
        }

        private void _write(string path, string content)
        {
            try
            {
                lock (WriteLock)
                {
                    File.AppendAllText(path, content, Utf8NoBom);
                    LastWritePath = path;
                }
            }
            catch (Exception e)
            {
                string forceConfig = Config.Get("ForceLog");
                if (forceConfig != null && !string.Equals(forceConfig, "false", StringComparison.OrdinalIgnoreCase))
                {
                    _forceWrite(path, content, e);
                }
            }
        }

        private void _forceWrite(string originalPath, string content, Exception ex)
        {
            try
            {
                string forcePath = GetForcePath(originalPath);
                string forceContent =
                    "[ForceLog]" + Environment.NewLine +
                    "Time: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + Environment.NewLine +
                    "OriginalPath: " + originalPath + Environment.NewLine +
                    "Exception:" + Environment.NewLine +
                    ex + Environment.NewLine +
                    Environment.NewLine +
                    "Content:" + Environment.NewLine +
                    content + Environment.NewLine +
                    "------------------------------------------------------------" + Environment.NewLine;

                lock (ForceLogLock)
                {
                    File.AppendAllText(forcePath, forceContent, Utf8NoBom);
                    LastWritePath = forcePath;
                }
            }
            catch
            {
                // ForceLog 是最後防線；失敗後不遞迴、不再產生其他 fallback 檔案。
            }
        }

        private static string GetForcePath(string originalPath)
        {
            string dir = System.IO.Path.GetDirectoryName(originalPath);
            string fileName = System.IO.Path.GetFileNameWithoutExtension(originalPath);
            string ext = System.IO.Path.GetExtension(originalPath);
            string forceName = $"{fileName}.force{ext}";

            return string.IsNullOrEmpty(dir) ? forceName : System.IO.Path.Combine(dir, forceName);
        }

        /// <summary>
        /// 使用翻頁的機制，從後往前讀取指定的 log 檔案
        /// </summary>
        /// <param name="page">頁數，預設第 1 頁</param>
        /// <returns>Log 讀取結果資料模型</returns>
        public ModelLog Read(int page = 1)
        {
            ModelLog log = new ModelLog
            {
                PageSize = PageSize,
                Page = page
            };

            if (PageSize <= 0)
            {
                log.ErrMsg = "PageSize must be greater than 0";
                return log;
            }

            int pageidx = Math.Max(1, page);
            string lastpath = GetLastPath();
            if (lastpath == null || !File.Exists(lastpath))
            {
                log.ErrMsg = "Can not find log file";
                return log;
            }
            log.Path = lastpath;

            try
            {
                using (FileStream fs = new FileStream(lastpath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    long fileLen = fs.Length;
                    if (fileLen == 0)
                    {
                        log.Result = true;
                        log.Data = string.Empty;
                        log.MaxPage = 0;
                        return log;
                    }

                    long start = Math.Min(fileLen, (long)PageSize * pageidx);
                    long end = (long)PageSize * (pageidx - 1);

                    if (end >= fileLen || end > start)
                    {
                        log.ErrMsg = "The number of pages exceeds the access range";
                        return log;
                    }

                    long startidx = fileLen - start;
                    long endidx = fileLen - end;
                    int cnt = (int)(endidx - startidx);

                    byte[] data = new byte[cnt];
                    fs.Seek(startidx, SeekOrigin.Begin);
                    fs.ReadExactly(data, 0, cnt);

                    log.Result = true;
                    log.Data = Encoding.UTF8.GetString(data);
                    log.MaxPage = (int)Math.Ceiling((double)fileLen / PageSize);
                    return log;
                }
            }
            catch (Exception e)
            {
                log.ErrMsg = e.ToString();
                return log;
            }
        }
    }
}
