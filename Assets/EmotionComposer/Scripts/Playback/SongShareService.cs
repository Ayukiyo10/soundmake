using System.Collections;
using System.IO;
using System.Net;
using EmotionComposer.Core;
using EmotionComposer.Data;
using EmotionComposer.Share;
using UnityEngine;
using UnityEngine.Networking;

namespace EmotionComposer.Music.Playback
{
    /// <summary>
    /// 保存した曲をスマホで受け取れるようにする。
    /// 起動時にPC内で小さなWebサーバーを立て、曲のファイルができるたびに
    /// その曲だけを見られるURLを作って SongShareReady で知らせる(画面側がQRコードにする)。
    ///
    /// 渡し方は2通り(ShareConfig の mode):
    /// ・インターネット(トンネル):cloudflared の Quick Tunnel で、サーバーを https://○○.trycloudflare.com として公開する。
    ///   スマホはモバイル通信のままで受け取れる。PCがインターネットにつながっている必要がある。
    ///   URL は起動のたびに変わる。トンネルが切れたら自動でつなぎ直し、表示中のQRコードも新しいURLに作り直す。
    /// ・同じWi-Fi(ルーター):PCとスマホが同じネットワークにいるときに、PCのアドレスを直接QRコードにする。
    /// ※Windows では初回にファイアウォールの許可を求められることがある。
    /// </summary>
    public sealed class SongShareService : MonoBehaviour, IGameView
    {
        [SerializeField] private ShareConfig config;

        private SongShareServer _server;
        private GameEvents _events;
        private string _startError;
        private readonly System.Collections.Concurrent.ConcurrentQueue<string> _errors = new System.Collections.Concurrent.ConcurrentQueue<string>();

        // ---- トンネル ----
        private QuickTunnel _tunnel;
        private string _candidateUrl;   // cloudflared が出したURL(まだ確認前)
        private string _publicBase;     // 外からつながることを確認したURL
        private float _restartAt = -1f;
        private float _restartDelay = 5f;
        private string _lastTunnelError;
        private Coroutine _verify;

        // ---- 表示中・待ち中の曲 ----
        private bool _onResult;
        private string _shownToken;
        private SongFiles _pending;
        private float _pendingSince;
        private bool _pendingFailedShown;

        /// <summary>最後に作ったURL(確認用)</summary>
        public string LastUrl { get; private set; }
        public bool IsRunning => _server != null && _server.IsRunning;
        public int Port => _server != null ? _server.Port : 0;
        /// <summary>外からつながることを確認した公開URL(確認用。トンネルを使っていないときは null)</summary>
        public string PublicBaseUrl => _publicBase;

        private bool UseTunnel => config != null && config.mode == ShareMode.InternetTunnel;

        private void Start()
        {
            if (config == null || !config.enabled) return;
            _server = new SongShareServer
            {
                MaxEntries = config.maxSongs,
                Page = config.ToPageText(),
            };
            _server.Error += e => _errors.Enqueue(e);
            if (_server.Start(IPAddress.Any, config.port, config.portTries, out _startError))
            {
                Debug.Log($"[Share] スマホ受け渡し用サーバーを開始しました port={_server.Port} 方式={config.mode}");
                if (UseTunnel) StartTunnel();
            }
            else
            {
                Debug.LogWarning("[Share] サーバーを開始できませんでした: " + _startError);
                _server.Dispose();
                _server = null;
            }
        }

        // ------------------------------------------------------------------
        // トンネル
        // ------------------------------------------------------------------

        private string FindCloudflared()
        {
            string exeDir = Path.GetDirectoryName(Application.dataPath) ?? ""; // ビルド:exe のフォルダ / エディタ:プロジェクトのフォルダ
            if (!string.IsNullOrWhiteSpace(config.cloudflaredPath))
            {
                string p = config.cloudflaredPath.Trim();
                if (!Path.IsPathRooted(p)) p = Path.Combine(exeDir, p);
                return File.Exists(p) ? p : null;
            }
            string next = Path.Combine(exeDir, "cloudflared.exe");
            if (File.Exists(next)) return next;
#if UNITY_EDITOR
            string tools = Path.Combine(Application.dataPath, "EmotionComposer/Tools~/cloudflared.exe");
            if (File.Exists(tools)) return tools;
#endif
            return null;
        }

