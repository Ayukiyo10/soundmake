using EmotionComposer.Core;
using EmotionComposer.Data;
using EmotionComposer.Share;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EmotionComposer.UI
{
    /// <summary>
    /// 完成した曲を受け取るためのQRコードを表示する(結果画面)。
    /// 曲のファイルを作っている間は「準備しています」を出し、できたらQRコードに切り替える。
    /// 結果画面を離れたら隠す。
    /// </summary>
    public sealed class QrCodeView : MonoBehaviour, IGameView
    {
        [SerializeField] private ShareConfig config;
        [Tooltip("QRコードと説明をまとめた部分(表示/非表示を切り替える)")]
        [SerializeField] private GameObject card;
        [SerializeField] private RawImage qrImage;
        [SerializeField] private TMP_Text captionText;
        [Tooltip("QRコードを作っている間、QRコードの場所に出す文字")]
        [SerializeField] private TMP_Text preparingLabel;
        [SerializeField] private TMP_Text hintText;

        private Texture2D _texture;

        /// <summary>今表示しているURL(確認用)</summary>
        public string CurrentUrl { get; private set; }

        public void Bind(GameEvents events, GameConfig gameConfig)
        {
            events.SongShareReady += Show;
            events.SongShareFailed += ShowFailed;
            events.SongShareStatus += ShowStatus;
            events.SongPrepareProgress += OnPrepareProgress;
            events.ScreenChanged += OnScreenChanged;
            CreateTopNote(); // 先に(隠したまま)作っておき、出る前にフォントや大きさがそろうようにする
            Hide();
        }

        public void Unbind(GameEvents events)
        {
            events.SongShareReady -= Show;
            events.SongShareFailed -= ShowFailed;
            events.SongShareStatus -= ShowStatus;
            events.SongPrepareProgress -= OnPrepareProgress;
            events.ScreenChanged -= OnScreenChanged;
        }

        private void OnPrepareProgress(float t)
        {
            if (CurrentUrl != null) return; // もう表示している
            if (card != null) card.SetActive(true);
            if (qrImage != null) qrImage.enabled = false;
            if (captionText != null) captionText.text = config != null ? config.qrCaption : "";
            if (preparingLabel != null)
            {
                string format = config != null ? config.preparingText : "{0}%";
                preparingLabel.text = string.Format(format, Mathf.RoundToInt(Mathf.Clamp01(t) * 100f));
                preparingLabel.gameObject.SetActive(true);
            }
        }

        /// <summary>QRコードを出す前の案内(「インターネットに接続中…」など)を、QRコードの場所に出す</summary>
        private void ShowStatus(string message)
        {
            if (CurrentUrl != null) return;
            if (card != null) card.SetActive(true);
            if (qrImage != null) qrImage.enabled = false;
            if (preparingLabel != null)
            {
                preparingLabel.text = message;
                preparingLabel.gameObject.SetActive(true);
            }
        }

        private void OnScreenChanged(GameScreen screen)
        {
            if (screen != GameScreen.Result) Hide();
        }

        private void Show(string url)
        {
            QrCode qr;
            try
            {
                qr = QrCode.EncodeText(url, config != null ? config.errorCorrection : QrEcc.Medium);
            }
            catch (System.ArgumentException e)
            {
                Debug.LogWarning("[Share] QRコードを作れませんでした: " + e.Message);
                ShowFailed(config != null ? config.unavailableMessage : "");
                return;
            }

            BuildTexture(qr, config != null ? config.quietZone : 4);
            CurrentUrl = url;
            if (qrImage != null)
            {
                qrImage.texture = _texture;
                qrImage.enabled = true;
            }
            if (preparingLabel != null) preparingLabel.gameObject.SetActive(false);
            if (captionText != null) captionText.text = config != null ? config.qrCaption : "";
            if (hintText != null)
            {
                hintText.text = config != null ? config.CurrentHint : "";
                hintText.gameObject.SetActive(!string.IsNullOrEmpty(hintText.text));
            }
            if (card != null) card.SetActive(true);
            ShowTopNote();
            Debug.Log($"[Share] QRコードを表示しました(型番{qr.Version}) 画面={Screen.width}x{Screen.height} 画面内={IsCardOnScreen()}");
        }

        /// <summary>QRコードが画面に収まっているか(確認用)</summary>
        private bool IsCardOnScreen()
        {
            if (card == null) return false;
            var rt = card.transform as RectTransform;
            var canvas = GetComponentInParent<Canvas>();
            if (rt == null || canvas == null) return false;
            var cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            var corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            foreach (var c in corners)
            {
                Vector2 p = RectTransformUtility.WorldToScreenPoint(cam, c);
                if (p.x < 0f || p.y < 0f || p.x > Screen.width || p.y > Screen.height) return false;
            }
            return true;
        }

        private void ShowFailed(string message)
        {
            Hide();
            if (hintText != null && !string.IsNullOrEmpty(message))
            {
                hintText.text = message;
                hintText.gameObject.SetActive(true);
            }
        }

        private void Hide()
        {
            CurrentUrl = null;
            if (card != null) card.SetActive(false);
            if (hintText != null) hintText.gameObject.SetActive(false);
            if (_topNote != null) _topNote.gameObject.SetActive(false);
        }

        // ---- QRカードの上の文(シーンを作り直さなくても使えるよう、下のヒントの文字を複製して作る) ----
        private TMP_Text _topNote;

        private void ShowTopNote()
        {
            string text = config != null ? config.qrTopNote : "";
            if (string.IsNullOrEmpty(text) || card == null || hintText == null)
            {
                if (_topNote != null) _topNote.gameObject.SetActive(false);
                return;
            }
            if (_topNote == null) CreateTopNote();
            if (_topNote == null) return;
            bool wasHidden = !_topNote.gameObject.activeSelf;
            _topNote.text = text;
            _topNote.gameObject.SetActive(true);
            if (wasHidden) TextStyleApplier.RefreshNow();
        }

        private void CreateTopNote()
        {
            if (_topNote != null || card == null || hintText == null) return;
            {
                var go = Instantiate(hintText.gameObject, hintText.transform.parent, false);
                go.name = "QrTopNote";
                _topNote = go.GetComponent<TMP_Text>();
                _topNote.alignment = TextAlignmentOptions.Bottom;
                var rt = _topNote.rectTransform;
                var cardRt = (RectTransform)card.transform;
                rt.pivot = new Vector2(0.5f, 0f);
                rt.sizeDelta = new Vector2(Mathf.Max(cardRt.rect.width + 120f, rt.rect.width), 80f);
                // カードの上端のまん中の、少し上に置く
                Vector3 top = cardRt.TransformPoint(new Vector3(cardRt.rect.center.x, cardRt.rect.yMax, 0f));
                rt.position = top;
                rt.anchoredPosition += new Vector2(0f, 14f);
                _topNote.text = config != null ? config.qrTopNote : "";
                go.SetActive(false);
            }
        }

        private void BuildTexture(QrCode qr, int quiet)
        {
            int n = qr.Size + quiet * 2;
            if (_texture == null || _texture.width != n)
            {
                if (_texture != null) Destroy(_texture);
                _texture = new Texture2D(n, n, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Point, // くっきり拡大する
                    wrapMode = TextureWrapMode.Clamp,
                    name = "SongQr",
                };
            }

            var pixels = new Color32[n * n];
            var black = new Color32(0, 0, 0, 255);
            var white = new Color32(255, 255, 255, 255);
            for (int row = 0; row < n; row++)
            {
                int y = row - quiet;
                for (int col = 0; col < n; col++)
                {
                    int x = col - quiet;
                    // テクスチャは下から上なので上下を反転する
                    pixels[(n - 1 - row) * n + col] = qr[x, y] ? black : white;
                }
            }
            _texture.SetPixels32(pixels);
            _texture.Apply(false);
        }

        private void OnDestroy()
        {
            if (_texture != null) Destroy(_texture);
        }
    }
}
