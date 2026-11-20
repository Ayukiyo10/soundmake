using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using EmotionComposer.Share;
using NUnit.Framework;

namespace EmotionComposer.Tests
{
    public class QrCodeTests
    {
        private readonly struct Case
        {
            public readonly string Text;
            public readonly QrEcc Ecc;
            public readonly int Mask;
            public readonly int ExpectVersion;
            public readonly QrEcc ExpectEcc;
            public readonly int ExpectMask;
            public readonly string Sha256;

            public Case(string text, QrEcc ecc, int mask, int expectVersion, QrEcc expectEcc, int expectMask, string sha)
            {
                Text = text;
                Ecc = ecc;
                Mask = mask;
                ExpectVersion = expectVersion;
                ExpectEcc = expectEcc;
                ExpectMask = expectMask;
                Sha256 = sha;
            }
        }

        // 正解データ:同じ手順の別実装で作り、画像認識(OpenCV)で読み取れることを確認したもの
        private static readonly Case[] Cases =
        {
            new Case("HELLO", QrEcc.Medium, -1, 1, QrEcc.High, 4, "1c900fe85e3f5bea9d4732b734a94133589fcc6146af02e675199975da4ec654"),
            new Case("http://192.168.1.23:8765/s/Ab3dEf7hJk", QrEcc.Medium, -1, 3, QrEcc.Medium, 2, "67897692da6307eba0386c632f6e65860a188e8939b61e9c351bb68bf2f09290"),
            new Case("http://192.168.1.23:8765/s/Ab3dEf7hJk", QrEcc.Medium, 5, 3, QrEcc.Medium, 5, "ff91083912007ca240b2eed45ac7e2c58df45ca3072291614ccc125f8edda4eb"),
            new Case("https://example.com/" + new string('x', 80), QrEcc.Medium, -1, 6, QrEcc.Medium, 2, "41a0c5c793e72a1abf78aab7553c40524c076a9fadddc380e4d7831f5b1430f6"),
            new Case("あなたの曲 ♪ テスト", QrEcc.Medium, 6, 3, QrEcc.Quartile, 6, "18743a5284a956a09f14650cb6c1f98a1bbec46047f99d87e20f5b4948397b9e"),
            new Case(new string('x', 150), QrEcc.Low, -1, 7, QrEcc.Low, 0, "a4ff5546c8beb1ca3f07aba110cf7bd75a714fd4804c87384a13f8d80660e91e"),
            new Case(new string('y', 200), QrEcc.Low, -1, 9, QrEcc.Low, 1, "6f251c603e5ae209f7cc3aa1575971b981d853e1ba640e87c67dda57de4645ed"),
            new Case(new string('z', 260), QrEcc.Low, -1, 10, QrEcc.Low, 1, "cc7b360b641d553da1e04dda9aa95cc77d80bde36074ffb5d0a5a2490156bb48"),
            new Case("http://10.0.0.5:8765/s/QWERTYUPAS", QrEcc.High, 1, 4, QrEcc.High, 1, "d7ccfe559e824a0bf211d46a3ef1d05f81933b7c7fb8971459e9e849dd50cc7b"),
        };

        [Test]
        public void MatchesReferenceImplementation()
        {
            foreach (var c in Cases)
            {
                var qr = QrCode.EncodeText(c.Text, c.Ecc, c.Mask);
                string label = c.Text.Length > 20 ? c.Text.Substring(0, 20) + "…" : c.Text;
                Assert.AreEqual(c.ExpectVersion, qr.Version, label + " 型番");
                Assert.AreEqual(c.ExpectEcc, qr.Ecc, label + " 誤り訂正");
                Assert.AreEqual(c.ExpectMask, qr.Mask, label + " マスク");
                Assert.AreEqual(qr.Version * 4 + 17, qr.Size);
                Assert.AreEqual(c.Sha256, Sha256(qr.ToAscii()), label + " モジュール配置");
            }
        }

        [Test]
        public void HelloMatrixIsExact()
        {
            const string expected =
                "#######..#..#.#######\n" +
                "#.....#.###...#.....#\n" +
                "#.###.#..#.##.#.###.#\n" +
                "#.###.#..###..#.###.#\n" +
                "#.###.#..##.#.#.###.#\n" +
                "#.....#.###...#.....#\n" +
                "#######.#.#.#.#######\n" +
                "........###.#........\n" +
                "....####.#..#.##...#.\n" +
                "#.###..###...###.####\n" +
                "##..####.##.#..##..#.\n" +
                ".###.#..#.###.#.#....\n" +
                "####..######......##.\n" +
                "........###......#.##\n" +
                "#######.#...###..#.#.\n" +
                "#.....#.####.###...#.\n" +
                "#.###.#.#..#...##.#.#\n" +
                "#.###.#..#.#..#..#.##\n" +
                "#.###.#..#.#.#.###...\n" +
                "#.....#....#.##......\n" +
                "#######..#.##..##.#.#\n";
            Assert.AreEqual(expected, QrCode.EncodeText("HELLO").ToAscii());
        }

