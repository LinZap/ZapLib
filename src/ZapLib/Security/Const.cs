using ZapLib.Utility;

namespace ZapLib.Security
{
    /// <summary>
    /// 平台驗證的中央參數類別。
    /// v3 起移除原始碼內的預設硬編碼金鑰，需於應用程式啟動時指派，或於設定檔配置 <c>ZapLib:PlatformKey</c> / <c>ZapLib:PlatformGodKey</c>。
    /// </summary>
    public static class Const
    {
        private static string _key;
        private static string _godKey;

        /// <summary>
        /// 平台驗證的金鑰。若未於程式碼中指派，將嘗試從 <see cref="Config"/> 讀取 <c>PlatformKey</c>（含 <c>ZapLib:PlatformKey</c>）。
        /// </summary>
        public static string Key
        {
            get => _key ?? Config.Get("PlatformKey");
            set => _key = value;
        }

        /// <summary>
        /// 平台驗證的上帝鑰匙（可跳過簽章比對；預設為 null 代表停用）。
        /// 若未於程式碼中指派，將嘗試從 <see cref="Config"/> 讀取 <c>PlatformGodKey</c>（含 <c>ZapLib:PlatformGodKey</c>）。
        /// </summary>
        public static string GodKey
        {
            get => _godKey ?? Config.Get("PlatformGodKey");
            set => _godKey = value;
        }

        /// <summary>
        /// 重置程式碼層級的 <see cref="Key"/> 與 <see cref="GodKey"/> 設定（常用於單元測試隔離）。
        /// </summary>
        public static void Reset()
        {
            _key = null;
            _godKey = null;
        }
    }
}
