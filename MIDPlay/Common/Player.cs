using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Threading.Tasks;
using MIDPlay.Shared;
using Windows.Foundation.Collections;
using Windows.Media.Playback;
using Windows.Storage;
using Windows.UI.Core;

namespace MIDPlay.Common
{
    /// <summary>
    /// Foreground side of playback: sends commands to the background audio task and exposes the
    /// current state to pages. Raise-on-UI-thread "Changed" event for page refreshes.
    /// </summary>
    public static class Player
    {
        public static event EventHandler Changed;
        public static event EventHandler<string> Notice;

        private static CoreDispatcher dispatcher;
        private static TaskCompletionSource<bool> ready;
        private static List<Track> queue = new List<Track>();

        private static IPropertySet S
        {
            get { return ApplicationData.Current.LocalSettings.Values; }
        }

        /// <summary>Call once from App on the UI thread.</summary>
        public static void Init(CoreDispatcher d)
        {
            dispatcher = d;
            BackgroundMediaPlayer.MessageReceivedFromBackground -= OnMessage;
            BackgroundMediaPlayer.MessageReceivedFromBackground += OnMessage;
            var ignored = ReloadQueueAsync();
        }

        private static bool BackgroundRunning
        {
            get
            {
                object v;
                return S.TryGetValue(Msg.KeyBgRunning, out v) && v is bool && (bool)v;
            }
        }

        /// <summary>Starts the background task if needed and waits (briefly) for it to be ready.</summary>
        private static async Task EnsureBackgroundAsync()
        {
            if (BackgroundRunning) return;
            ready = new TaskCompletionSource<bool>();
            MediaPlayer touch = BackgroundMediaPlayer.Current; // accessing it launches the task
            await Task.WhenAny(ready.Task, Task.Delay(5000));
        }

        private static async void Send(ValueSet v)
        {
            try
            {
                await EnsureBackgroundAsync();
                BackgroundMediaPlayer.SendMessageToBackground(v);
            }
            catch (Exception ex)
            {
                RaiseNotice(ex.Message);
            }
        }

        private static ValueSet Cmd(string cmd)
        {
            ValueSet v = new ValueSet();
            v[Msg.Cmd] = cmd;
            return v;
        }

        private static async void OnMessage(object sender, MediaPlayerDataReceivedEventArgs e)
        {
            object c;
            if (!e.Data.TryGetValue(Msg.Cmd, out c)) return;
            string cmd = c as string;
            if (cmd == Msg.Ready)
            {
                TaskCompletionSource<bool> r = ready;
                if (r != null) r.TrySetResult(true);
                await ReloadQueueAsync();
            }
            else if (cmd == Msg.Changed)
            {
                await ReloadQueueAsync();
            }
            else if (cmd == Msg.SleepFired)
            {
                RaiseNotice(Lang.T("timer.status.expired"));
                RaiseChanged();
            }
            else if (cmd == Msg.Error)
            {
                object m;
                e.Data.TryGetValue("message", out m);
                RaiseNotice(Lang.T("status.error") + (m != null ? ": " + m : ""));
            }
        }

        private static async Task ReloadQueueAsync()
        {
            List<Track> q;
            try
            {
                StorageFile f = await ApplicationData.Current.LocalFolder.GetFileAsync(Msg.QueueFile);
                q = Track.ListFromJson(await FileIO.ReadTextAsync(f));
            }
            catch (FileNotFoundException)
            {
                q = new List<Track>();
            }
            catch (Exception)
            {
                q = null; // e.g. the background task is writing it right now: keep what we have
            }
            await RunOnUi(() =>
            {
                if (q != null) queue = q;
                RaiseChanged();
            });
        }

        private static async Task RunOnUi(Action a)
        {
            if (dispatcher == null || dispatcher.HasThreadAccess) a();
            else await dispatcher.RunAsync(CoreDispatcherPriority.Normal, () => a());
        }

        private static void RaiseChanged()
        {
            var ignored = RunOnUi(() =>
            {
                EventHandler h = Changed;
                if (h != null) h(null, EventArgs.Empty);
            });
        }

        private static void RaiseNotice(string text)
        {
            var ignored = RunOnUi(() =>
            {
                EventHandler<string> h = Notice;
                if (h != null) h(null, text);
            });
        }

        // ------------------------------------------------------------------ state
        internal static IList<Track> Queue
        {
            get { return new ReadOnlyCollection<Track>(queue); }
        }

        public static int Index
        {
            get
            {
                object v;
                int i = S.TryGetValue(Msg.KeyIndex, out v) && v is int ? (int)v : -1;
                return i >= 0 && i < queue.Count ? i : (queue.Count > 0 ? 0 : -1);
            }
        }

        internal static Track Current
        {
            get
            {
                int i = Index;
                return i >= 0 ? queue[i] : null;
            }
        }

        public static bool HasQueue
        {
            get { return queue.Count > 0; }
        }

