using EmotionComposer.Share;
using NUnit.Framework;

namespace EmotionComposer.Tests
{
    public sealed class TunnelUrlTests
    {
        [Test]
        public void FindsUrlInCloudflaredBanner()
        {
            const string line = "2026-11-22T09:12:33Z INF |  https://quiet-river-sound-tree.trycloudflare.com                                       |";
            Assert.IsTrue(TunnelUrl.TryFind(line, out string url));
            Assert.AreEqual("https://quiet-river-sound-tree.trycloudflare.com", url);
        }

        [Test]
        public void IgnoresApiAndPlainText()
        {
            Assert.IsFalse(TunnelUrl.TryFind("INF Requesting new quick Tunnel on trycloudflare.com...", out _));
            Assert.IsFalse(TunnelUrl.TryFind("ERR failed to request quick Tunnel: Post \"https://api.trycloudflare.com/tunnel\": EOF", out _));
            Assert.IsFalse(TunnelUrl.TryFind(null, out _));
        }

        [Test]
        public void NormalizesCase()
        {
            Assert.IsTrue(TunnelUrl.TryFind("see HTTPS://Abc-Def.TryCloudflare.com/s/x", out string url));
            Assert.AreEqual("https://abc-def.trycloudflare.com", url);
        }
    }
}
