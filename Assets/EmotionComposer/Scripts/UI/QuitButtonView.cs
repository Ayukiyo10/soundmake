using EmotionComposer.Core;
using EmotionComposer.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EmotionComposer.UI
{
    /// <summary>
    /// 質問画面に「はじめにもどる」ボタンを出す。
    /// シーンは変えずに、結果画面の「もう一度遊ぶ」ボタンを複製して質問画面に置く(見た目をそろえるため)。
    /// 1回目に押すと確認の文字に変わり、もう一度押すとスタート画面へ戻る(押し間違いで消えないように)。
    /// 設定は GameConfig の「質問画面の『はじめにもどる』ボタン」。
    /// </summary>
    public sealed class QuitButtonView : MonoBehaviour
    {
        private GameFlowController _flow;
        private GameConfig _config;
        private Button _button;
        private TMP_Text _label;
        private float _confirmUntil = -1f;
        private bool _created;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            var flow = Object.FindAnyObjectByType<GameFlowController>();
            if (flow != null && flow.GetComponent<QuitButtonView>() == null)
                flow.gameObject.AddComponent<QuitButtonView>();
        }

        private void Start()
        {
            _flow = GetComponent<GameFlowController>();
            _config = _flow != null ? _flow.Config : null;
            if (_flow == null || _config == null || !_config.showQuitButton) return;
            _flow.Events.ScreenChanged += OnScreenChanged;
            Create();
        }

        private void OnDestroy()
        {
            if (_flow != null && _flow.Events != null) _flow.Events.ScreenChanged -= OnScreenChanged;
        }

        private void Create()
        {
            Transform question = null, restart = null;
            foreach (var t in FindObjectsByType<RectTransform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (t.name == "Question" && t.parent != null && t.parent.name == "Screens") question = t;
                if (t.name == "RestartButton" && t.parent != null && t.parent.name == "Result") restart = t;
            }
            if (question == null || restart == null)
            {
                Debug.LogWarning("[QuitButton] 質問画面か「もう一度遊ぶ」ボタンが見つからないので、もどるボタンは出しません");
                return;
            }

            var go = Instantiate(restart.gameObject, question, false);
            go.name = "QuitButton";
            go.SetActive(true);
            // 複製元の「もう一度遊ぶ」の仕組みは持ってこない(見た目だけ使う)
            foreach (var art in go.GetComponentsInChildren<ArtButton>(true)) Destroy(art);

            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.anchoredPosition = _config.quitButtonPosition;
            rt.localScale = restart.localScale * _config.quitButtonScale;

            _button = go.GetComponent<Button>();
            if (_button != null)
            {
                _button.onClick.RemoveAllListeners();
                _button.onClick.AddListener(OnClicked);
                _button.interactable = true;
            }
            _label = go.GetComponentInChildren<TMP_Text>(true);
            if (_label != null)
            {
                // 確認の文字(2行)でもボタンからはみ出さないよう、入りきらないときだけ小さくする
                _label.enableAutoSizing = true;
                _label.fontSizeMax = _label.fontSize;
                _label.fontSizeMin = Mathf.Max(8f, _label.fontSize * 0.4f);
            }
            ResetLabel();
            _created = true;
        }

        private void OnScreenChanged(GameScreen screen) => ResetLabel();

        private void OnClicked()
        {
            if (_flow == null || _flow.CurrentScreen != GameScreen.Question) return;
            bool needConfirm = !string.IsNullOrEmpty(_config.quitConfirmLabel);
            if (needConfirm && Time.unscaledTime > _confirmUntil)
            {
                // 1回目:確認の文字に変える
                _confirmUntil = Time.unscaledTime + _config.quitConfirmSeconds;
                SetLabel(_config.quitConfirmLabel);
                return;
            }
            ResetLabel();
            _flow.ReturnToTitle();
        }

        private void Update()
        {
            if (_created && _confirmUntil > 0f && Time.unscaledTime > _confirmUntil) ResetLabel();
        }

        private void ResetLabel()
        {
            _confirmUntil = -1f;
            if (_config != null) SetLabel(_config.quitButtonLabel);
        }

        private void SetLabel(string text)
        {
            if (_label != null) _label.text = (text ?? "").Replace("\\n", "\n");
        }
    }
}
