using System.Collections;
using System.Collections.Generic;
using EmotionComposer.Data;
using EmotionComposer.Emotion;
using UnityEngine;

namespace EmotionComposer.Core
{
    /// <summary>
    /// ゲーム全体の流れ(タイトル→キャラクターの説明→質問×9→作曲演出→結果)を管理する。
    /// 各要素とは GameEvents を通してだけやり取りする。
    /// </summary>
    public sealed class GameFlowController : MonoBehaviour
    {
        [SerializeField] private QuestionDatabase questions;
        [SerializeField] private GameConfig config;
        [SerializeField] private EmotionConfig emotionConfig;
        [Tooltip("質問の前のキャラクターの台詞。空(または台詞が0行)なら説明を飛ばす")]
        [SerializeField] private DialogueConfig intro;
        [Tooltip("この下にある IGameView を自動で接続する")]
        [SerializeField] private Transform[] viewRoots;

        private readonly List<IGameView> _views = new List<IGameView>();
        private static readonly List<IGameView> TempViews = new List<IGameView>();
        private GameEvents _events;
        private EmotionEstimator _estimator;
        private GameScreen _screen = GameScreen.None;
        private int _index;
        private double _shownAt;
        private double _acceptAfter;
        private Coroutine _composeRoutine;
        private Coroutine _nextRoutine;
        private bool _waitingNext;
        private float _lastInputTime;
        private IdleInput _idleInput;

        /// <summary>他のシステムが購読するためのイベントハブ</summary>
        public GameEvents Events => _events;
        public GameScreen CurrentScreen => _screen;
        public GameConfig Config => config;
        /// <summary>現在の推定器(読み取り用。作曲やデバッグで参照する)</summary>
        public EmotionEstimator Estimator => _estimator;

        private void Awake()
        {
            if (config != null)
            {
                QualitySettings.vSyncCount = config.vSyncCount;
                Application.targetFrameRate = config.targetFrameRate;
            }
            _events = new GameEvents();
            _estimator = new EmotionEstimator(emotionConfig != null ? emotionConfig.settings : new EstimatorSettings());

            _views.Clear();
            if (viewRoots != null)
            {
                foreach (var root in viewRoots)
                {
                    if (root == null) continue;
                    // GetComponentsInChildren(list) は渡したリストを毎回クリアするので、一時リスト経由で足す
                    root.GetComponentsInChildren(true, TempViews);
                    _views.AddRange(TempViews);
                }
            }
            foreach (var v in _views) v.Bind(_events, config);

            _events.StartRequested += OnStartRequested;
            _events.IntroFinishRequested += OnIntroFinishRequested;
            _events.ConfirmRequested += OnConfirmRequested;
            _events.RestartRequested += OnRestartRequested;
        }

        private void OnDestroy()
        {
            if (_events == null) return;
            _events.StartRequested -= OnStartRequested;
            _events.IntroFinishRequested -= OnIntroFinishRequested;
            _events.ConfirmRequested -= OnConfirmRequested;
            _events.RestartRequested -= OnRestartRequested;
            foreach (var v in _views)
            {
                if (v is Object o && o == null) continue;
                v.Unbind(_events);
            }
        }

        private void Start()
        {
            SetScreen(GameScreen.Title);
        }

        private void Update()
        {
            if (_idleInput == null) _idleInput = new IdleInput();
            float now = Time.unscaledTime;
            // 対象外の画面や、何か操作があったときは時計を戻す
            if (config == null || config.idleReturnSeconds <= 0f || (config.idleReturnScreens & _screen) == 0 || _idleInput.AnyActivity())
            {
                _lastInputTime = now;
                return;
            }
            if (now - _lastInputTime < config.idleReturnSeconds) return;

            // 途中でやめた人がいたら、次の人のためにスタート画面へ戻す
            Debug.Log($"[GameFlow] {config.idleReturnSeconds:0}秒操作がなかったので、{_screen} からスタート画面に戻します");
            _lastInputTime = now;
            ReturnToTitle();
        }

        /// <summary>
        /// 会話・質問の途中からスタート画面へ戻る(「はじめにもどる」ボタンと放置のとき)。
        /// それまでの回答・推定した気持ち・音楽の重なりはすべて消して、次の人が最初から始められる状態にする。
        /// 作曲中と結果画面からは戻さない(結果画面は「もう一度遊ぶ」で戻る)。
        /// </summary>
        public void ReturnToTitle()
        {
            if (_screen != GameScreen.Intro && _screen != GameScreen.Question) return;
            if (_nextRoutine != null) { StopCoroutine(_nextRoutine); _nextRoutine = null; }
            if (_composeRoutine != null) { StopCoroutine(_composeRoutine); _composeRoutine = null; }
            _waitingNext = false;
            _index = 0;
            _estimator.Reset();
            _events.RaiseSeedsUpdated(0, 0);
            _events.RaiseEmotionUpdated(_estimator.Current);
            _events.RaiseLayerCountChanged(0);
            SetScreen(GameScreen.Title);
        }

