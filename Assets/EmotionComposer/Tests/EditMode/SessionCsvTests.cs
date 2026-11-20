using System;
using EmotionComposer.Emotion;
using EmotionComposer.Music.Composition;
using EmotionComposer.Music.Logging;
using NUnit.Framework;

namespace EmotionComposer.Tests
{
    public class SessionCsvTests
    {
        private static SessionRecord Sample(int rating)
        {
            var r = new SessionRecord
            {
                time = new DateTime(2026, 11, 13, 21, 5, 9),
                sessionId = "ab12cd34",
                rating = rating,
                state = new EmotionState(0.5f, -0.25f, 0.125f, 0.6f, 9, 3, 3, 3),
                baselineSeconds = 2.345,
                plan = new SongPlan
                {
                    rootMidi = 62, mode = ScaleMode.Dorian, bpm = 96,
                    progressionName = "進行,A", melodyName = "メロ\"1\"", rhythmName = "ゆったり", bassName = "",
                },
            };
            for (int i = 0; i < 9; i++) r.answers.Add(new AnswerRecord(i, (SamAxis)(i % 3), 5 + i % 4, 1.5 + i));
            return r;
        }

        [Test]
        public void HeaderAndRowHaveSameColumns()
        {
            var header = SessionCsv.ParseLine(SessionCsv.Header());
            var row = SessionCsv.ParseLine(SessionCsv.Row(Sample(4)));
            Assert.AreEqual(SessionCsv.FixedColumns.Length + 9 * 3, header.Count);
            Assert.AreEqual(header.Count, row.Count);
        }

        [Test]
        public void ValuesRoundTrip()
        {
            var header = SessionCsv.ParseLine(SessionCsv.Header());
            var row = SessionCsv.ParseLine(SessionCsv.Row(Sample(4)));
            string Col(string name) => row[header.IndexOf(name)];
            Assert.AreEqual("2026-11-13 21:05:09", Col("日時"));
            Assert.AreEqual("4", Col("合っているか(1-5)"));
            Assert.AreEqual("0.500", Col("快さ"));
            Assert.AreEqual("-0.250", Col("高ぶり"));
            Assert.AreEqual("D", Col("キー"));
            Assert.AreEqual("Dorian", Col("スケール"));
            Assert.AreEqual("96", Col("BPM"));
            Assert.AreEqual("進行,A", Col("コード進行"), "カンマを含む名前も1列に収まる");
            Assert.AreEqual("メロ\"1\"", Col("メロディ"), "引用符も元に戻る");
            Assert.AreEqual("Arousal", Col("Q2の軸"));
            Assert.AreEqual("6", Col("Q2の答え(1-9)"));
            Assert.AreEqual("2.500", Col("Q2の時間(秒)"));
        }

        [Test]
        public void UnansweredRatingIsBlank()
        {
            var header = SessionCsv.ParseLine(SessionCsv.Header());
            var row = SessionCsv.ParseLine(SessionCsv.Row(Sample(0)));
            Assert.AreEqual("", row[header.IndexOf("合っているか(1-5)")]);
        }

        [Test]
        public void Escape()
        {
            Assert.AreEqual("abc", SessionCsv.Escape("abc"));
            Assert.AreEqual("\"a,b\"", SessionCsv.Escape("a,b"));
            Assert.AreEqual("\"a\"\"b\"", SessionCsv.Escape("a\"b"));
            Assert.AreEqual("", SessionCsv.Escape(null));
        }
    }
}
