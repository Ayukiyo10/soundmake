using EmotionComposer.Core;
using EmotionComposer.Music.Composition;
using EmotionComposer.Music.Synth;
using UnityEngine;

namespace EmotionComposer.Music.Playback
{
    /// <summary>
    /// 効果音を、今鳴っている曲のキーとスケールの音で作って鳴らす(ただのクリック音にしない)。
    /// 音は曲と同じシンセで、dspTime 基準で少しだけ先に予約して鳴らす。
    /// </summary>
    public sealed class SfxGenerator : MonoBehaviour, ISfxPlayer
    {
        [SerializeField] private ProceduralSynth synth;
        [SerializeField] private MusicDirector director;
        [Tooltip("曲が止まっているときに音量を戻すため")]
        [SerializeField] private MusicSequencer sequencer;
        [Tooltip("発音までの余裕(秒)。オーディオのバッファより少し長く")]
        [SerializeField] private float scheduleAheadSeconds = 0.03f;
        [Tooltip("曲の主音から何オクターブ上で鳴らすか")]
        [SerializeField] private int octave = 1;
        [Tooltip("1音の長さ(秒)")]
        [SerializeField] private float noteSeconds = 0.5f;
        [Tooltip("効果音の音量の倍率(音楽に対して)。EffectConfig の velocity にかける")]
        [Range(0f, 4f)] [SerializeField] private float volume = 1.6f;

        public void PlayChime(int degree, int noteCount, float velocity, bool strong, float spacingSeconds)
        {
            var engine = synth != null ? synth.Engine : null;
            if (engine == null) return;
            if (sequencer != null) sequencer.EnsureAudible();

            // 曲が止まっている(タイトルなど)ときはハ長調で鳴らす
            var plan = director != null ? director.CurrentPlan : null;
            int root = (plan != null ? plan.rootMidi : 60) + octave * 12;
            var mode = plan != null ? plan.mode : Music.Composition.ScaleMode.Ionian;

            double sr = synth.SampleRate;
            double start = AudioSettings.dspTime + scheduleAheadSeconds;
            var patch = strong ? InstrumentId.Pluck : InstrumentId.Bell;
            for (int i = 0; i < noteCount; i++)
            {
                var e = new NoteEvent
                {
                    startSample = (long)((start + i * spacingSeconds) * sr),
                    durationSamples = (int)(noteSeconds * sr),
                    patch = (int)patch,
                    midi = MusicTheory.DegreeToMidi(root, mode, degree + i * 2),
                    velocity = Mathf.Clamp01(velocity * (i == noteCount - 1 ? 1f : 0.85f)) * volume,
                };
                engine.Schedule(e);
            }
        }
    }
}
