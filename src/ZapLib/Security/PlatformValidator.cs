using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace ZapLib.Security
{
    /// <summary>
    /// 平台間（S2S）簽章與驗證核心工具，無 Web 框架相依，供 <see cref="Fetch"/> 與 <c>ZapLib.AspNetCore</c> 共用。
    /// </summary>
    public static class PlatformValidator
    {
        /// <summary>內容簽章標頭名稱</summary>
        public const string SignatureHeader = "Channel-Signature";

        /// <summary>AES 初始化向量標頭名稱</summary>
        public const string IvHeader = "Channel-Iv";

        /// <summary>加密授權標頭名稱</summary>
        public const string AuthorizationHeader = "Channel-Authorization";

        /// <summary>
        /// 依據請求內容產生平台驗證所需的三個 HTTP Header 數值
        /// </summary>
        /// <param name="content">HTTP 請求內文字串</param>
        /// <param name="key">可選的自訂金鑰；若為 null 則使用 <see cref="Const.Key"/></param>
        /// <param name="encoding">編碼方式；預設與 <see cref="Crypto"/> 一致為 ASCII</param>
        /// <returns>包含 Signature、Iv、Authorization 的字典</returns>
        public static Dictionary<string, string> CreateHeaders(string content, string key = null, Encoding encoding = null)
        {
            Crypto crypto = key == null ? new Crypto(encoding) : new Crypto(key, encoding);
            string signature = crypto.Md5(content ?? string.Empty);
            string authorization = crypto.AESEncryption(signature);
            string iv = crypto.IV;

            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { SignatureHeader, signature },
                { AuthorizationHeader, authorization },
                { IvHeader, iv }
            };
        }

        /// <summary>
        /// 驗證平台請求是否合法且未被竄改
        /// </summary>
        /// <param name="content">HTTP 請求內文字串</param>
        /// <param name="iv">Header 中的 <c>Channel-Iv</c></param>
        /// <param name="authorization">Header 中的 <c>Channel-Authorization</c></param>
        /// <param name="outerSignature">Header 中的 <c>Channel-Signature</c></param>
        /// <param name="key">可選的自訂金鑰；若為 null 則使用 <see cref="Const.Key"/></param>
        /// <param name="godKey">可選的自訂上帝鑰匙；若為 null 則使用 <see cref="Const.GodKey"/></param>
        /// <param name="encoding">編碼方式；預設為 ASCII</param>
        /// <returns>是否通過驗證</returns>
        public static bool IsValid(
            string content,
            string iv,
            string authorization,
            string outerSignature,
            string key = null,
            string godKey = null,
            Encoding encoding = null)
        {
            if (string.IsNullOrWhiteSpace(authorization)) return false;

            string effectiveGodKey = godKey ?? Const.GodKey;
            if (!string.IsNullOrWhiteSpace(effectiveGodKey) && SecureEquals(authorization, effectiveGodKey))
            {
                return true;
            }

            if (string.IsNullOrWhiteSpace(iv) || string.IsNullOrWhiteSpace(outerSignature))
            {
                return false;
            }

            try
            {
                Crypto crypto = key == null ? new Crypto(encoding) : new Crypto(key, encoding);
                string innerSignature = crypto.Md5(content ?? string.Empty);
                string expectedAuthorization = crypto.AESEncryption(outerSignature, iv);
                return SecureEquals(expectedAuthorization, authorization) && SecureEquals(innerSignature, outerSignature);
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// 以常數時間比較兩個 UTF-8 字串是否相等，避免時序側通道攻擊
        /// </summary>
        public static bool SecureEquals(string left, string right)
        {
            if (left == null || right == null) return false;
            byte[] leftBytes = Encoding.UTF8.GetBytes(left);
            byte[] rightBytes = Encoding.UTF8.GetBytes(right);
            return CryptographicOperations.FixedTimeEquals(leftBytes, rightBytes);
        }
    }
}
