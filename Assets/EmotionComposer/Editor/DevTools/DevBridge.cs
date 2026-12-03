using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEditor.Build.Reporting;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace EmotionComposer.DevTools
{
    /// <summary>
    /// 開発用:ファイル経由でエディタに簡単な命令を出し、結果をファイルで受け取る。
    /// (外部ツールからUnityを直接操作できないときの確認手段)
    /// ・Assets/EmotionComposer/Diagnostics~/command.txt に命令を書くと実行する
    ///   setup / tests / status / refresh / play_bright / play_dark / stop
    /// ・スクリプトの変更を見つけると自動で取り込む(Unity が背面にあっても)
    /// ・結果は Diagnostics~/result.txt、コンパイルのエラー・警告は compile.txt に書く
    /// フォルダ名の末尾が「~」なので、Unity はこのフォルダを取り込まない。
    /// 製品には含まれない(Editor 専用)。不要になったらフォルダごと消してよい。
    /// </summary>
    [InitializeOnLoad]
    internal static class DevBridge
    {
        private const string Dir = "Assets/EmotionComposer/Diagnostics~";
        private static string CommandPath => Path.Combine(Dir, "command.txt");
        private static string ResultPath => Path.Combine(Dir, "result.txt");
        private static string CompilePath => Path.Combine(Dir, "compile.txt");
        private static string PlayLogPath => Path.Combine(Dir, "play_log.txt");
        private static double _nextPoll;
        private static DateTime _lastScan = DateTime.MinValue;
        private const string WatchRoot = "Assets/EmotionComposer";

        static DevBridge()
        {
            Directory.CreateDirectory(Dir);
            CompilationPipeline.compilationStarted += _ => File.WriteAllText(CompilePath, $"[{Now}] compile started\n");
            CompilationPipeline.assemblyCompilationFinished += OnAssemblyCompiled;
            CompilationPipeline.compilationFinished += _ => File.AppendAllText(CompilePath, $"[{Now}] compile finished\n");
            EditorApplication.update += Poll;
            Application.logMessageReceived += OnAnyLog;
            EditorApplication.playModeStateChanged += OnPlayMode;
            File.AppendAllText(ResultPath, $"[{Now}] DevBridge loaded (domain reload ok)\n");
        }

        private static string Now => DateTime.Now.ToString("HH:mm:ss");

        /// <summary>手動で遊んだときも、共有まわりのログと警告・エラーを play_log.txt に残す</summary>
        private static void OnAnyLog(string condition, string stack, LogType type)
        {
            if (!Enabled || !EditorApplication.isPlaying) return;
            bool important = type == LogType.Error || type == LogType.Exception || type == LogType.Assert || type == LogType.Warning;
            if (!important && !condition.StartsWith("[Share]")) return;
            try { File.AppendAllText(PlayLogPath, $"[{Now}] {type}: {condition}\n" + (important ? stack + "\n" : "")); }
            catch (IOException) { }
        }

        private static void OnPlayMode(PlayModeStateChange s)
        {
            if (!Enabled) return;
            if (s == PlayModeStateChange.EnteredPlayMode || s == PlayModeStateChange.ExitingPlayMode)
            {
                try { File.AppendAllText(PlayLogPath, $"[{Now}] {s} game view={Screen.width}x{Screen.height}\n"); }
                catch (IOException) { }
            }
        }

        private static void OnAssemblyCompiled(string assembly, CompilerMessage[] messages)
        {
            var sb = new StringBuilder();
            foreach (var m in messages)
            {
                if (m.type == CompilerMessageType.Error || m.type == CompilerMessageType.Warning)
                    sb.AppendLine($"{m.type}: {m.file}({m.line},{m.column}): {m.message}");
            }
            if (sb.Length > 0) File.AppendAllText(CompilePath, $"--- {Path.GetFileName(assembly)}\n{sb}");
        }

        private const string EnabledKey = "EC_DevBridge_Enabled";
        private const string MenuPath = "Tools/EmotionComposer/開発用ブリッジ(自動取り込み・外部からの確認)";

        /// <summary>オフにすると、ファイルの監視・命令の受付・プレイ記録をすべて止める</summary>
        private static bool Enabled
        {
            get => EditorPrefs.GetBool(EnabledKey, true);
            set => EditorPrefs.SetBool(EnabledKey, value);
        }

        [MenuItem(MenuPath)]
        private static void ToggleEnabled() => Enabled = !Enabled;

        [MenuItem(MenuPath, true)]
        private static bool ToggleEnabledValidate()
        {
            Menu.SetChecked(MenuPath, Enabled);
            return true;
        }

        private static void Poll()
        {
            if (!Enabled || EditorApplication.timeSinceStartup < _nextPoll) return;
            _nextPoll = EditorApplication.timeSinceStartup + 1.0;
            AutoRefresh();
            if (!File.Exists(CommandPath)) return;
            string cmd = File.ReadAllText(CommandPath).Trim();
            File.Delete(CommandPath);
            if (cmd.Length == 0) return;
            try
            {
                Run(cmd);
            }
            catch (Exception e)
            {
                Write($"ERROR running '{cmd}': {e}");
            }
        }

        /// <summary>
        /// Unity が背面にあると外部で変更したファイルが取り込まれないため、
        /// .cs / .asmdef の更新を見つけたら自分で AssetDatabase.Refresh() する。
        /// </summary>
        private static void AutoRefresh()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
            DateTime newest = DateTime.MinValue;
            foreach (var f in Directory.EnumerateFiles(WatchRoot, "*.*", SearchOption.AllDirectories))
            {
                if (f.Contains("~")) continue;
                if (!(f.EndsWith(".cs") || f.EndsWith(".asmdef"))) continue;
                var t = File.GetLastWriteTimeUtc(f);
                if (t > newest) newest = t;
            }
            if (_lastScan == DateTime.MinValue) { _lastScan = newest; return; }
            if (newest > _lastScan)
            {
                _lastScan = newest;
                Write("file change detected → refresh");
                AssetDatabase.Refresh();
            }
        }

        private static void Write(string text) => File.AppendAllText(ResultPath, $"[{Now}] {text}\n");

        private static void Run(string cmd)
        {
            Write($"> {cmd}");
            switch (cmd)
            {
                case "refresh":
                    AssetDatabase.Refresh();
                    Write("refreshed");
                    break;
                case "status":
                    Write($"compiling={EditorApplication.isCompiling} failed={EditorUtility.scriptCompilationFailed} playing={EditorApplication.isPlaying}");
                    break;
                case "setup":
                    if (EditorApplication.isPlaying) { Write("stop play mode first"); break; }
                    EditorApplication.ExecuteMenuItem("Tools/Setup Game Scene");
                    Write("setup done");
                    break;
                case "tests":
                    RunTests();
                    break;
                case "play_bright":
                case "play_dark":
                    PlayTest.Start(cmd == "play_bright", Write);
                    break;
                case "mix_report":
                    Write("mix_report:\n" + MixReport.Run());
                    break;
                case "build":
                    Build();
                    break;
                case "netdiag":
                    NetDiag();
                    break;
                case "midi_check":
                    MidiCheck();
                    break;
                case "log_check":
                {
                    string path = Path.Combine(Application.persistentDataPath, "Logs", "sessions.csv");
                    if (!File.Exists(path)) { Write("log_check: 記録なし " + path); break; }
                    var lines = File.ReadAllLines(path, Encoding.UTF8);
                    Write($"log_check: {lines.Length - 1}件 {path}\n" + lines[0] + "\n" + lines[lines.Length - 1]);
                    Write(EmotionComposer.EditorTools.SessionReportWindow.Build(lines));
                    break;
                }
                case "prog_check":
                    ProgCheck();
                    break;
                case "art_assign":
                    Write($"art_assign: SAM {EmotionComposer.EditorTools.SamArtAssigner.Assign(true)} / " +
                          $"ナビ {EmotionComposer.EditorTools.NaviArtAssigner.Assign(true)} / " +
                          $"画面 {EmotionComposer.EditorTools.UiArtAssigner.Assign(true)} 枚を割り当て");
                    break;
                case "sam_assign":
                    Write($"sam_assign: {EmotionComposer.EditorTools.SamArtAssigner.Assign(true)} 枚を割り当て");
                    break;
                case "fit_slots":
                    FitSlots();
                    break;
                case "uiart_check":
                case "uiart_fix":
                    foreach (var guid in AssetDatabase.FindAssets("t:UiArtConfig"))
                    {
                        var a = AssetDatabase.LoadAssetAtPath<ScriptableObject>(AssetDatabase.GUIDToAssetPath(guid));
                        var so = new SerializedObject(a);
                        if (cmd == "uiart_fix")
                        {
                            // 1920 の枠からはみ出していた物を内側へ(タイトルのロゴ・結果画面の左右のパネル)
                            so.FindProperty("titleImageOffset").vector2Value = new Vector2(470f, -160f);
                            // ロゴを 459px → 1910px の画像に差し替えたので、表示の大きさ(約1057px)が変わらないよう倍率を合わせる
                            so.FindProperty("titleImageScale").floatValue = 0.5537f;
                            so.FindProperty("resultSummaryPanel.offset").vector2Value = new Vector2(170f, -20f);
                            so.FindProperty("resultQrArea.offset").vector2Value = new Vector2(-170f, -20f);
                            so.ApplyModifiedPropertiesWithoutUndo();
                            EditorUtility.SetDirty(a);
                            AssetDatabase.SaveAssets();
                            so = new SerializedObject(a);
                        }
                        Write($"{cmd}: titleImageOffset={so.FindProperty("titleImageOffset").vector2Value} scale={so.FindProperty("titleImageScale").floatValue} " +
                              $"summary={so.FindProperty("resultSummaryPanel.offset").vector2Value} qr={so.FindProperty("resultQrArea.offset").vector2Value}");
                    }
                    break;
                case "share_fix":
                    foreach (var guid in AssetDatabase.FindAssets("t:ShareConfig"))
                    {
                        var a = AssetDatabase.LoadAssetAtPath<ScriptableObject>(AssetDatabase.GUIDToAssetPath(guid));
                        var so = new SerializedObject(a);
                        string before = so.FindProperty("tunnelProtocol").stringValue;
                        float beforeRetry = so.FindProperty("tunnelRetryMaxSeconds").floatValue;
                        // 学校のネットワークは UDP(QUIC) が通らないので TCP(http2) に固定する
                        so.FindProperty("tunnelProtocol").stringValue = "http2";
                        so.FindProperty("tunnelRetryMaxSeconds").floatValue = 300f;
                        so.ApplyModifiedPropertiesWithoutUndo();
                        EditorUtility.SetDirty(a);
                        AssetDatabase.SaveAssets();
                        Write($"share_fix: tunnelProtocol {before}→http2, retryMax {beforeRetry}→300");
                    }
                    break;
                case "quit_one_click":
                    foreach (var guid in AssetDatabase.FindAssets("t:GameConfig"))
                    {
                        var a = AssetDatabase.LoadAssetAtPath<ScriptableObject>(AssetDatabase.GUIDToAssetPath(guid));
                        var so = new SerializedObject(a);
                        var p = so.FindProperty("quitConfirmLabel");
                        if (p == null) continue;
                        // 確認の文字を空にする = 「はじめにもどる」を1回押すだけで戻る
                        p.stringValue = "";
                        so.ApplyModifiedPropertiesWithoutUndo();
                        EditorUtility.SetDirty(a);
                        AssetDatabase.SaveAssets();
                        Write("quit_one_click: " + AssetDatabase.GUIDToAssetPath(guid) + " の確認の文字を空にしました");
                    }
                    break;
                case "fit_title":
                    MoveX("Title", "StartButton", 380f);
                    break;
                case "stop":
                    PlayTest.Cancel();
                    EditorApplication.isPlaying = false;
                    Write("stopped");
                    break;
                default:
                    Write("unknown command");
                    break;
            }
        }

        /// <summary>サンプルMIDIを一時的な設定に読み込み、作曲・編曲まで通るか確認する(本物の設定は変えない)</summary>
        /// <summary>
        /// 開発用:Diagnostics~/prog_check/ の MIDI を「書いたまま」のコード進行として読み、結果を書き出す。
        /// ファイル名は t{主音0-11}_s{スケール番号}_{名前}.mid
        /// </summary>
        private static void ProgCheck()
        {
            string dir = Path.Combine(Dir, "prog_check");
            if (!Directory.Exists(dir)) { Write("prog_check: フォルダがありません"); return; }
            foreach (var f in Directory.GetFiles(dir, "*.mid"))
            {
                string n = Path.GetFileNameWithoutExtension(f);
                var parts = n.Split('_');
                int tonic = parts.Length > 0 && parts[0].StartsWith("t") ? int.Parse(parts[0].Substring(1)) : 0;
                int scale = parts.Length > 1 && parts[1].StartsWith("s") ? int.Parse(parts[1].Substring(1)) : 0;
                var o = new EmotionComposer.EditorTools.Midi.MidiImportOptions
                {
                    kind = EmotionComposer.Music.Midi.MidiMaterialKind.Progression,
                    name = n,
                    tonicPc = tonic,
                    scale = (EmotionComposer.Music.Composition.ScaleMode)scale,
                    progressionAsWritten = true,
                };
                var log = new System.Collections.Generic.List<string>();
                var mat = EmotionComposer.EditorTools.Midi.MidiImporter.Convert(File.ReadAllBytes(f), o, null, log);
                Write(EmotionComposer.EditorTools.Midi.MidiImporter.Describe(mat).TrimEnd() + (log.Count > 0 ? "\n  注意: " + string.Join("\n  注意: ", log) : ""));
            }
        }

        private static void MidiCheck()
        {
            const string dir = "Assets/EmotionComposer/MidiSamples";
            var temp = ScriptableObject.CreateInstance<EmotionComposer.Data.ComposerConfig>();
            temp.materials = new EmotionComposer.Music.Composition.MaterialSet();
            foreach (var f in Directory.GetFiles(dir, "*.mid"))
            {
                var o = new EmotionComposer.EditorTools.Midi.MidiImportOptions
                {
                    kind = EmotionComposer.Music.Midi.MidiMaterialConverter.GuessKind(Path.GetFileNameWithoutExtension(f)),
                    name = Path.GetFileNameWithoutExtension(f),
                };
                Write(EmotionComposer.EditorTools.Midi.MidiImporter.ImportFile(f, o, temp));
            }
            var state = new EmotionComposer.Emotion.EmotionState(0.5f, 0.3f, 0.2f, 0.6f, 9, 3, 3, 3);
            var plan = new EmotionComposer.Music.Composition.MusicComposer().Compose(state, 1, 2, null, temp.materials);
            Write("compose: " + plan.description);
            var gains = new float[EmotionComposer.Music.Composition.SongPlan.LayerCount];
            for (int i = 0; i < gains.Length; i++) gains[i] = 1f;
            var sink = new CountSink();
            var arr = new EmotionComposer.Music.Composition.Arranger();
            for (long st = 0; st < 4 * 16; st++) arr.ScheduleStep(plan, st, gains, st * 1000.0, 1000.0, 48000f, sink);
            Write($"arranged 4 bars: {sink.count} notes, melody midi range {sink.lo}-{sink.hi} (patch {(int)plan.melodyPatch})");
            ScriptableObject.DestroyImmediate(temp);
        }

        /// <summary>
        /// 質問画面の Slot1〜9 を、イラスト5枚が 1920 の幅に収まる位置に並べ直し、イラストの大きさも合わせる。
        /// 変えるのは X 位置と SamArt の Picture Scale だけ(Y・大きさ・ほかの物は触らない)。
        /// </summary>
        private static void FitSlots()
        {
            if (EditorApplication.isPlaying) { Write("stop play mode first"); return; }
            float[] xs = { 230f, 412f, 595f, 777f, 960f, 1143f, 1325f, 1508f, 1690f };
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            Transform slots = null;
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name == "Slots" && t.parent != null && t.parent.name == "Question") { slots = t; break; }
                if (slots != null) break;
            }
            if (slots == null) { Write("fit_slots: Slots が見つかりません"); return; }
            var sb = new StringBuilder("fit_slots:");
            for (int i = 0; i < xs.Length; i++)
            {
                var slot = slots.Find("Slot" + (i + 1)) as RectTransform;
                if (slot == null) { sb.Append($" Slot{i + 1}=なし"); continue; }
                Undo.RecordObject(slot, "Fit slots");
                var p = slot.anchoredPosition;
                sb.Append($" Slot{i + 1} {p.x:0}→{xs[i]:0}");
                slot.anchoredPosition = new Vector2(xs[i], p.y);
                EditorUtility.SetDirty(slot);
            }
            foreach (var guid in AssetDatabase.FindAssets("t:SamArtConfig"))
            {
                var art = AssetDatabase.LoadAssetAtPath<EmotionComposer.Data.SamArtConfig>(AssetDatabase.GUIDToAssetPath(guid));
                if (art == null) continue;
                sb.Append($" / pictureScale {art.pictureScale:0.##}→1.1");
                art.pictureScale = 1.1f;
                EditorUtility.SetDirty(art);
            }
            AssetDatabase.SaveAssets();
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
            Write(sb.ToString());
        }

        /// <summary>画面 screen の子 child の X 位置だけを変えてシーンを保存する</summary>
        private static void MoveX(string screen, string child, float x)
        {
            if (EditorApplication.isPlaying) { Write("stop play mode first"); return; }
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            foreach (var root in scene.GetRootGameObjects())
            foreach (var t in root.GetComponentsInChildren<RectTransform>(true))
            {
                if (t.name != child || t.parent == null || t.parent.name != screen) continue;
                Undo.RecordObject(t, "Move X");
                var p = t.anchoredPosition;
                t.anchoredPosition = new Vector2(x, p.y);
                EditorUtility.SetDirty(t);
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
                UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
                Write($"move: {screen}/{child} X {p.x:0}→{x:0}");
                return;
            }
            Write($"move: {screen}/{child} が見つかりません");
        }

        /// <summary>Windows 用にビルドして、エラー・警告・大きさ・時間を記録する(出力先:プロジェクト直下の Builds/Tonic)</summary>
        private static void Build()
        {
            if (EditorApplication.isPlaying) { Write("stop play mode first"); return; }
            // Hierarchy や Inspector で変えたまま保存していない物も、ビルドに入るよう先に保存する
            UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes();
            AssetDatabase.SaveAssets();
            // 作品名(ウィンドウの名前・exe の名前・保存先フォルダ名になる)
            if (PlayerSettings.productName != "Tonic")
            {
                PlayerSettings.productName = "Tonic";
                AssetDatabase.SaveAssets();
            }
            var options = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/EmotionComposer/Scenes/Main.unity" },
                locationPathName = "Builds/Tonic/Tonic.exe",
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(options);
            var sum = report.summary;
            var sb = new StringBuilder();
            sb.AppendLine($"build: {sum.result} errors={sum.totalErrors} warnings={sum.totalWarnings} size={sum.totalSize / (1024 * 1024)}MB time={sum.totalTime.TotalSeconds:0}s path={sum.outputPath}");
            foreach (var step in report.steps)
            {
                foreach (var m in step.messages)
                {
                    if (m.type == LogType.Error || m.type == LogType.Exception || m.type == LogType.Warning)
                        sb.AppendLine($"  [{m.type}] {step.name}: {m.content}");
                }
            }
            string dir = Path.GetDirectoryName(sum.outputPath) ?? "";
            sb.AppendLine("  allow_song_share.bat を同梱: " + File.Exists(Path.Combine(dir, "allow_song_share.bat")));
            sb.AppendLine("  中身: " + string.Join(", ", Array.ConvertAll(Directory.GetFileSystemEntries(dir), Path.GetFileName)));
            Write(sb.ToString());
        }

        /// <summary>スマホから届かないときの調査:ネットワークの種類とファイアウォールの規則を読むだけ(変更しない)</summary>
        private static void NetDiag()
        {
            const string script =
                "[Console]::OutputEncoding = [Text.Encoding]::UTF8;" +
                "Get-NetConnectionProfile | ForEach-Object { 'profile: ' + $_.InterfaceAlias + ' / ' + $_.Name + ' / ' + $_.NetworkCategory };" +
                "Get-NetFirewallProfile | ForEach-Object { 'fw: ' + $_.Name + ' enabled=' + $_.Enabled + ' inbound=' + $_.DefaultInboundAction };" +
                "Get-NetFirewallApplicationFilter | Where-Object { $_.Program -like '*Unity*' } | ForEach-Object { $f = $_; Get-NetFirewallRule -AssociatedNetFirewallApplicationFilter $_ } | Where-Object { $_.Direction -eq 'Inbound' } | ForEach-Object { 'rule: ' + $_.DisplayName + ' enabled=' + $_.Enabled + ' action=' + $_.Action + ' profile=' + $_.Profile + ' program=' + ($_ | Get-NetFirewallApplicationFilter).Program };" +
                "Get-NetFirewallPortFilter -Protocol TCP | Where-Object { $_.LocalPort -eq '8765' } | Get-NetFirewallRule | ForEach-Object { 'portrule: ' + $_.DisplayName + ' action=' + $_.Action + ' profile=' + $_.Profile }";
            var psi = new System.Diagnostics.ProcessStartInfo("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -Command \"" + script.Replace("\"", "\\\"") + "\"")
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
            };
            using (var p = System.Diagnostics.Process.Start(psi))
            {
                string output = p.StandardOutput.ReadToEnd();
                string err = p.StandardError.ReadToEnd();
                p.WaitForExit(30000);
                Write("netdiag:\n" + output + (err.Length > 0 ? "stderr: " + err : ""));
            }
            Write("unity exe: " + System.Diagnostics.Process.GetCurrentProcess().MainModule?.FileName);
        }

        private sealed class CountSink : EmotionComposer.Music.Composition.INoteSink
        {
            public int count, lo = 999, hi = -1;
            public void Schedule(in EmotionComposer.Music.Synth.NoteEvent e)
            {
                count++;
                if (e.patch == 7 || e.patch == 0 || e.patch == 8) { lo = Mathf.Min(lo, (int)e.midi); hi = Mathf.Max(hi, (int)e.midi); }
            }
        }

        private static void RunTests()
        {
            var api = ScriptableObject.CreateInstance<TestRunnerApi>();
            api.RegisterCallbacks(new TestCallbacks(Write));
            api.Execute(new ExecutionSettings(new Filter { testMode = TestMode.EditMode, assemblyNames = new[] { "EmotionComposer.Tests.EditMode" } }));
            Write("tests started");
        }

        private sealed class TestCallbacks : ICallbacks
        {
            private readonly Action<string> _write;
            public TestCallbacks(Action<string> write) { _write = write; }

            public void RunStarted(ITestAdaptor testsToRun) { }

            public void RunFinished(ITestResultAdaptor result)
            {
                _write($"tests finished: passed={result.PassCount} failed={result.FailCount} skipped={result.SkipCount}");
            }

            public void TestStarted(ITestAdaptor test) { }

            public void TestFinished(ITestResultAdaptor result)
            {
                if (!result.HasChildren && result.TestStatus == TestStatus.Failed)
                    _write($"FAILED {result.FullName}: {result.Message}");
            }
        }
    }
}