        private void StartTunnel()
        {
            string exe = FindCloudflared();
            if (exe == null)
            {
                Debug.LogWarning("[Share] cloudflared.exe が見つかりません。ゲームの exe と同じフォルダに置いてください");
                return;
            }
            QuickTunnel.KillStale();
            _tunnel = new QuickTunnel(exe, _server.Port, config.tunnelProtocol);
            if (_tunnel.Start(out string error))
            {
                Debug.Log("[Share] インターネットへの接続(トンネル)を開始しました");
            }
            else
            {
                Debug.LogWarning("[Share] トンネルを開始できませんでした: " + error);
                ScheduleRestart();
            }
        }

        private void ScheduleRestart()
        {
            _tunnel?.Dispose();
            _tunnel = null;
            _candidateUrl = null;
            _publicBase = null;
            _restartAt = Time.unscaledTime + _restartDelay;
            // つながらないときに何度もトンネルを作ると Cloudflare に一時的に断られる(429)ので、間隔を広げていく
            float max = Mathf.Max(30f, config.tunnelRetryMaxSeconds);
            bool limited = _lastTunnelError != null && _lastTunnelError.Contains("429");
            _restartDelay = limited ? Mathf.Max(_restartDelay, max) : Mathf.Min(_restartDelay * 2f, max);
        }

        private void UpdateTunnel()
        {
            if (!UseTunnel || _server == null) return;

            if (_tunnel == null)
            {
                if (_restartAt >= 0f && Time.unscaledTime >= _restartAt)
                {
                    _restartAt = -1f;
                    StartTunnel();
                }
                return;
            }

            if (_tunnel.Exited)
            {
                _lastTunnelError = _tunnel.LastError;
                Debug.LogWarning("[Share] トンネルが止まりました。つなぎ直します" +
                                 (string.IsNullOrEmpty(_tunnel.LastError) ? "" : "\n" + _tunnel.LastError));
                ScheduleRestart();
                return;
            }

            string url = _tunnel.Url;
            if (!string.IsNullOrEmpty(url) && url != _candidateUrl)
            {
                _candidateUrl = url;
                _publicBase = null;
                if (_verify != null) StopCoroutine(_verify);
                _verify = StartCoroutine(Verify(url));
            }
        }

        /// <summary>発行されたURLに、実際にインターネット側からつながるまで確認する(発行直後は数秒つながらないことがある)</summary>
        private IEnumerator Verify(string url)
        {
            float until = Time.unscaledTime + 120f;
            while (Time.unscaledTime < until && url == _candidateUrl)
            {
                using (var req = UnityWebRequest.Get(url + "/ping"))
                {
                    req.timeout = 8;
                    yield return req.SendWebRequest();
                    if (req.result == UnityWebRequest.Result.Success && req.downloadHandler.text == "ok")
                    {
                        if (url != _candidateUrl) yield break;
                        _publicBase = url;
                        _restartDelay = 5f;
                        Debug.Log("[Share] インターネットからつながることを確認しました: " + url);
                        OnPublicUrlReady();
                        yield break;
                    }
                }
                yield return new WaitForSecondsRealtime(2f);
            }
            if (url == _candidateUrl)
            {
                Debug.LogWarning("[Share] 公開URLにつながりません。トンネルをつなぎ直します: " + url);
                ScheduleRestart();
            }
        }

        /// <summary>公開URLが使えるようになった(または変わった)とき</summary>
        private void OnPublicUrlReady()
        {
            if (!_onResult) return;
            if (_pending != null)
            {
                Publish(_pending);
            }
            else if (_shownToken != null)
            {
                // つなぎ直してURLが変わったので、表示中のQRコードを作り直す
                LastUrl = _publicBase + SongShareServer.PagePath(_shownToken);
                Debug.Log("[Share] URLが変わったのでQRコードを作り直しました: " + LastUrl);
                _events.RaiseSongShareReady(LastUrl);
            }
        }

        // ------------------------------------------------------------------

        private void Update()
        {
            // 別スレッドで起きたエラーはメインスレッドでログに出す
            while (_errors.TryDequeue(out string e)) Debug.LogWarning("[Share] " + e);

            UpdateTunnel();

            // 待っている間にインターネットにつながらなければ、案内を出す(つながったらその時点でQRコードを出す)
            if (_pending != null && !_pendingFailedShown && Time.unscaledTime - _pendingSince > config.tunnelWaitSeconds)
            {
                _pendingFailedShown = true;
                Debug.LogWarning("[Share] インターネットにつながらないため、QRコードを出せません");
                _events.RaiseSongShareFailed(config.tunnelFailedMessage);
            }
        }