        [Test]
        public void TypicalShareUrlFitsSmallVersion()
        {
            // 実際に使うURLの形(IPv4 最長 + ポート + token10文字)
            var qr = QrCode.EncodeText("http://255.255.255.255:65535/s/abcdEFGH23");
            Assert.LessOrEqual(qr.Version, 4);
            Assert.GreaterOrEqual((int)qr.Ecc, (int)QrEcc.Medium);
        }

        [Test]
        public void TooLongThrows()
        {
            Assert.Throws<ArgumentException>(() => QrCode.EncodeText(new string('a', 300), QrEcc.Low));
        }

        [Test]
        public void OutOfRangeIsLight()
        {
            var qr = QrCode.EncodeText("A");
            Assert.IsFalse(qr[-1, 0]);
            Assert.IsFalse(qr[qr.Size, 0]);
            Assert.IsTrue(qr[0, 0]); // 位置検出パターンの角は黒
        }

        private static string Sha256(string s)
        {
            using (var sha = SHA256.Create())
            {
                var sb = new StringBuilder();
                foreach (byte b in sha.ComputeHash(Encoding.UTF8.GetBytes(s))) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }
    }

    public class SongShareServerTests
    {
        private string _dir;
        private string _file;
        private byte[] _bytes;
        private SongShareServer _server;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "ec_share_test_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            _file = Path.Combine(_dir, "song_test.wav");
            _bytes = new byte[200000];
            for (int i = 0; i < _bytes.Length; i++) _bytes[i] = (byte)(i * 31 + 7);
            File.WriteAllBytes(_file, _bytes);
            _server = new SongShareServer();
            Assert.IsTrue(_server.Start(IPAddress.Loopback, 0, 1, out string error), error);
        }

        [TearDown]
        public void TearDown()
        {
            _server.Dispose();
            try { Directory.Delete(_dir, true); } catch (IOException) { }
        }

        [Test]
        public void PageLinksToFile()
        {
            string token = _server.Register(_file, "song_test.wav");
            var r = Get("/s/" + token);
            Assert.AreEqual(200, r.Status);
            StringAssert.Contains("text/html", r.Header);
            string html = Encoding.UTF8.GetString(r.Body);
            StringAssert.Contains("/f/" + token + "/0", html);
            StringAssert.Contains("/p/" + token + "/0", html);
            StringAssert.Contains("あなただけの曲", html);
        }

        [Test]
        public void DownloadReturnsWholeFile()
        {
            string token = _server.Register(_file, "song_test.wav");
            var r = Get("/f/" + token + "/0");
            Assert.AreEqual(200, r.Status);
            StringAssert.Contains("Content-Disposition: attachment", r.Header);
            StringAssert.Contains("audio/wav", r.Header);
            CollectionAssert.AreEqual(_bytes, r.Body);
        }

        [Test]
        public void RangeRequestReturnsPart()
        {
            string token = _server.Register(_file, "song_test.wav");
            var r = Get("/p/" + token + "/0", "Range: bytes=100-199");
            Assert.AreEqual(206, r.Status);
            StringAssert.Contains("Content-Range: bytes 100-199/200000", r.Header);
            Assert.AreEqual(100, r.Body.Length);
            for (int i = 0; i < 100; i++) Assert.AreEqual(_bytes[100 + i], r.Body[i]);

            var bad = Get("/p/" + token + "/0", "Range: bytes=999999-");
            Assert.AreEqual(416, bad.Status);
        }

        [Test]
        public void UnknownPathsAreNotFound()
        {
            string token = _server.Register(_file, "song_test.wav");
            Assert.AreEqual(404, Get("/f/notatoken/0").Status);
            Assert.AreEqual(404, Get("/f/" + token).Status);
            Assert.AreEqual(404, Get("/f/" + token + "/1").Status);
            Assert.AreEqual(404, Get("/f/" + token + "/-1").Status);
            Assert.AreEqual(404, Get("/f/" + token + "/../0").Status);
            Assert.AreEqual(404, Get("/f/../song_test.wav").Status);
            Assert.AreEqual(404, Get("/").Status);
            Assert.AreEqual(404, Get("/" + _file.Replace('\\', '/')).Status);
        }

