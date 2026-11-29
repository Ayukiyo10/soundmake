using System;
using EmotionComposer.Core;
using EmotionComposer.Music.Playback;
using UnityEditor;
using UnityEngine;

namespace EmotionComposer.DevTools
{
    /// <summary>
    /// 開発用:プレイモードに入り、決まった回答で9問を自動で答えて、
    /// コンソールの [Emotion]/[Music] ログと音の大きさ(ピーク)を記録する。
    /// </summary>
    [InitializeOnLoad]
    internal static class PlayTest
    {
        private const string KeyMode = "EC_PlayTest_Mode"; // 0=なし 1=明るい 2=暗い
        private static Action<string> _write;
        private static double _t0;
        private static int _phase;
        private static int _answered;
        private static float _maxPeak;
        private static double _nextPeakLog;
        private static int _maxParticles;
        private static bool _songFinished;
        private static volatile string _shareCheck;
        private static bool _introShot;
        private static int _introClicks;
        private static bool _q4Selected;

        // ---- 処理の重さ(画面ごとに集計) ----
        private sealed class PerfBucket
        {
            public readonly System.Collections.Generic.List<double> MainMs = new System.Collections.Generic.List<double>();
            public readonly System.Collections.Generic.List<double> LoopMs = new System.Collections.Generic.List<double>();
            public long GcBytes;
            public int GcFrames;
            public long GcMax;
            public double AudioAvg;
            public int AudioSamples;
            public double AudioMax;
        }
        private static readonly System.Collections.Generic.Dictionary<GameScreen, PerfBucket> Perf = new System.Collections.Generic.Dictionary<GameScreen, PerfBucket>();
        private static Unity.Profiling.ProfilerRecorder _mainRec, _loopRec, _gcRec;
        private static double _nextPerf;
        private static int _gcCountStart;

