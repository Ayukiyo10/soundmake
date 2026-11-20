using System;
using System.Collections.Generic;
using System.Text;
using EmotionComposer.Data;
using EmotionComposer.Emotion;
using EmotionComposer.Music;
using EmotionComposer.Music.Composition;
using EmotionComposer.Music.Synth;
using UnityEditor;

namespace EmotionComposer.DevTools
{
    /// <summary>
    /// 開発用:層ごとの音量を測る。
    /// いくつかの感情で曲を作り、各層だけを鳴らしたときの大きさ(鳴っている小節の RMS, dB)を
    /// メロディを 0dB として並べる。効果音(決定音)の大きさも測る。
    /// </summary>
    internal static class MixReport
    {
        private const int Sr = 48000; // K特性の係数は 48kHz 用
        private const string MusicConfigPath = "Assets/EmotionComposer/Settings/MusicConfig.asset";
        private const string BankPath = "Assets/EmotionComposer/Settings/InstrumentBank.asset";
        private const string ComposerPath = "Assets/EmotionComposer/Settings/ComposerConfig.asset";

        private static readonly (string name, float v, float a, float d)[] States =
        {
            ("明るい", 0.8f, 0.7f, 0.5f),
            ("暗い", -0.7f, -0.5f, -0.3f),
            ("穏やか", 0.4f, -0.6f, 0.0f),
            ("緊張", -0.5f, 0.75f, 0.4f),
        };

        public static string Run()
        {
            var music = AssetDatabase.LoadAssetAtPath<MusicConfig>(MusicConfigPath);
            var bank = AssetDatabase.LoadAssetAtPath<InstrumentBank>(BankPath);
            var composerConfig = AssetDatabase.LoadAssetAtPath<ComposerConfig>(ComposerPath);
            if (music == null || bank == null || composerConfig == null) return "設定アセットが見つかりません";

            var sb = new StringBuilder();
            sb.AppendLine("layerVolumes=" + string.Join(",", music.layerVolumes));
            var composer = new MusicComposer();
            int n = SongPlan.LayerCount;
            var sum = new double[n];
            var counts = new int[n];

            foreach (var st in States)
            {
                var state = new EmotionState(st.v, st.a, st.d, 0.6f, 9, 3, 3, 3);
                var plan = composer.Compose(state, 12345UL, 67890UL, composerConfig.settings, composerConfig.materials);
                var layerDb = new double[n];
                for (int layer = 0; layer < n; layer++)
                {
                    var vols = new float[n];
                    vols[layer] = music.GetLayerVolume(layer);
                    layerDb[layer] = ActiveRmsDb(Render(plan, bank, music, vols), plan);
                }
                var all = (float[])music.layerVolumes.Clone();
                var mix = Render(plan, bank, music, all);
                double mixDb = ActiveRmsDb(mix, plan);
                float peak = 0f;
                foreach (float x in mix) peak = Math.Max(peak, Math.Abs(x));

                double mel = layerDb[(int)MusicLayer.Melody];
                sb.Append($"{st.name} {plan.mode} {plan.bpm:0}BPM mel={plan.melodyPatch}: mix={mixDb:0.0}dB peak={peak:0.00} |");
                for (int i = 0; i < n; i++)
                {
                    sb.Append($" {(MusicLayer)i}={layerDb[i] - mel:+0.0;-0.0}");
                    if (!double.IsInfinity(layerDb[i]))
                    {
                        sum[i] += layerDb[i] - mel;
                        counts[i]++;
                    }
                }
                sb.AppendLine();
            }

            // 感情ごとの全体の大きさ(K特性)。曲によって大きさがどれだけ違うか
            sb.Append("全体の大きさ(V×A, D=0):");
            foreach (float v in new[] { -0.8f, 0f, 0.8f })
            {
                foreach (float a in new[] { -0.8f, -0.3f, 0.3f, 0.8f })
                {
                    var plan = composer.Compose(new EmotionState(v, a, 0f, 0.6f, 9, 3, 3, 3), 12345UL, 67890UL, composerConfig.settings, composerConfig.materials);
                    double db = ActiveRmsDb(Render(plan, bank, music, (float[])music.layerVolumes.Clone()), plan);
                    sb.Append($" [V{v:+0.0;-0.0} A{a:+0.0;-0.0} {plan.bpm:0}BPM {plan.melodyPatch} {db:0.0}]");
                }
            }
            sb.AppendLine();
            sb.Append("平均(メロディ比):");
            for (int i = 0; i < n; i++) sb.Append($" {(MusicLayer)i}={sum[i] / Math.Max(1, counts[i]):+0.0;-0.0}");
            sb.AppendLine();
            sb.Append(SfxLevels(bank, music));
            return sb.ToString();
        }

