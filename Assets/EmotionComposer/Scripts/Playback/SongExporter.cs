using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using EmotionComposer.Core;
using EmotionComposer.Data;
using EmotionComposer.Music.Composition;
using UnityEngine;

namespace EmotionComposer.Music.Playback
{
    /// <summary>
    /// 結果画面に入ったら、完成した曲をスマホに渡すための WAV を自動で作る。
    /// ・エンディング付きの1曲 と つなぎ目のないループ の2つ
    /// ・計算は別スレッドで行い、ゲームを止めない
    /// ・置き場所は一時フォルダ(Application.temporaryCachePath)。プレイヤーがPCに保存する操作はない
    /// ・古いファイルは自動で消す(起動時に全部、その後は keepSongFiles を超えた分)
    /// </summary>
    public sealed class SongExporter : MonoBehaviour, IGameView
    {
        [SerializeField] private MusicDirector director;
        [SerializeField] private InstrumentBank bank;
        [SerializeField] private MusicConfig config;

        private sealed class Job
        {
            public int Generation;
            public SongFiles Files;
        }

        private GameEvents _events;
        private Task<Job> _task;
        private int _generation;
        private bool _pending;
        private volatile float _progress;
        private float _lastReported = -1f;

        /// <summary>曲ファイルの置き場所</summary>
        public string Folder => Path.GetFullPath(Path.Combine(Application.temporaryCachePath, config != null ? config.exportFolderName : "Songs"));

        public void Bind(GameEvents events, GameConfig gameConfig)
        {
            _events = events;
            events.ScreenChanged += OnScreenChanged;
        }

        public void Unbind(GameEvents events)
        {
            events.ScreenChanged -= OnScreenChanged;
        }

        private void Start()
        {
            // 前回起動したときのファイルは、もう誰も受け取れないので消す
            DeleteOldFiles(Folder, 0);
        }

        private void OnScreenChanged(GameScreen screen)
        {
            _generation++; // 画面が変わったら、作りかけの結果は使わない
            _pending = screen == GameScreen.Result;
            if (_pending) TryStart();
        }

        private void TryStart()
        {
            if (_task != null || !_pending) return; // 前の計算が終わってから始める
            _pending = false;

            var plan = director != null ? director.CurrentPlan : null;
            if (plan == null || bank == null || config == null)
            {
                Debug.LogWarning("[Share] 曲がないためファイルを作れません");
                _events.RaiseSongShareFailed("曲の準備ができませんでした");
                return;
            }

            int sr = Mathf.Clamp(config.exportSampleRate, 22050, 96000);
            var settings = new RenderSettings
            {
                sampleRate = sr,
                voiceCount = config.voiceCount,
                masterVolume = config.masterVolume,
                delayBeats = config.delayBeats,
                delayFeedback = config.delayFeedback,
                delayWet = config.delayWet,
                layerVolumes = (float[])config.layerVolumes.Clone(),
                endingTailSeconds = config.endingSeconds,
            };
            // 別スレッドで使うので、設定や音色はここで固定(コピー)しておく
            var patches = new List<Synth.InstrumentPatch>(bank.Patches);
            var form = new SongFormSettings
            {
                introBars = config.songForm.introBars,
                introLayers = config.songForm.introLayers,
                variation = config.songForm.variation,
            };
            int bars = config.resultSongBars;
            int generation = _generation;
            int keep = config.keepSongFiles;
            // パスはメインスレッドで決めておく(Application のプロパティは別スレッドで使えない)
            string folder = Folder;
            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            _progress = 0f;
            _lastReported = -1f;

            // 計算・WAVへの変換・書き込み・古いファイルの削除まで、すべて別スレッドで行う
            // (メインスレッドでやると、数MBの書き込みで画面が一瞬止まる)
            _task = Task.Run(() =>
            {
                // 音の再生(オーディオスレッド)や画面の処理を邪魔しないよう、優先度を下げて計算する
                var thread = System.Threading.Thread.CurrentThread;
                var priority = thread.Priority;
                thread.Priority = System.Threading.ThreadPriority.BelowNormal;
                try
                {
                    // 進み具合:エンディング付き 0〜0.45、ループ 0.45〜0.95、書き込み 0.95〜1
                    var full = OfflineRenderer.RenderWithEnding(plan, patches, form, bars, settings, p => { _progress = p * 0.45f; return true; });
                    var loop = OfflineRenderer.RenderSeamlessLoop(plan, patches, form, settings, out int loopBars, p => { _progress = 0.45f + p * 0.5f; return true; });
                    var files = new SongFiles
                    {
                        FullPath = Path.Combine(folder, $"song_{stamp}_full.wav"),
                        LoopPath = Path.Combine(folder, $"song_{stamp}_loop.wav"),
                        FullSeconds = full.Length / 2f / sr,
                        LoopSeconds = loop.Length / 2f / sr,
                        LoopBars = loopBars,
                    };
                    Directory.CreateDirectory(folder);
                    WriteWavFile(files.FullPath, full, sr);
                    WriteWavFile(files.LoopPath, loop, sr);
                    DeleteOldFiles(folder, keep);
                    return new Job { Generation = generation, Files = files };
                }
                finally
                {
                    thread.Priority = priority;
                }
            });
            _events.RaiseSongPrepareProgress(0f);
        }

        private void Update()
        {
            if (_task == null) return;
            if (!_task.IsCompleted)
            {
                float p = _progress;
                if (p - _lastReported >= 0.05f)
                {
                    _lastReported = p;
                    _events.RaiseSongPrepareProgress(p);
                }
                return;
            }

            var task = _task;
            _task = null;
            if (task.IsFaulted || task.Result == null)
            {
                if (task.Exception != null) Debug.LogException(task.Exception);
                _events.RaiseSongShareFailed("曲の準備ができませんでした");
            }
            else if (task.Result.Generation == _generation)
            {
                _events.RaiseSongPrepareProgress(1f);
                _events.RaiseSongFilesReady(task.Result.Files);
            }
            TryStart(); // 計算中に次の曲が来ていたら続けて作る
        }

        /// <summary>新しいものを keep 個だけ残して、古い WAV を消す</summary>
        /// <summary>WAV をファイルへ直接書く(WAV 全体ぶんのメモリを確保しない)</summary>
        private static void WriteWavFile(string path, float[] data, int sampleRate)
        {
            using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read, 64 * 1024))
            {
                OfflineRenderer.WriteWav(fs, data, 2, sampleRate);
            }
        }

        /// <remarks>別スレッドからも呼ぶので Unity の API は使わない</remarks>
        private static void DeleteOldFiles(string folder, int keep)
        {
            try
            {
                if (!Directory.Exists(folder)) return;
                var files = new List<FileInfo>(new DirectoryInfo(folder).GetFiles("song_*.wav"));
                files.Sort((a, b) => b.LastWriteTimeUtc.CompareTo(a.LastWriteTimeUtc));
                for (int i = Math.Max(0, keep); i < files.Count; i++) files[i].Delete();
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // 使用中などで消せないファイルは、次の機会に消す
            }
        }
    }
}