        private static void StartPerf()
        {
            Perf.Clear();
            DisposePerf();
            _perfStopped = false;
            _mainRec = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Internal, "Main Thread", 2000);
            _loopRec = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Internal, "PlayerLoop", 2000);
            _gcRec = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory, "GC Allocated In Frame", 2000);
            _gcCountStart = GC.CollectionCount(0);
            _nextPerf = EditorApplication.timeSinceStartup + 0.5;
        }

        private static void DisposePerf()
        {
            if (_mainRec.Valid) _mainRec.Dispose();
            if (_loopRec.Valid) _loopRec.Dispose();
            if (_gcRec.Valid) _gcRec.Dispose();
        }

        private static bool _perfStopped;

        private static void SamplePerf(GameScreen screen, ProceduralSynth synth)
        {
            if (_perfStopped || EditorApplication.timeSinceStartup < _nextPerf) return;
            _nextPerf = EditorApplication.timeSinceStartup + 0.5;
            if (!Perf.TryGetValue(screen, out var b)) Perf[screen] = b = new PerfBucket();
            if (_mainRec.Valid)
            {
                for (int i = 0; i < _mainRec.Count; i++) b.MainMs.Add(_mainRec.GetSample(i).Value / 1e6);
                _mainRec.Reset(); // Reset は記録も止めるので、すぐ再開する
                _mainRec.Start();
            }
            if (_loopRec.Valid)
            {
                for (int i = 0; i < _loopRec.Count; i++)
                {
                    double ms = _loopRec.GetSample(i).Value / 1e6;
                    b.LoopMs.Add(ms);
                    if (ms > 30.0 && screen != GameScreen.Title) Log($"slow frame {ms:0.0}ms on {screen} (GC gen0 so far {GC.CollectionCount(0) - _gcCountStart})");
                }
                _loopRec.Reset(); // Reset は記録も止めるので、すぐ再開する
                _loopRec.Start();
            }
            if (_gcRec.Valid)
            {
                for (int i = 0; i < _gcRec.Count; i++)
                {
                    long v = _gcRec.GetSample(i).Value;
                    b.GcBytes += v;
                    if (v > 0) b.GcFrames++;
                    b.GcMax = Math.Max(b.GcMax, v);
                }
                _gcRec.Reset(); // Reset は記録も止めるので、すぐ再開する
                _gcRec.Start();
            }
            if (synth != null && synth.Engine != null)
            {
                synth.Engine.TakeProfile(out double avg, out double max);
                if (max > 0.5) Log($"audio spike load={max:0.00} on {screen} (GC gen0 so far {GC.CollectionCount(0) - _gcCountStart})");
                b.AudioAvg += avg;
                b.AudioSamples++;
                b.AudioMax = Math.Max(b.AudioMax, max);
            }
        }

        private static void ReportPerf()
        {
            foreach (var kv in Perf)
            {
                var b = kv.Value;
                Log($"perf {kv.Key}: main {Stats(b.MainMs)} | playerLoop {Stats(b.LoopMs)} | GC {b.GcBytes / Math.Max(1, b.LoopMs.Count)}B/frame avg, {b.GcFrames} frames alloc, max {b.GcMax}B | audio load avg {(b.AudioSamples > 0 ? b.AudioAvg / b.AudioSamples : 0):0.000} max {b.AudioMax:0.000}");
            }
            Log($"perf GC gen0 collections during test: {GC.CollectionCount(0) - _gcCountStart}");
            DisposePerf();
        }

        private static string Stats(System.Collections.Generic.List<double> ms)
        {
            if (ms.Count == 0) return "no data";
            var sorted = new System.Collections.Generic.List<double>(ms);
            sorted.Sort();
            double sum = 0;
            foreach (double v in sorted) sum += v;
            double p99 = sorted[Math.Min(sorted.Count - 1, (int)(sorted.Count * 0.99))];
            int over = 0;
            foreach (double v in sorted) if (v > 16.67) over++;
            return $"n={sorted.Count} avg={sum / sorted.Count:0.00}ms p99={p99:0.00}ms max={sorted[sorted.Count - 1]:0.00}ms >16.7ms:{over}";
        }

        private static void OnFitRated(int rating) => Log($"FitRated {rating}");

        private static void OnSongPlayback(bool playing)
        {
            Log($"song playback changed: {(playing ? "再生中" : "停止")}");
            if (!playing) _songFinished = true;
        }
        private static double _shotAt = -1;
        private static string _shotName;
        private static double _resultShotAt = -1;

        /// <summary>ゲーム画面を Diagnostics~ にPNGで保存する(開発用の目視確認)</summary>
        private static void ScheduleShot(double delay, string name)
        {
            _shotAt = EditorApplication.timeSinceStartup + delay;
            _shotName = name;
        }

        static PlayTest()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        public static void Start(bool bright, Action<string> write)
        {
            _write = write;
            SessionState.SetInt(KeyMode, bright ? 1 : 2);
            SessionState.SetBool(KeyPending, true);
            if (!EditorApplication.isPlaying) EditorApplication.isPlaying = true;
            else { SessionState.SetBool(KeyPending, false); Begin(); }
        }

        /// <summary>自動テストを途中でやめる(次に手でプレイしたときに勝手に動かないように)</summary>
        public static void Cancel()
        {
            SessionState.SetBool(KeyPending, false);
            SessionState.SetInt(KeyMode, 0);
            _phase = 3;
            EditorApplication.update -= Tick;
            Application.logMessageReceived -= OnLog;
        }

        // 「自動テストのためにプレイを始めた」印。プレイが始まったら1回で消す
        // (途中で止まっても、次に手でプレイしたときに自動テストが動き出さないように)
        private const string KeyPending = "EmotionComposer.PlayTest.Pending";

        private static void OnPlayModeChanged(PlayModeStateChange s)
        {
            if (s == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(KeyPending, false))
            {
                SessionState.SetBool(KeyPending, false);
                if (SessionState.GetInt(KeyMode, 0) != 0) Begin();
            }
            if (s == PlayModeStateChange.ExitingPlayMode)
            {
                _phase = 3;
                SessionState.SetInt(KeyMode, 0);
                EditorApplication.update -= Tick;
                Application.logMessageReceived -= OnLog;
                DisposePerf();
            }
        }

        private static void Log(string msg)
        {
            var w = _write ?? (t => System.IO.File.AppendAllText("Assets/EmotionComposer/Diagnostics~/result.txt", $"[{DateTime.Now:HH:mm:ss}] {t}\n"));
            w(msg);
        }

        private static void Begin()
        {
            _t0 = EditorApplication.timeSinceStartup;
            _phase = 0;
            _answered = 0;
            _introShot = false;
            _introClicks = 0;
            _q4Selected = false;
            _maxPeak = 0f;
            _maxParticles = 0;
            _songFinished = false;
            _nextPeakLog = 0;
            Application.logMessageReceived -= OnLog;
            Application.logMessageReceived += OnLog;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            // 処理そのものの重さを測るため、テスト中はフレームレートの上限を外す
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            StartPerf();
            Log($"playtest begin mode={(SessionState.GetInt(KeyMode, 0) == 1 ? "bright" : "dark")}");
        }

        private static void OnLog(string condition, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert || type == LogType.Warning)
                Log($"{type}: {condition}\n{stack}");
            else if (condition.StartsWith("[Music]") || condition.StartsWith("[Emotion]") || condition.StartsWith("[Share]"))
                Log(condition);
        }

        private static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            var flow = UnityEngine.Object.FindAnyObjectByType<GameFlowController>();
            var synth = UnityEngine.Object.FindAnyObjectByType<ProceduralSynth>();
            if (flow == null || flow.Events == null) return;

            if (synth != null && synth.Engine != null)
            {
                _maxPeak = Math.Max(_maxPeak, synth.Engine.LastPeak);
                var ps = GameObject.Find("SelectionParticles");
                int particleCount = ps != null ? ps.GetComponent<ParticleSystem>().particleCount : -1;
                _maxParticles = Math.Max(_maxParticles, particleCount);
                if (EditorApplication.timeSinceStartup >= _nextPeakLog)
                {
                    _nextPeakLog = EditorApplication.timeSinceStartup + 2.0;
                    Log($"peak now={synth.Engine.LastPeak:0.000} max={_maxPeak:0.000} particles={particleCount} (max {_maxParticles}) screen={flow.CurrentScreen}");
                }
            }

            SamplePerf(flow.CurrentScreen, synth);
            bool bright = SessionState.GetInt(KeyMode, 1) == 1;
            if (_resultShotAt > 0 && _shotAt < 0 && EditorApplication.timeSinceStartup >= _resultShotAt - 0.01)
            {
                _resultShotAt = -1;
                ScheduleShot(0.0, "result_ready");
            }
            if (_shotAt > 0 && EditorApplication.timeSinceStartup >= _shotAt)
            {
                string path = $"Assets/EmotionComposer/Diagnostics~/{(bright ? "bright" : "dark")}_{_shotName}.png";
                ScreenCapture.CaptureScreenshot(path);
                Log($"screenshot {path}");
                _shotAt = -1;
            }
            double t = EditorApplication.timeSinceStartup - _t0;
            switch (_phase)
            {
                case 0:
                    if (t > 1.0) { flow.Events.RequestStart(); _phase = 11; _t0 = EditorApplication.timeSinceStartup; }
                    break;
                case 11:
                    // キャラクターの説明:1つ目の台詞を出し終えたところを撮り、クリックで送ってから質問へ
                    if (flow.CurrentScreen != GameScreen.Intro) { _phase = 1; _t0 = EditorApplication.timeSinceStartup; break; }
                    if (t > 2.5 && !_introShot) { ScheduleShot(0.0, "intro"); _introShot = true; }
                    if (t > 3.2)
                    {
                        var adv = GameObject.Find("AdvanceArea");
                        if (adv != null && _introClicks < 2) { adv.GetComponent<UnityEngine.UI.Button>().onClick.Invoke(); _introClicks++; _t0 = EditorApplication.timeSinceStartup - 2.6; }
                        else
                        {
                            // 会話画面の Finish を呼ぶ(読み方の記録→キー決定も通るように)。見つからなければ直接進める
                            var t2 = System.Type.GetType("EmotionComposer.UI.IntroView, EmotionComposer.Runtime");
                            var iv = t2 != null ? UnityEngine.Object.FindFirstObjectByType(t2) : null;
                            var fin = t2?.GetMethod("Finish", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
                            if (iv != null && fin != null) fin.Invoke(iv, null);
                            else flow.Events.RequestIntroFinish();
                        }
                    }
                    break;
                case 1:
                    // 明るい=速く、暗い=迷いながら(だんだん遅く)答える
                    double wait = bright ? 1.2 : 2.0 + _answered * 0.6;
                    // 4問目は先に選択だけして、選んだときの見た目を撮る
                    if (_answered == 3 && !_q4Selected && t > wait - 0.5)
                    {
                        int sv = bright ? 9 : 1;
                        var sg = GameObject.Find("Slot" + sv);
                        var btn = sg != null ? sg.GetComponent<UnityEngine.UI.Button>() : null;
                        if (btn != null) btn.onClick.Invoke();
                        ScheduleShot(0.4, "q4_selected");
                        _q4Selected = true;
                    }
                    if (t > wait)
                    {
                        int v = bright ? (_answered % 3 == 0 ? 9 : 8) : (_answered % 3 == 0 ? 1 : 2);
                        // 実際の操作と同じく、選択→決定の演出も出す
                        var slot = GameObject.Find("Slot" + v);
                        var pos = slot != null ? slot.transform.position : Vector3.zero;
                        var axis = (EmotionComposer.Emotion.SamAxis)(_answered % 3);
                        flow.Events.RaiseSelectionEffect(new SelectionFx(axis, v, pos, false));
                        flow.Events.RaiseSelectionEffect(new SelectionFx(axis, v, pos, true));
                        flow.Events.RequestConfirm(v);
                        if (_answered == 3) ScheduleShot(0.12, "q4_confirm");
                        if (_answered == 7) ScheduleShot(1.0, "q9_question");
                        if (_answered == 8) { ScheduleShot(1.5, "composing"); _resultShotAt = EditorApplication.timeSinceStartup + 9.0; }
                        _answered++;
                        _t0 = EditorApplication.timeSinceStartup;
                        if (_answered >= 9) _phase = 2;
                    }
                    break;
                case 2:
                    // 結果画面でプレイヤーと同じく「曲を聴く」を押す
                    if (t > 9.5 && flow.CurrentScreen == GameScreen.Result)
                    {
                        Log($"result screen: peak before play={synth?.Engine?.LastPeak:0.000} → request song play");
                        flow.Events.SongPlaybackChanged -= OnSongPlayback;
                        flow.Events.SongPlaybackChanged += OnSongPlayback;
                        flow.Events.FitRated -= OnFitRated;
                        flow.Events.FitRated += OnFitRated;
                        var sv = UnityEngine.Object.FindAnyObjectByType<EmotionComposer.UI.EmotionSummaryView>(FindObjectsInactive.Include);
                        Log($"result entered: summaryShown={(sv != null && sv.IsShown)}");
                        flow.Events.RequestSongPlay();
                        ScheduleShot(1.0, "result_playing");
                        _phase = 4;
                        _t0 = EditorApplication.timeSinceStartup;
                    }
                    break;
                case 4:
                    // ループ再生:しばらく鳴らしても止まらないこと(1曲の長さを超えても鳴り続ける)
                    if (_songFinished) { Log("ERROR: ループ再生のはずが止まった"); _phase = 6; _t0 = EditorApplication.timeSinceStartup; break; }
                    if (t > 40.0)
                    {
                        Log($"loop still playing after {t:0.0}s → request stop (ending at bar end)");
                        flow.Events.RequestSongStop();
                        _phase = 7;
                        _t0 = EditorApplication.timeSinceStartup;
                    }
                    break;
                case 7:
                    // 停止:小節の終わりで締めくくって、鳴り終わると停止表示に戻る
                    if (_songFinished || t > 20.0)
                    {
                        Log($"ending finished={_songFinished} {t:0.0}s after stop");
                        _phase = 9;
                        _t0 = EditorApplication.timeSinceStartup;
                    }
                    break;
                case 9:
                    // 結果画面に入ると自動で曲ファイルを作り、QRコードを出す
                    var shareSvc = UnityEngine.Object.FindAnyObjectByType<SongShareService>();
                    if ((shareSvc != null && shareSvc.LastUrl != null) || t > 60.0)
                    {
                        // ここから先はテスト用のダウンロード(12MB)が走るので、処理の重さの計測はここまで
                        SamplePerf(flow.CurrentScreen, synth);
                        _perfStopped = true;
                        // 「合っているか」に4(わりと合う)で答える(曲を聴いたあとなので押せるはず)
                        var summary = UnityEngine.Object.FindAnyObjectByType<EmotionComposer.UI.EmotionSummaryView>(FindObjectsInactive.Include);
                        var rate = GameObject.Find("Rate4");
                        var rateButton = rate != null ? rate.GetComponent<UnityEngine.UI.Button>() : null;
                        Log($"fit rating: interactable={(rateButton != null && rateButton.interactable)} summaryBefore={(summary != null && summary.IsShown)}");
                        if (rateButton != null) rateButton.onClick.Invoke();
                        Log($"fit rating: summaryAfter={(summary != null && summary.IsShown)}");
                        ScheduleShot(1.8, "result_saved");
                        var share = UnityEngine.Object.FindAnyObjectByType<SongShareService>();
                        var qrView = UnityEngine.Object.FindAnyObjectByType<EmotionComposer.UI.QrCodeView>(FindObjectsInactive.Include);
                        string url = share != null ? share.LastUrl : null;
                        Log($"share running={share != null && share.IsRunning} port={(share != null ? share.Port : 0)} url={url} qrView={(qrView != null ? qrView.CurrentUrl : "なし")}");
                        Log("share candidates: " + string.Join(" / ", EmotionComposer.Share.LocalNetwork.FindCandidates()));
                        _shareCheck = null;
                        if (!string.IsNullOrEmpty(url))
                            System.Threading.Tasks.Task.Run(() => _shareCheck = ShareCheck.Run(url));
                        else
                            _shareCheck = "URLなし";
                        _phase = 10;
                        _t0 = EditorApplication.timeSinceStartup;
                    }
                    break;
                case 10:
                    if (_shareCheck != null || t > 20.0)
                    {
                        Log("share check: " + (_shareCheck ?? "タイムアウト"));
                        _phase = 6;
                        _t0 = EditorApplication.timeSinceStartup;
                    }
                    break;
                case 6:
                    if (t > 3.0) // 判定後の画面(値の表示)を撮り終えるまで待つ
                    {
                        // タイトルに戻すと、そのプレイの記録(CSV)が書かれる
                        flow.Events.RequestRestart();
                        ReportPerf();
                        Log($"playtest end: screen={flow.CurrentScreen} maxPeak={_maxPeak:0.000}");
                        SessionState.SetInt(KeyMode, 0);
                        _phase = 3;
                        EditorApplication.update -= Tick;
                        Application.logMessageReceived -= OnLog;
                        EditorApplication.isPlaying = false;
                    }
                    break;
            }
        }
    }
}