        /// <summary>Reads the player state without starting the background task.</summary>
        public static MediaPlayerState State
        {
            get
            {
                if (!BackgroundRunning) return MediaPlayerState.Closed;
                try
                {
                    return BackgroundMediaPlayer.Current.CurrentState;
                }
                catch (Exception)
                {
                    return MediaPlayerState.Closed;
                }
            }
        }

        public static bool IsPlaying
        {
            get { return State == MediaPlayerState.Playing; }
        }

        public static TimeSpan Position
        {
            get
            {
                if (!BackgroundRunning) return TimeSpan.Zero;
                try
                {
                    return BackgroundMediaPlayer.Current.Position;
                }
                catch (Exception)
                {
                    return TimeSpan.Zero;
                }
            }
        }

        public static TimeSpan Duration
        {
            get
            {
                if (BackgroundRunning)
                {
                    try
                    {
                        TimeSpan d = BackgroundMediaPlayer.Current.NaturalDuration;
                        if (d.TotalSeconds > 0) return d;
                    }
                    catch (Exception)
                    {
                    }
                }
                Track t = Current;
                return TimeSpan.FromSeconds(t != null ? t.Duration : 0);
            }
        }

        /// <summary>Remaining sleep-timer time, or zero when off.</summary>
        public static TimeSpan SleepRemaining
        {
            get
            {
                object v;
                if (!S.TryGetValue(Msg.KeySleepAt, out v) || !(v is long) || (long)v == 0) return TimeSpan.Zero;
                TimeSpan left = new DateTimeOffset((long)v, TimeSpan.Zero) - DateTimeOffset.UtcNow;
                return left > TimeSpan.Zero ? left : TimeSpan.Zero;
            }
        }

        // ------------------------------------------------------------------ commands
        internal static void PlayList(IList<Track> tracks, int start)
        {
            if (tracks.Count == 0) return;
            List<Track> list = new List<Track>(tracks);
            if (list.Count > Msg.QueueMax) list.RemoveRange(Msg.QueueMax, list.Count - Msg.QueueMax);
            queue = list; // optimistic, so pages update immediately
            S[Msg.KeyIndex] = Math.Min(start, list.Count - 1);
            Store.RecordRecent(new RecentItem(list[Math.Min(start, list.Count - 1)], null));
            ValueSet v = Cmd(Msg.SetQueue);
            v["queue"] = Track.ListToJson(list);
            v["index"] = Math.Min(start, list.Count - 1);
            v["pos"] = 0.0;
            v["play"] = true;
            Send(v);
            RaiseChanged();
        }

        /// <summary>Restore the queue saved by the background task (last session).</summary>
        public static void ResumeSession()
        {
            if (queue.Count == 0) return;
            object p;
            double pos = S.TryGetValue("bg.pos", out p) && p is double ? (double)p : 0;
            ValueSet v = Cmd(Msg.SetQueue);
            v["queue"] = Track.ListToJson(queue);
            v["index"] = Math.Max(0, Index);
            v["pos"] = pos;
            v["play"] = true;
            Send(v);
        }

        internal static void Enqueue(IList<Track> tracks)
        {
            ValueSet v = Cmd(Msg.Enqueue);
            v["queue"] = Track.ListToJson(new List<Track>(tracks));
            Send(v);
            RaiseNotice(Lang.T("queue.added"));
        }

        public static async void TogglePlay()
        {
            if (!HasQueue) return;
            if (!BackgroundRunning)
            {
                ResumeSession();
                return;
            }
            await EnsureBackgroundAsync();
            MediaPlayer p = BackgroundMediaPlayer.Current;
            if (p.CurrentState == MediaPlayerState.Playing) p.Pause();
            else if (p.CurrentState == MediaPlayerState.Paused) p.Play();
            else PlayIndex(Math.Max(0, Index));
        }

        public static void PlayIndex(int i)
        {
            ValueSet v = Cmd(Msg.PlayIndex);
            v["index"] = i;
            Send(v);
        }

        public static void Next()
        {
            Send(Cmd(Msg.Next));
        }

        public static void Previous()
        {
            Send(Cmd(Msg.Previous));
        }

        public static void Stop()
        {
            Send(Cmd(Msg.Stop));
        }

        public static void Seek(TimeSpan to)
        {
            if (!BackgroundRunning) return;
            try
            {
                BackgroundMediaPlayer.Current.Position = to;
            }
            catch (Exception)
            {
            }
        }

        public static void RemoveAt(int i)
        {
            ValueSet v = Cmd(Msg.Remove);
            v["index"] = i;
            Send(v);
        }

        public static void Move(int from, int to)
        {
            ValueSet v = Cmd(Msg.Move);
            v["from"] = from;
            v["to"] = to;
            Send(v);
        }

        public static void SetShuffle(bool on)
        {
            Store.Shuffle = on;
            if (BackgroundRunning) Send(Cmd(Msg.Modes));
            RaiseChanged();
        }

        public static void CycleRepeat()
        {
            Store.Repeat = (Store.Repeat + 1) % 3;
            RaiseChanged();
        }

        public static void SetSleepTimer(int minutes)
        {
            ValueSet v = Cmd(Msg.Sleep);
            v["minutes"] = minutes;
            Send(v);
        }
    }
}
