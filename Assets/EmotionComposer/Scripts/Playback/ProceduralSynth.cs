using EmotionComposer.Data;
using EmotionComposer.Music.Synth;
using UnityEngine;

namespace EmotionComposer.Music.Playback
{
    /// <summary>
    /// SynthEngine を Unity のオーディオに接続する。
    /// OnAudioFilterRead(オーディオスレッド)で波形を書き出す。
    /// この中では new もログ出力もしない。
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class ProceduralSynth : MonoBehaviour
    {
        [SerializeField] private InstrumentBank bank;
        [SerializeField] private MusicConfig config;

        private SynthEngine _engine;
        private AudioSource _source;
        private double _sampleRate;
        private int _bankVersion = -1;

        public SynthEngine Engine => _engine;
        public double SampleRate => _sampleRate;

        private void Awake()
        {
            _sampleRate = AudioSettings.outputSampleRate;
            _engine = new SynthEngine((float)_sampleRate, config != null ? config.voiceCount : 64);
            ApplyPatches();
            _engine.MasterGain = 0f;

            // OnAudioFilterRead を確実に呼ばせるため、無音のループクリップを再生しておく
            // (書き込みは上書きなので、クリップの中身は使わない)
            _source = GetComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.loop = true;
            _source.spatialBlend = 0f;
            _source.clip = AudioClip.Create("SynthCarrier", (int)_sampleRate, 2, (int)_sampleRate, false);
            _source.Play();
        }

        private void Update()
        {
            // Inspectorで音色を変えたらすぐ反映(エディタでの調整用)
            if (bank != null && bank.Version != _bankVersion) ApplyPatches();
        }

        private void ApplyPatches()
        {
            if (bank == null || _engine == null) return;
            _engine.SetPatches(bank.Patches);
            _bankVersion = bank.Version;
        }

        private void OnAudioFilterRead(float[] data, int channels)
        {
            var engine = _engine;
            if (engine == null) return;
            // dspTime はこのバッファ先頭の時刻。sequencer も同じ時計で予約している
            long blockStart = (long)(AudioSettings.dspTime * _sampleRate);
            engine.Render(data, channels, blockStart);
        }

        private void OnDestroy()
        {
            if (_source != null) _source.Stop();
            _engine = null;
        }
    }
}
