using System.IO;
using System.Net;
using EmotionComposer.Core;
using EmotionComposer.Data;
using EmotionComposer.Share;
using UnityEngine;

namespace EmotionComposer.Music.Playback
{
    /// <summary>
    /// 保存した曲をスマホで受け取れるようにする。
    /// 起動時にPC内で小さなWebサーバーを立て、曲のファイルができるたびに
    /// その曲だけを見られるURLを作って SongShareReady で知らせる(画面側がQRコードにする)。
    /// ※Windows では初回にファイアウォールの許可を求められる。「プライベート ネットワーク」を許可すること。
    /// </summary>
    public sealed class SongShareService : MonoBehaviour, IGameView
    {
        [SerializeField] private ShareConfig config;

        private SongShareServer _server;
        private GameEvents _events;
        private string _startError;
        private readonly System.Collections.Concurrent.ConcurrentQueue<string> _errors = new System.Collections.Concurrent.ConcurrentQueue<string>();

        /// <summary>最後に作ったURL(確認用)</summary>
        public string LastUrl { get; private set; }
        public bool IsRunning => _server != null && _server.IsRunning;
        public int Port => _server != null ? _server.Port : 0;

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
                Debug.Log($"[Share] スマホ受け渡し用サーバーを開始しました port={_server.Port} 候補={string.Join(", ", LocalNetwork.FindCandidates())}");
            }
            else
            {
                Debug.LogWarning("[Share] サーバーを開始できませんでした: " + _startError);
                _server.Dispose();
                _server = null;
            }
        }

        private void Update()
        {
            // 別スレッドで起きたエラーはメインスレッドでログに出す
            while (_errors.TryDequeue(out string e)) Debug.LogWarning("[Share] " + e);
        }

        private void OnDestroy()
        {
            _server?.Dispose();
            _server = null;
        }

        public void Bind(GameEvents events, GameConfig gameConfig)
        {
            _events = events;
            events.SongFilesReady += OnFilesReady;
            events.SongPrepareProgress += OnPrepareProgress;
        }

        public void Unbind(GameEvents events)
        {
            events.SongFilesReady -= OnFilesReady;
            events.SongPrepareProgress -= OnPrepareProgress;
        }

        // ネットワークの一覧を調べるのは Windows では数十ms かかることがあるので、
        // 曲ファイルを作り始めたときに別スレッドで調べておく(Wi-Fi が変わることもあるので毎回)
        private volatile string _cachedHost;
        private System.Threading.Tasks.Task _hostTask;

        private void OnPrepareProgress(float t)
        {
            if (t > 0f || config == null || !config.enabled || !string.IsNullOrWhiteSpace(config.hostOverride)) return;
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

            string host = ResolveHost();
            if (string.IsNullOrEmpty(host))
            {
                Debug.LogWarning("[Share] ネットワークのアドレスが見つかりません");
                _events.RaiseSongShareFailed(config.unavailableMessage);
                return;
            }

            string token = _server.Register(
                new ShareFile(files.FullPath, config.fullLabel, Path.GetFileName(files.FullPath)),
                new ShareFile(files.LoopPath, config.loopLabel, Path.GetFileName(files.LoopPath)));
            LastUrl = $"http://{host}:{_server.Port}{SongShareServer.PagePath(token)}";
            Debug.Log("[Share] " + LastUrl);
            _events.RaiseSongShareReady(LastUrl);
        }
    }
}
