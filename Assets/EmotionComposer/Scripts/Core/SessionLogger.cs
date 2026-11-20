using System;
using System.IO;
using System.Text;
using EmotionComposer.Data;
using EmotionComposer.Emotion;
using EmotionComposer.Music.Logging;
using EmotionComposer.Music.Playback;
using UnityEngine;

namespace EmotionComposer.Core
{
    /// <summary>
    /// 1プレイごとに、回答・推定した気持ち・使った素材・「合っているか」の答えを CSV に1行書く。
    /// 結果画面を離れたとき(もう一度遊ぶ)か、ゲームを終えたときに書く。答えなかった場合も書く(合っているか が空欄)。
    /// 置き場所:Application.persistentDataPath/Logs/(Tools/EmotionComposer/合っているかの集計 で見られる)
    /// </summary>
    public sealed class SessionLogger : MonoBehaviour, IGameView
    {
        [SerializeField] private GameFlowController flow;
        [SerializeField] private MusicDirector director;

        private GameConfig _config;
        private SessionRecord _current;
        private bool _reachedResult;

        public static string Folder => Path.Combine(Application.persistentDataPath, "Logs");

        public string FilePath => Path.Combine(Folder, _config != null && !string.IsNullOrWhiteSpace(_config.sessionLogFileName)
            ? _config.sessionLogFileName : "sessions.csv");

        public void Bind(GameEvents events, GameConfig config)
        {
            _config = config;
            events.ScreenChanged += OnScreenChanged;
            events.AnswerConfirmed += OnAnswer;
            events.EmotionUpdated += OnEmotion;
            events.FitRated += OnRated;
        }

        public void Unbind(GameEvents events)
        {
            events.ScreenChanged -= OnScreenChanged;
            events.AnswerConfirmed -= OnAnswer;
            events.EmotionUpdated -= OnEmotion;
            events.FitRated -= OnRated;
        }

        private void OnScreenChanged(GameScreen screen)
        {
            switch (screen)
            {
                case GameScreen.Question:
                    if (_current == null || _reachedResult) Begin();
                    break;
                case GameScreen.Result:
                    if (_current != null)
                    {
                        _reachedResult = true;
                        _current.plan = director != null ? director.CurrentPlan : null;
                        if (flow != null && flow.Estimator != null) _current.baselineSeconds = flow.Estimator.BaselineSeconds;
                    }
                    break;
                case GameScreen.Title:
                    Flush();
                    break;
            }
        }

        private void Begin()
        {
            _current = new SessionRecord
            {
                time = DateTime.Now,
                sessionId = Guid.NewGuid().ToString("N").Substring(0, 8),
            };
            _reachedResult = false;
        }

        private void OnAnswer(AnswerRecord r) => _current?.answers.Add(r);

        private void OnEmotion(EmotionState s)
        {
            if (_current != null) _current.state = s;
        }

        private void OnRated(int rating)
        {
            if (_current != null && _reachedResult) _current.rating = rating;
        }

        private void OnApplicationQuit() => Flush();

        /// <summary>結果画面までたどり着いたプレイを1行書く</summary>
        private void Flush()
        {
            var r = _current;
            _current = null;
            if (r == null || !_reachedResult) return;
            _reachedResult = false;
            if (_config != null && !_config.logSessions) return;
            try
            {
                Directory.CreateDirectory(Folder);
                string path = FilePath;
                var sb = new StringBuilder();
                if (!File.Exists(path)) sb.Append(SessionCsv.Header()).Append("\r\n");
                sb.Append(SessionCsv.Row(r)).Append("\r\n");
                // Excel で文字化けしないよう UTF-8(BOM付き)。追記なので BOM は新しいファイルのときだけ付く
                using (var w = new StreamWriter(path, true, new UTF8Encoding(true))) w.Write(sb.ToString());
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("[Log] 記録を書けませんでした: " + e.Message);
            }
        }
    }
}