        private void SetScreen(GameScreen screen)
        {
            _screen = screen;
            _events.RaiseScreenChanged(screen);
        }

        private void OnStartRequested()
        {
            if (_screen != GameScreen.Title) return;
            if (questions == null || questions.Count == 0)
            {
                Debug.LogError("[GameFlowController] 質問データが設定されていません。");
                return;
            }

            if (intro != null && intro.HasLines) SetScreen(GameScreen.Intro);
            else BeginQuestions();
        }

        private void OnIntroFinishRequested()
        {
            if (_screen != GameScreen.Intro) return;
            BeginQuestions();
        }

        private void BeginQuestions()
        {
            _estimator.Reset();
            _index = 0;
            _waitingNext = false;
            _events.RaiseSeedsUpdated(0, 0);
            _events.RaiseEmotionUpdated(_estimator.Current);
            _events.RaiseLayerCountChanged(0);
            SetScreen(GameScreen.Question);
            PresentQuestion(_index);
        }

        private void PresentQuestion(int index)
        {
            var entry = questions.Get(index);
            var ctx = new QuestionContext(index, questions.Count, entry, questions.GetAxis(entry.axis));
            _shownAt = Time.realtimeSinceStartupAsDouble;
            _events.RaiseQuestionPresented(ctx);
        }

        private void OnConfirmRequested(int value)
        {
            if (_screen != GameScreen.Question) return;
            double now = Time.realtimeSinceStartupAsDouble;
            if (now < _acceptAfter || _waitingNext) return; // 連打対策・演出中
            if (value < EmotionMath.MinAnswer || value > EmotionMath.MaxAnswer) return;

            var entry = questions.Get(_index);
            var record = new AnswerRecord(_index, entry.axis, value, now - _shownAt);
            var state = _estimator.AddAnswer(record);

            if (emotionConfig != null && emotionConfig.logEachAnswer && (Application.isEditor || Debug.isDebugBuild))
            {
                Debug.Log($"[Emotion] Q{_index + 1} {record.Axis}={record.Value} ({record.Seconds:0.00}s) → " +
                          $"{state}  基準={_estimator.BaselineSeconds:0.00}s  ラベル={_estimator.CurrentLabel.Name}  seed={_estimator.Seed:X16}");
            }

            _events.RaiseAnswerConfirmed(record);
            _events.RaiseSeedsUpdated(AnswerSeed.Compute(_estimator.Answers, 1), _estimator.Seed);
            _events.RaiseEmotionUpdated(state);
            _events.RaiseLayerCountChanged(_index + 1);

            _acceptAfter = now + config.confirmCooldown;
            _index++;
            _waitingNext = true;
            if (_nextRoutine != null) StopCoroutine(_nextRoutine);
            _nextRoutine = StartCoroutine(NextAfterDelay());
        }

        /// <summary>決定の演出を見せる間を空けてから、次の問題(または作曲演出)へ進む</summary>
        private IEnumerator NextAfterDelay()
        {
            float delay = Mathf.Max(0f, config.nextQuestionDelay);
            if (delay > 0f) yield return new WaitForSecondsRealtime(delay);
            _waitingNext = false;
            _nextRoutine = null;
            if (_screen != GameScreen.Question) yield break;
            if (_index < questions.Count)
            {
                PresentQuestion(_index);
            }
            else
            {
                // 最後の回答の演出(音符が飛んでバーが伸びる)を見届けてから作曲の画面へ
                float waited = 0f;
                if (_events.BusyEffects > 0)
                {
                    _waitingNext = true;
                    while (_events.BusyEffects > 0 && waited < 4f && _screen == GameScreen.Question)
                    {
                        waited += Time.unscaledDeltaTime;
                        yield return null;
                    }
                    yield return new WaitForSecondsRealtime(0.4f); // バーが伸びきるまで少し待つ
                    _waitingNext = false;
                    if (_screen != GameScreen.Question) yield break;
                }
                if (_composeRoutine != null) StopCoroutine(_composeRoutine);
                _composeRoutine = StartCoroutine(ComposeRoutine());
            }
        }

        private IEnumerator ComposeRoutine()
        {
            SetScreen(GameScreen.Composing);
            float duration = Mathf.Max(0.01f, config.composeDuration);
            float t = 0f;
            while (t < duration)
            {
                _events.RaiseComposeProgress(t / duration);
                yield return null;
                t += Time.deltaTime;
            }
            _events.RaiseComposeProgress(1f);
            _composeRoutine = null;
            SetScreen(GameScreen.Result);
        }

        private void OnRestartRequested()
        {
            if (_screen != GameScreen.Result) return;
            SetScreen(GameScreen.Title);
        }
    }
}