        private static float[] Render(SongPlan plan, InstrumentBank bank, MusicConfig music, float[] volumes)
        {
            var settings = new RenderSettings
            {
                sampleRate = Sr,
                voiceCount = music.voiceCount,
                masterVolume = music.masterVolume,
                delayBeats = music.delayBeats,
                delayFeedback = music.delayFeedback,
                delayWet = music.delayWet,
                layerVolumes = volumes,
                endingTailSeconds = 0.5f,
            };
            var form = new SongFormSettings { introBars = 0, introLayers = SongPlan.LayerCount, variation = false };
            return OfflineRenderer.RenderWithEnding(plan, new List<InstrumentPatch>(bank.Patches), form, 8, settings);
        }

        /// <summary>
        /// 聴こえ方に近い大きさ:ITU-R BS.1770 の K特性(高域シェルフ+低域カット)をかけ、
        /// 小節ごとの平均二乗のうち、鳴っている小節(-60dB 以上)を平均する(LKFS に近い値)
        /// </summary>
        private static double ActiveRmsDb(float[] raw, SongPlan plan)
        {
            var data = KWeight(raw);
            int barFrames = (int)(plan.StepSeconds * Sr * SongPlan.StepsPerBar);
            double total = 0;
            int bars = 0;
            for (int start = 0; start + barFrames <= data.Length / 2; start += barFrames)
            {
                double s = 0;
                for (int i = start * 2; i < (start + barFrames) * 2; i++) s += data[i] * data[i];
                double rms = Math.Sqrt(s / (barFrames * 2));
                if (rms < 0.001) continue;
                total += rms * rms;
                bars++;
            }
            return bars == 0 ? double.NegativeInfinity : -0.691 + 10 * Math.Log10(total / bars * 2); // 2ch の和
        }

        private static float[] KWeight(float[] x)
        {
            var y = new float[x.Length];
            for (int ch = 0; ch < 2; ch++)
            {
                // 1段目:高域シェルフ / 2段目:低域カット(48kHz 用の係数)
                double b0 = 1.53512485958697, b1 = -2.69169618940638, b2 = 1.19839281085285, a1 = -1.69065929318241, a2 = 0.73248077421585;
                double c0 = 1.0, c1 = -2.0, c2 = 1.0, e1 = -1.99004745483398, e2 = 0.99007225036621;
                double x1 = 0, x2 = 0, y1 = 0, y2 = 0, z1 = 0, z2 = 0, w1 = 0, w2 = 0;
                for (int i = ch; i < x.Length; i += 2)
                {
                    double s0 = x[i];
                    double s1 = b0 * s0 + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2;
                    x2 = x1; x1 = s0; y2 = y1; y1 = s1;
                    double s2 = c0 * s1 + c1 * z1 + c2 * z2 - e1 * w1 - e2 * w2;
                    z2 = z1; z1 = s1; w2 = w1; w1 = s2;
                    y[i] = (float)s2;
                }
            }
            return y;
        }

        /// <summary>決定音(Pluck)・選択音(Bell)の大きさ(鳴っている間の RMS と ピーク)</summary>
        private static string SfxLevels(InstrumentBank bank, MusicConfig music)
        {
            var sb = new StringBuilder("効果音:");
            foreach (var id in new[] { InstrumentId.Pluck, InstrumentId.Bell })
            {
                const int sr = Sr;
                var engine = new SynthEngine(sr, 16, 1024);
                engine.SetPatches(bank.Patches);
                engine.MasterGain = music.masterVolume;
                for (int i = 0; i < 3; i++)
                {
                    engine.Schedule(new NoteEvent
                    {
                        startSample = i * sr / 12,
                        durationSamples = sr / 2,
                        patch = (int)id,
                        midi = 72 + i * 4,
                        velocity = (id == InstrumentId.Pluck ? 0.8f : 0.4f) * 1.6f, // ゲーム中の決定音/選択音と同じくらい
                    });
                }
                var buf = new float[sr / 2 * 2];
                var block = new float[1024 * 2];
                for (int pos = 0; pos < sr / 2; pos += 1024)
                {
                    Array.Clear(block, 0, block.Length);
                    engine.Render(block, 2, pos);
                    Array.Copy(block, 0, buf, pos * 2, Math.Min(block.Length, buf.Length - pos * 2));
                }
                double s = 0;
                float peak = 0f;
                foreach (float x in buf) peak = Math.Max(peak, Math.Abs(x));
                foreach (float x in KWeight(buf)) s += x * x;
                sb.Append($" {id} K={-0.691 + 10 * Math.Log10(s / buf.Length * 2):0.0}dB peak={peak:0.00}");
            }
            return sb.ToString();
        }
    }
}