        private void OnDestroy() => Shutdown();
        private void OnApplicationQuit() => Shutdown();

        private void Shutdown()
        {
            _tunnel?.Dispose();
            _tunnel = null;
            _server?.Dispose();
            _server = null;
        }

        public void Bind(GameEvents events, GameConfig gameConfig)
        {
            _events = events;
            events.SongFilesReady += OnFilesReady;
            events.SongPrepareProgress += OnPrepareProgress;
            events.ScreenChanged += OnScreenChanged;
        }

        public void Unbind(GameEvents events)
        {
            events.SongFilesReady -= OnFilesReady;
            events.SongPrepareProgress -= OnPrepareProgress;
            events.ScreenChanged -= OnScreenChanged;
        }

        private void OnScreenChanged(GameScreen screen)
        {
            _onResult = screen == GameScreen.Result;
            if (!_onResult)
            {
                _shownToken = null;
                _pending = null;
            }
        }

        // ネットワークの一覧を調べるのは Windows では数十ms かかることがあるので、
        // 曲ファイルを作り始めたときに別スレッドで調べておく(Wi-Fi が変わることもあるので毎回)
        private volatile string _cachedHost;
        private System.Threading.Tasks.Task _hostTask;

        private void OnPrepareProgress(float t)
        {
            if (t > 0f || config == null || !config.enabled || UseTunnel || !string.IsNullOrWhiteSpace(config.hostOverride)) return;
            if (_hostTask != null && !_hostTask.IsCompleted) return;
            _hostTask = System.Threading.Tasks.Task.Run(() => _cachedHost = LocalNetwork.FindLanAddress()?.ToString());
        }

        private string ResolveHost()
        {
            if (!string.IsNullOrWhiteSpace(config.hostOverride)) return config.hostOverride.Trim();
            if (_hostTask != null && _hostTask.IsCompleted && !string.IsNullOrEmpty(_cachedHost)) return _cachedHost;
            return LocalNetwork.FindLanAddress()?.ToString(); // 間に合わなかったときだけその場で調べる
        }

        private void OnFilesReady(SongFiles files)
        {
            if (config == null || !config.enabled) return;
            if (_server == null || !_server.IsRunning)
            {
                _events.RaiseSongShareFailed(config.unavailableMessage);
                return;
            }

            if (UseTunnel)
            {
                if (_publicBase != null)
                {
                    Publish(files);
                }
                else
                {
                    // まだインターネットにつながっていない:つながった時点でQRコードを出す
                    _pending = files;
                    _pendingSince = Time.unscaledTime;
                    _pendingFailedShown = false;
                    if (_tunnel == null && _restartAt < 0f && FindCloudflared() == null)
                    {
                        _pendingFailedShown = true;
                        _events.RaiseSongShareFailed(config.tunnelFailedMessage);
                    }
                    else
                    {
                        _events.RaiseSongShareStatus(config.tunnelConnectingText);
                    }
                }
                return;
            }

            string host = ResolveHost();
            if (string.IsNullOrEmpty(host))
            {
                Debug.LogWarning("[Share] ネットワークのアドレスが見つかりません");
                _events.RaiseSongShareFailed(config.unavailableMessage);
                return;
            }
            string token = Register(files);
            LastUrl = $"http://{host}:{_server.Port}{SongShareServer.PagePath(token)}";
            _shownToken = token;
            Debug.Log("[Share] " + LastUrl);
            _events.RaiseSongShareReady(LastUrl);
        }

        private void Publish(SongFiles files)
        {
            _pending = null;
            string token = Register(files);
            _shownToken = token;
            LastUrl = _publicBase + SongShareServer.PagePath(token);
            Debug.Log("[Share] " + LastUrl);
            _events.RaiseSongShareReady(LastUrl);
        }

        private string Register(SongFiles files)
        {
            _server.Page = config.ToPageText(); // プレイ中に見た目を変えても、次の曲から反映
            return _server.Register(
            new ShareFile(files.FullPath, config.fullLabel, Path.GetFileName(files.FullPath)),
            new ShareFile(files.LoopPath, config.loopLabel, Path.GetFileName(files.LoopPath)));
        }
    }
}
