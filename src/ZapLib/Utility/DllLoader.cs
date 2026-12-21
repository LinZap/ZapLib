using System.IO;
using System.Reflection;

namespace ZapLib.Utility
{
    /// <summary>
    /// DLL 組件載入工具
    /// </summary>
    public static class DllLoader
    {
        /// <summary>
        /// 強制從實體檔案讀取位元組並載入指定的 DLL 組件（不鎖定來源檔案）
        /// </summary>
        /// <param name="dllname">dll 檔案完整名稱或路徑</param>
        /// <returns>組件，檔案不存在時回傳 null</returns>
        public static Assembly Load(string dllname)
        {
            if (string.IsNullOrWhiteSpace(dllname) || !File.Exists(dllname)) return null;
            byte[] buffer = File.ReadAllBytes(dllname);
            return Assembly.Load(buffer);
        }
    }
}
