using System.Text;

namespace ZapLib.Security
{
    /// <summary>
    /// ASP.NET Core 平台驗證（<see cref="ValidPlatformAttribute"/> / <see cref="ValidPlatformMiddleware"/> / <see cref="ValidPlatformEndpointFilter"/>）設定選項
    /// </summary>
    public class ValidPlatformOptions
    {
        /// <summary>
        /// 平台驗證金鑰；若為 null 則自動回退至 <see cref="Const.Key"/>（含 <c>ZapLib:PlatformKey</c>）
        /// </summary>
        public string Key { get; set; }

        /// <summary>
        /// 平台驗證上帝鑰匙（可跳過驗證；預設 null 表示停用）；若為 null 則自動回退至 <see cref="Const.GodKey"/>
        /// </summary>
        public string GodKey { get; set; }

        /// <summary>
        /// 加密與簽章使用的文字編碼，預設為 <see cref="Encoding.ASCII"/>（與 <see cref="Crypto"/> 預設一致）
        /// </summary>
        public Encoding Encoding { get; set; } = Encoding.ASCII;

        /// <summary>
        /// 驗證失敗回傳 401 JSON 的錯誤訊息
        /// </summary>
        public string UnauthorizedMessage { get; set; } = "Request is not valid, please check [ValidPlatform]";
    }
}
