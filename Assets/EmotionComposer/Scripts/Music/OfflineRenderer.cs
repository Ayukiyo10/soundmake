using System;
using System.Collections.Generic;
using System.IO;
using EmotionComposer.Music.Composition;
using EmotionComposer.Music.Synth;

namespace EmotionComposer.Music
{
    /// <summary>オフライン書き出しの設定(リアルタイム再生と同じ値を渡す)</summary>
    public sealed class RenderSettings
    {
        public int sampleRate = 48000;
        public int voiceCount = 64;
        public float masterVolume = 0.8f;
        public float delayBeats = 0.75f;
        public float delayFeedback = 0.35f;
        public float delayWet = 0.28f;
        /// <summary>層ごとの音量(MusicConfig.layerVolumes)</summary>
        public float[] layerVolumes;
        /// <summary>エンディングの和音が鳴り終わるまでの余白(秒)</summary>
        public float endingTailSeconds = 4f;
    }

    /// <summary>
    /// 曲を(リアルタイムでなく)一気に計算して波形にする。UnityEngine非依存なので別スレッドでも動く。
    /// リアルタイム再生と同じ SynthEngine・Arranger・SongForm を使うので、聴いた曲と同じ音になる。
    /// ・RenderWithEnding:イントロ → 本編 → 主和音で締めくくる1曲
    /// ・RenderSeamlessLoop:つなぎ目なくループする本編(イントロ・エンディングなし)。
    ///   本編を2周描いて2周目だけを切り出すので、ループの頭に前の周の残響が自然につながる。
    /// </summary>
    public static class OfflineRenderer
    {
        private const int BlockFrames = 1024;

        /// <summary>結果はステレオのインターリーブ(L,R,L,R…)</summary>
        public static float[] RenderWithEnding(SongPlan plan, IReadOnlyList<InstrumentPatch> patches, SongFormSettings form,
            int totalBars, RenderSettings s, Func<float, bool> progress = null)
        {
            totalBars = Math.Max(1, totalBars);
            double spStep = plan.StepSeconds * s.sampleRate;
            long endStep = (long)totalBars * SongPlan.StepsPerBar;
            long endSample = (long)Math.Ceiling(endStep * spStep + s.endingTailSeconds * s.sampleRate);
            return Render(plan, patches, form, s, 0, endStep, true, 0, endSample, progress);
        }

        /// <summary>つなぎ目なくループする本編。結果の長さはちょうど loopBars 小節</summary>
        public static float[] RenderSeamlessLoop(SongPlan plan, IReadOnlyList<InstrumentPatch> patches, SongFormSettings form,
            RenderSettings s, out int loopBars, Func<float, bool> progress = null)
        {
            loopBars = SongForm.SeamlessLoopBars(plan, form);
            double spStep = plan.StepSeconds * s.sampleRate;
            long intro = Math.Max(0, form.introBars) * (long)SongPlan.StepsPerBar;
            long loopSteps = (long)loopBars * SongPlan.StepsPerBar;
            // 本編の1周目(残響を作るための助走)+2周目(切り出す部分)
            long fromStep = intro;
            long toStep = intro + loopSteps * 2;
            long cutStart = (long)Math.Round(loopSteps * spStep);
            long cutEnd = (long)Math.Round(loopSteps * 2 * spStep);
            return Render(plan, patches, form, s, fromStep, toStep, false, cutStart, cutEnd, progress);
        }