        [Test]
        public void SeveralFilesOnOnePage()
        {
            string other = Path.Combine(_dir, "song_test_loop.wav");
            File.WriteAllBytes(other, new byte[] { 1, 2, 3 });
            string token = _server.Register(
                new ShareFile(_file, "1曲で保存", "song_full.wav"),
                new ShareFile(other, "ループで保存", "song_loop.wav"));
            string html = Encoding.UTF8.GetString(Get("/s/" + token).Body);
            StringAssert.Contains("1曲で保存", html);
            StringAssert.Contains("ループで保存", html);
            StringAssert.Contains("/f/" + token + "/1", html);
            var r = Get("/f/" + token + "/1");
            Assert.AreEqual(200, r.Status);
            StringAssert.Contains("filename=\"song_loop.wav\"", r.Header);
            CollectionAssert.AreEqual(new byte[] { 1, 2, 3 }, r.Body);
            Assert.AreEqual(_bytes.Length, Get("/f/" + token + "/0").Body.Length);
        }

        [Test]
        public void MissingFileIsNotFound()
        {
            string token = _server.Register(Path.Combine(_dir, "deleted.wav"), "deleted.wav");
            Assert.AreEqual(404, Get("/f/" + token + "/0").Status);
        }

        [Test]
        public void OldEntriesAreForgotten()
        {
            _server.MaxEntries = 2;
            string a = _server.Register(_file, "a.wav");
            string b = _server.Register(_file, "b.wav");
            string c = _server.Register(_file, "c.wav");
            Assert.AreEqual(404, Get("/s/" + a).Status);
            Assert.AreEqual(200, Get("/s/" + b).Status);
            Assert.AreEqual(200, Get("/s/" + c).Status);
            Assert.AreNotEqual(a, b);
        }

        [Test]
        public void ParseRange()
        {
            Assert.IsTrue(SongShareServer.TryParseRange("bytes=0-1", 10, out long s, out long e));
            Assert.AreEqual((0L, 1L), (s, e));
            Assert.IsTrue(SongShareServer.TryParseRange("bytes=5-", 10, out s, out e));
            Assert.AreEqual((5L, 9L), (s, e));
            Assert.IsTrue(SongShareServer.TryParseRange("bytes=-3", 10, out s, out e));
            Assert.AreEqual((7L, 9L), (s, e));
            Assert.IsTrue(SongShareServer.TryParseRange("bytes=2-100", 10, out s, out e));
            Assert.AreEqual((2L, 9L), (s, e));
            Assert.IsFalse(SongShareServer.TryParseRange("bytes=10-", 10, out _, out _));
            Assert.IsFalse(SongShareServer.TryParseRange("bytes=5-2", 10, out _, out _));
            Assert.IsFalse(SongShareServer.TryParseRange("items=0-1", 10, out _, out _));
        }

        private struct Response
        {
            public int Status;
            public string Header;
            public byte[] Body;
        }

        private Response Get(string path, string extraHeader = null)
        {
            using (var client = new TcpClient())
            {
                client.ReceiveTimeout = 5000;
                client.Connect(IPAddress.Loopback, _server.Port);
                var stream = client.GetStream();
                string req = $"GET {path} HTTP/1.1\r\nHost: localhost\r\n" + (extraHeader != null ? extraHeader + "\r\n" : "") + "\r\n";
                byte[] reqBytes = Encoding.ASCII.GetBytes(req);
                stream.Write(reqBytes, 0, reqBytes.Length);

                var all = new MemoryStream();
                var buf = new byte[16384];
                int n;
                while ((n = stream.Read(buf, 0, buf.Length)) > 0) all.Write(buf, 0, n); // サーバーは送り終えると閉じる
                byte[] data = all.ToArray();

                int split = -1;
                for (int i = 0; i + 3 < data.Length; i++)
                {
                    if (data[i] == '\r' && data[i + 1] == '\n' && data[i + 2] == '\r' && data[i + 3] == '\n')
                    {
                        split = i;
                        break;
                    }
                }
                Assert.Greater(split, 0, "応答ヘッダーがない");
                string header = Encoding.ASCII.GetString(data, 0, split);
                var body = new byte[data.Length - split - 4];
                Array.Copy(data, split + 4, body, 0, body.Length);
                return new Response
                {
                    Status = int.Parse(header.Split(' ')[1]),
                    Header = header,
                    Body = body,
                };
            }
        }
    }
}
