namespace MIDPlay.Shared
{
    /// <summary>
    /// Message protocol between the app (foreground) and the background audio task, sent as
    /// ValueSet { "cmd": one of the constants below, plus arguments }. Shared state that both
    /// sides read lives in ApplicationData LocalSettings / LocalFolder under the keys below.
    /// </summary>
    internal static class Msg
    {
        public const string Cmd = "cmd";

        // foreground -> background
        public const string SetQueue = "setqueue";     // queue: json array, index: int, pos: double ms, play: bool
        public const string Enqueue = "enqueue";       // queue: json array (appended)
        public const string PlayIndex = "playindex";   // index
        public const string Next = "next";
        public const string Previous = "prev";
        public const string Remove = "remove";         // index
        public const string Move = "move";             // from, to
        public const string Modes = "modes";           // re-read shuffle / repeat from settings
        public const string Sleep = "sleep";           // minutes (0 = cancel)
        public const string Stop = "stop";

        // background -> foreground
        public const string Ready = "ready";
        public const string Changed = "changed";       // queue or current track changed (read state)
        public const string SleepFired = "sleepfired";
        public const string Error = "error";           // message

        // shared settings keys
        public const string KeyBgRunning = "bg.running";
        public const string KeyIndex = "bg.index";
        public const string KeyShuffle = "shuffle";
        public const string KeyRepeat = "repeat";       // 0 off, 1 one, 2 all
        public const string KeySleepAt = "bg.sleepAt";  // DateTimeOffset ticks, 0 = off
        public const string QueueFile = "queue.json";

        public const int RepeatOff = 0, RepeatOne = 1, RepeatAll = 2;
        public const int QueueMax = 120;
    }
}
