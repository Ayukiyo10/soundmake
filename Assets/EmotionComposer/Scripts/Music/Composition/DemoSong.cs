namespace EmotionComposer.Music.Composition
{
    /// <summary>
    /// M3 の動作確認用の固定曲(ハ長調 I–V–vi–IV、96BPM)。
    /// M4 以降は MusicComposer が感情から SongPlan を作る。
    /// </summary>
    public static class DemoSong
    {
        public static SongPlan Create()
        {
            return new SongPlan
            {
                bpm = 96,
                rootMidi = 60,
                mode = ScaleMode.Ionian,
                progression = new[] { 0, 4, 5, 3 },
                flavors = new[] { ChordFlavor.Triad, ChordFlavor.Triad, ChordFlavor.Seventh, ChordFlavor.Ninth },
                kick = "x.......x.x.....",
                snare = "....x.......x...",
                hat = "..o.g.o...o.g.o.",
                bass = "x.....x.x.....f.",
                arpRate = 2,
                melody = new[]
                {
                    // 1小節目 (C)
                    new MotifNote(0, 0, 4, 4), new MotifNote(0, 4, 2, 2, 0.65f), new MotifNote(0, 6, 4, 2, 0.7f),
                    new MotifNote(0, 8, 7, 6), new MotifNote(0, 14, 6, 2, 0.6f),
                    // 2小節目 (G)
                    new MotifNote(1, 0, 2, 4), new MotifNote(1, 4, 0, 4, 0.7f), new MotifNote(1, 8, 4, 8),
                    // 3小節目 (Am)
                    new MotifNote(2, 0, 0, 2), new MotifNote(2, 2, 2, 2, 0.65f), new MotifNote(2, 4, 4, 4),
                    new MotifNote(2, 8, 2, 4, 0.7f), new MotifNote(2, 12, 1, 4, 0.6f),
                    // 4小節目 (F)
                    new MotifNote(3, 0, 2, 6), new MotifNote(3, 6, 1, 2, 0.6f), new MotifNote(3, 8, 0, 4, 0.7f),
                    new MotifNote(3, 12, 4, 4, 0.65f),
                },
                humanizeMs = 0f,
                swing = 0f,
                seed = 12345,
            };
        }
    }
}
