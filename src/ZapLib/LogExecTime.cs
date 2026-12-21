using System;
using ZapLib.Utility;

namespace ZapLib
{
    /// <summary>
    /// 執行時間紀錄類別，支援手動呼叫 <see cref="Log"/> 或透過 <c>using</c> 於離開區塊時自動記錄
    /// </summary>
    public class LogExecTime : IDisposable
    {
        private bool _logged;

        /// <summary>行為名稱</summary>
        public string Name { get; set; }

        /// <summary>開始時間</summary>
        public DateTime StartTime { get; set; }

        /// <summary>結束時間</summary>
        public DateTime EndTime { get; set; }

        /// <summary>差異時間</summary>
        public TimeSpan DiffTime { get; set; }

        /// <summary>
        /// 要記錄執行時間的行為名稱，建立物件當下即開始計算時間
        /// </summary>
        /// <param name="name">行為名稱</param>
        public LogExecTime(string name)
        {
            Name = name;
            StartTime = DateTime.Now;
        }

        /// <summary>
        /// 紀錄執行時間；如果 Config 沒有設 <c>LogExecTime=true</c>，則不會寫檔
        /// </summary>
        public void Log()
        {
            _logged = true;
            EndTime = DateTime.Now;
            DiffTime = EndTime.Subtract(StartTime);
            if (string.Equals(Config.Get("LogExecTime"), "true", StringComparison.OrdinalIgnoreCase))
            {
                MyLog log = new MyLog
                {
                    SilentMode = Config.Get("SilentMode")
                };
                double ms = DiffTime.TotalMilliseconds;
                if (ms == 0)
                {
                    log.Write($"[Log Exec Time] {Name}\r\nTakes {ms} second");
                }
                else
                {
                    decimal spend = (decimal)(ms / 1000.0);
                    log.Write($"[Log Exec Time] {Name}\r\nTakes {decimal.Round(spend, 3)} second");
                }
            }
        }

        /// <summary>
        /// 若尚未手動呼叫 <see cref="Log"/>，於釋放時自動呼叫 <see cref="Log"/>
        /// </summary>
        public void Dispose()
        {
            if (!_logged)
            {
                Log();
            }
            GC.SuppressFinalize(this);
        }
    }
}