        /// <summary>
        /// fromStep〜toStep の範囲を鳴らし、出力の [cutStart, cutEnd) サンプルを返す。
        /// 時刻は fromStep を 0 サンプルとして数える。
        /// </summary>
        private static float[] Render(SongPlan plan, IReadOnlyList<InstrumentPatch> patches, SongFormSettings form, RenderSettings s,
            long fromStep, long toStep, bool ending, long cutStart, long cutEnd, Func<float, bool> progress)
        {
            var engine = new SynthEngine(s.sampleRate, s.voiceCount, 8192);
            engine.SetPatches(patches);
            engine.MasterGain = s.masterVolume * plan.outputGain;
            engine.SetDelay((float)(60.0 / plan.bpm) * s.delayBeats, s.delayFeedback, s.delayWet);

            var sink = new EngineSink { engine = engine };
            var arranger = new Arranger();
            var gains = new float[SongPlan.LayerCount];
            var prevGains = new float[SongPlan.LayerCount];
            double spStep = plan.StepSeconds * s.sampleRate;
            int sectionBars = SongForm.SectionBars(plan);
            float Volume(int i) => s.layerVolumes != null && i < s.layerVolumes.Length ? s.layerVolumes[i] : 1f;

            long total = Math.Max(0, cutEnd - cutStart);
            var output = new float[total * 2];
            var block = new float[BlockFrames * 2];
            long step = fromStep;
            bool endingScheduled = !ending;
            long renderPos = 0; // fromStep を 0 とした時刻

            while (renderPos < cutEnd)
            {
                // このブロックより少し先までの発音を予約する
                long horizon = renderPos + BlockFrames * 2;
                while (step < toStep && (step - fromStep) * spStep < horizon)
                {
                    long bar = step / SongPlan.StepsPerBar;
                    int entered = 0;
                    if (step % SongPlan.StepsPerBar == 0)
                    {
                        Array.Copy(gains, prevGains, gains.Length);
                        SongForm.MaskToGains(SongForm.LayerMaskForBar(bar, form, sectionBars), gains, Volume);
                        for (int i = 0; i < gains.Length; i++) if (prevGains[i] <= 0f && gains[i] > 0f) entered |= 1 << i;
                        if (step == fromStep) entered = 0;
                    }
                    arranger.ScheduleStep(plan, step, gains, (step - fromStep) * spStep, spStep, s.sampleRate, sink, entered);
                    step++;
                }
                if (!endingScheduled && step >= toStep)
                {
                    arranger.ScheduleEnding(plan, (toStep - fromStep) * spStep, spStep, s.sampleRate, sink);
                    endingScheduled = true;
                }

                Array.Clear(block, 0, block.Length);
                engine.Render(block, 2, renderPos);

                // 切り出す範囲だけ出力へ
                long a = Math.Max(renderPos, cutStart), b = Math.Min(renderPos + BlockFrames, cutEnd);
                if (b > a) Array.Copy(block, (a - renderPos) * 2, output, (a - cutStart) * 2, (b - a) * 2);
                renderPos += BlockFrames;

                if (progress != null && !progress(Math.Min(1f, (float)renderPos / cutEnd))) return null; // 中断
            }
            return output;
        }

        private sealed class EngineSink : INoteSink
        {
            public SynthEngine engine;
            public void Schedule(in NoteEvent e) => engine.Schedule(e);
        }

        // ------------------------------------------------------------------
        // WAV
        // ------------------------------------------------------------------

        /// <summary>16bit PCM のWAVとして書き出す(interleaved は -1〜1)</summary>
        public static byte[] ToWav(float[] interleaved, int channels, int sampleRate, bool normalize = true)
        {
            var ms = new MemoryStream(44 + interleaved.Length * 2);
            WriteWav(ms, interleaved, channels, sampleRate, normalize);
            return ms.ToArray();
        }

        /// <summary>
        /// 16bit PCM の WAV を stream に書く(ファイルへ直接書けば、WAV 全体ぶんのメモリを確保しない)。
        /// normalize=true ならピークが 0.95 になるよう音量をそろえる(最大4倍まで)。
        /// </summary>
        public static void WriteWav(Stream stream, float[] interleaved, int channels, int sampleRate, bool normalize = true)
        {
            float peak = 0f;
            foreach (var v in interleaved) peak = Math.Max(peak, Math.Abs(v));
            float gain = normalize && peak > 0.0001f ? Math.Min(1f / peak, 4f) * 0.95f : 1f;

            int dataBytes = interleaved.Length * 2;
            var w = new BinaryWriter(stream);
            w.Write(new[] { (byte)'R', (byte)'I', (byte)'F', (byte)'F' });
            w.Write(36 + dataBytes);
            w.Write(new[] { (byte)'W', (byte)'A', (byte)'V', (byte)'E' });
            w.Write(new[] { (byte)'f', (byte)'m', (byte)'t', (byte)' ' });
            w.Write(16);                       // fmt チャンクの大きさ
            w.Write((short)1);                 // PCM
            w.Write((short)channels);
            w.Write(sampleRate);
            w.Write(sampleRate * channels * 2); // 1秒あたりのバイト数
            w.Write((short)(channels * 2));    // 1サンプル(全チャンネル)のバイト数
            w.Write((short)16);                // ビット数
            w.Write(new[] { (byte)'d', (byte)'a', (byte)'t', (byte)'a' });
            w.Write(dataBytes);
            foreach (var v in interleaved)
            {
                float x = Math.Max(-1f, Math.Min(1f, v * gain));
                w.Write((short)Math.Round(x * 32767f));
            }
            w.Flush();
        }
    }
}
