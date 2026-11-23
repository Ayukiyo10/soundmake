using System.Text.RegularExpressions;

namespace EmotionComposer.Share
{
    /// <summary>cloudflared(Quick Tunnel)のログから、発行された公開URLを取り出す。</summary>
    public static class TunnelUrl
    {
        private static readonly Regex Pattern =
            new Regex(@"https://([a-z0-9-]+)\.trycloudflare\.com", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>1行のログに公開URLがあれば取り出す(api.trycloudflare.com などの案内用URLは除く)。</summary>
        public static bool TryFind(string line, out string url)
        {
            url = null;
            if (string.IsNullOrEmpty(line)) return false;
            foreach (Match m in Pattern.Matches(line))
            {
                string sub = m.Groups[1].Value.ToLowerInvariant();
                if (sub == "api" || sub == "www") continue;
                url = "https://" + sub + ".trycloudflare.com";
                return true;
            }
            return false;
        }
    }
}
