using EmotionComposer.Music.Composition;
using UnityEngine;

namespace EmotionComposer.Data
{
    /// <summary>
    /// 作曲の調整値と素材集(コード進行・リズム・モチーフ)。
    /// 素材はリストに追加するだけで選ばれる候補になる(合う V/A の範囲を設定する)。
    /// </summary>
    [CreateAssetMenu(fileName = "ComposerConfig", menuName = "EmotionComposer/Composer Config")]
    public sealed class ComposerConfig : ScriptableObject
    {
        [Tooltip("感情→音楽パラメータの対応")]
        public ComposerSettings settings = new ComposerSettings();

        [Tooltip("作曲に使う素材")]
        public MaterialSet materials = new MaterialSet();

        [Tooltip("ドラムMIDIを読み込むときのノート番号と楽器の対応(Tools/MIDI素材の読み込み で使う)")]
        public DrumMap drumMap = new DrumMap();

        [Tooltip("曲を作り直すたびに内容をコンソールに出す(開発用。エディタと Development Build のときだけ)")]
        public bool logPlans = true;
    }
}
