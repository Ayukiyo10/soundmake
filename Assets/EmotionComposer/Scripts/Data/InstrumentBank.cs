using System.Collections.Generic;
using EmotionComposer.Music.Synth;
using UnityEngine;

namespace EmotionComposer.Data
{
    /// <summary>
    /// 音色の一覧。並び順は InstrumentId と一致させる。
    /// 再生中に Inspector で値を変えると、すぐ音に反映される。
    /// </summary>
    [CreateAssetMenu(fileName = "InstrumentBank", menuName = "EmotionComposer/Instrument Bank")]
    public sealed class InstrumentBank : ScriptableObject
    {
        [SerializeField] private List<InstrumentPatch> patches = new List<InstrumentPatch>();

        /// <summary>Inspectorで変更されるたびに増える(シンセ側が変更を検知するため)</summary>
        public int Version { get; private set; }

        public IReadOnlyList<InstrumentPatch> Patches => patches;

        private void OnValidate() => Version++;

#if UNITY_EDITOR
        public void EditorSetPatches(List<InstrumentPatch> list)
        {
            patches = list;
            Version++;
        }
#endif
    }
}
