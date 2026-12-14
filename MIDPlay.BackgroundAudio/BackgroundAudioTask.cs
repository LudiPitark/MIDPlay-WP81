using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MIDPlay.Shared;
using Windows.ApplicationModel.Background;
using Windows.Data.Xml.Dom;
using Windows.Foundation.Collections;
using Windows.Media;
using Windows.Media.Playback;
using Windows.Storage;
using Windows.System.Threading;
using Windows.UI.Notifications;

namespace MIDPlay.BackgroundAudio
{
    /// <summary>
    /// Owns playback: the queue, shuffle/repeat, the sleep timer, the lock-screen / volume-overlay
    /// controls (SystemMediaTransportControls) and the live tile. The app talks to it with messages
    /// (see Shared/Msg.cs) and reads the current queue from LocalFolder\queue.json.
    /// </summary>
    public sealed class BackgroundAudioTask : IBackgroundTask
    {
        private BackgroundTaskDeferral deferral;
        private SystemMediaTransportControls smtc;
        private readonly SemaphoreSlim gate = new SemaphoreSlim(1);
        private List<Track> queue = new List<Track>();
        private List<int> order = new List<int>();
        private int index = -1;
        private int generation;
        private double pendingPosMs;
        private bool pendingPlay;
        private ThreadPoolTimer sleepTimer;
        private readonly Random random = new Random();

        private static IPropertySet Settings
        {
            get { return ApplicationData.Current.LocalSettings.Values; }
        }

        private static MediaPlayer Player
        {
            get { return BackgroundMediaPlayer.Current; }
        }

        public void Run(IBackgroundTaskInstance taskInstance)
        {
            deferral = taskInstance.GetDeferral();

            smtc = SystemMediaTransportControls.GetForCurrentView();
            smtc.IsEnabled = true;
            smtc.IsPlayEnabled = true;
            smtc.IsPauseEnabled = true;
            smtc.IsNextEnabled = true;
            smtc.IsPreviousEnabled = true;
            smtc.ButtonPressed += OnSmtcButton;

            MediaPlayer p = Player;
            p.AutoPlay = false;
            p.MediaOpened += OnMediaOpened;
            p.MediaEnded += OnMediaEnded;
            p.MediaFailed += OnMediaFailed;
            p.CurrentStateChanged += OnStateChanged;
            BackgroundMediaPlayer.MessageReceivedFromForeground += OnMessage;

            taskInstance.Canceled += OnCanceled;
            taskInstance.Task.Completed += OnCompleted;

            Settings[Msg.KeyBgRunning] = true;
            Settings[Msg.KeySleepAt] = 0L;
            var ignored = InitAsync();
        }

        private async Task InitAsync()
        {
            await gate.WaitAsync();
            try
            {
                queue = await LoadQueueAsync();
                object i;
                index = Settings.TryGetValue(Msg.KeyIndex, out i) && i is int ? (int)i : 0;
                if (index >= queue.Count) index = queue.Count - 1;
                RebuildOrder();
            }
            catch (Exception)
            {
                queue = new List<Track>();
                index = -1;
            }
            finally
            {
                gate.Release();
            }
            Send(Msg.Ready, null);
        }

        // ------------------------------------------------------------------ messages
        private async void OnMessage(object sender, MediaPlayerDataReceivedEventArgs e)
        {
            ValueSet m = e.Data;
            object c;
            if (!m.TryGetValue(Msg.Cmd, out c)) return;
            string cmd = c as string;
            await gate.WaitAsync();
            try
            {
                switch (cmd)
                {
                    case Msg.SetQueue:
                        queue = Track.ListFromJson(m["queue"] as string);
                        if (queue.Count > Msg.QueueMax) queue.RemoveRange(Msg.QueueMax, queue.Count - Msg.QueueMax);
                        index = Clamp(Convert.ToInt32(m["index"]));
                        RebuildOrder();
                        await SaveQueueAsync();
                        await PlayCurrentAsync(Convert.ToDouble(m["pos"]), Convert.ToBoolean(m["play"]));
                        break;
                    case Msg.Enqueue:
                        bool wasEmpty = queue.Count == 0;
                        foreach (Track t in Track.ListFromJson(m["queue"] as string))
                        {
                            if (queue.Count >= Msg.QueueMax) break;
                            queue.Add(t);
                        }
                        RebuildOrder();
                        await SaveQueueAsync();
                        if (wasEmpty && queue.Count > 0)
                        {
                            index = 0;
                            await PlayCurrentAsync(0, true);
                        }
                        else
                        {
                            Send(Msg.Changed, null);
                        }
                        break;
                    case Msg.PlayIndex:
                        index = Clamp(Convert.ToInt32(m["index"]));
                        await PlayCurrentAsync(0, true);
                        break;
                    case Msg.Next:
                        await SkipAsync(1);
                        break;
                    case Msg.Previous:
                        await SkipAsync(-1);
                        break;
                    case Msg.Remove:
                        await RemoveAsync(Convert.ToInt32(m["index"]));
                        break;
                    case Msg.Move:
                        await MoveAsync(Convert.ToInt32(m["from"]), Convert.ToInt32(m["to"]));
                        break;
                    case Msg.Modes:
                        RebuildOrder();
                        break;
                    case Msg.Sleep:
                        SetSleep(Convert.ToInt32(m["minutes"]));
                        break;
                    case Msg.Stop:
                        StopPlayback();
                        break;
                }
            }
            catch (Exception ex)
            {
                Send(Msg.Error, ex.Message);
            }
            finally
            {
                gate.Release();
            }
        }

        private static void Send(string cmd, string message)
        {
            try
            {
                ValueSet v = new ValueSet();
                v[Msg.Cmd] = cmd;
                if (message != null) v["message"] = message;
                BackgroundMediaPlayer.SendMessageToForeground(v);
            }
            catch (Exception)
            {
                // no foreground app listening
            }
        }

        // ------------------------------------------------------------------ playback
        private int Clamp(int i)
        {
            if (queue.Count == 0) return -1;
            return Math.Max(0, Math.Min(i, queue.Count - 1));
        }

        private async Task PlayCurrentAsync(double posMs, bool play)
        {
            int gen = ++generation;
            if (index < 0 || index >= queue.Count)
            {
                StopPlayback();
                Send(Msg.Changed, null);
                return;
            }
            Track t = queue[index];
            Settings[Msg.KeyIndex] = index;
            pendingPosMs = posMs;
            pendingPlay = play;
            UpdateSmtc(t);
            UpdateTile(t);
            Send(Msg.Changed, null);

            if (t.Url.Length > 0)
            {
                Player.SetUriSource(new Uri(t.Url));
                return;
            }
            // demo track: synthesise its tune
            StorageFile f = await ToneSynth.FileForAsync(t.Id, t.Duration);
            if (gen != generation) return;
            Player.SetFileSource(f);
        }

        private void OnMediaOpened(MediaPlayer sender, object args)
        {
            if (pendingPosMs > 0)
            {
                try
                {
                    sender.Position = TimeSpan.FromMilliseconds(pendingPosMs);
                }
                catch (Exception)
                {
                }
            }
            pendingPosMs = 0;
            if (pendingPlay) sender.Play();
        }

        private async void OnMediaEnded(MediaPlayer sender, object args)
        {
            await gate.WaitAsync();
            try
            {
                int repeat = RepeatMode();
                if (repeat == Msg.RepeatOne)
                {
                    await PlayCurrentAsync(0, true);
                    return;
                }
                int n = Neighbour(1, repeat == Msg.RepeatAll);
                if (n >= 0)
                {
                    index = n;
                    await PlayCurrentAsync(0, true);
                }
                else
                {
                    smtc.PlaybackStatus = MediaPlaybackStatus.Stopped;
                    Send(Msg.Changed, null);
                }
            }
            finally
            {
                gate.Release();
            }
        }

        private void OnMediaFailed(MediaPlayer sender, MediaPlayerFailedEventArgs args)
        {
            Send(Msg.Error, args.ErrorMessage);
        }

        private void OnStateChanged(MediaPlayer sender, object args)
        {
            switch (sender.CurrentState)
            {
                case MediaPlayerState.Playing:
                    smtc.PlaybackStatus = MediaPlaybackStatus.Playing;
                    break;
                case MediaPlayerState.Paused:
                    smtc.PlaybackStatus = MediaPlaybackStatus.Paused;
                    break;
                case MediaPlayerState.Stopped:
                    smtc.PlaybackStatus = MediaPlaybackStatus.Stopped;
                    break;
                case MediaPlayerState.Closed:
                    smtc.PlaybackStatus = MediaPlaybackStatus.Closed;
                    break;
            }
        }

        private async Task SkipAsync(int dir)
        {
            if (dir < 0 && Player.Position.TotalSeconds > 3)
            {
                Player.Position = TimeSpan.Zero;
                return;
            }
            int n = Neighbour(dir, true);
            if (n < 0) return;
            index = n;
            await PlayCurrentAsync(0, true);
        }

        private async Task RemoveAsync(int i)
        {
            if (i < 0 || i >= queue.Count) return;
            bool current = i == index;
            queue.RemoveAt(i);
            if (i < index) index--;
            RebuildOrder();
            await SaveQueueAsync();
            if (queue.Count == 0)
            {
                index = -1;
                StopPlayback();
                Send(Msg.Changed, null);
            }
            else if (current)
            {
                index = Clamp(index);
                await PlayCurrentAsync(0, Player.CurrentState == MediaPlayerState.Playing);
            }
            else
            {
                Settings[Msg.KeyIndex] = index;
                Send(Msg.Changed, null);
            }
        }

        private async Task MoveAsync(int from, int to)
        {
            if (from < 0 || to < 0 || from >= queue.Count || to >= queue.Count || from == to) return;
            Track cur = index >= 0 ? queue[index] : null;
            Track t = queue[from];
            queue.RemoveAt(from);
            queue.Insert(to, t);
            if (cur != null) index = queue.IndexOf(cur);
            Settings[Msg.KeyIndex] = index;
            RebuildOrder();
            await SaveQueueAsync();
            Send(Msg.Changed, null);
        }

        private void StopPlayback()
        {
            generation++;
            try
            {
                Player.Pause();
                Player.Position = TimeSpan.Zero;
            }
            catch (Exception)
            {
            }
            smtc.PlaybackStatus = MediaPlaybackStatus.Stopped;
        }

        // ------------------------------------------------------------------ shuffle / repeat
        private static bool ShuffleOn()
        {
            object v;
            return Settings.TryGetValue(Msg.KeyShuffle, out v) && v is bool && (bool)v;
        }

        private static int RepeatMode()
        {
            object v;
            return Settings.TryGetValue(Msg.KeyRepeat, out v) && v is int ? (int)v : Msg.RepeatAll;
        }

        private void RebuildOrder()
        {
            order = new List<int>();
            for (int i = 0; i < queue.Count; i++) order.Add(i);
            for (int i = order.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                int tmp = order[i];
                order[i] = order[j];
                order[j] = tmp;
            }
            // the current track goes first so "next" walks through the rest
            if (index >= 0 && index < queue.Count)
            {
                order.Remove(index);
                order.Insert(0, index);
            }
        }

        private int Neighbour(int dir, bool wrap)
        {
            int n = queue.Count;
            if (n == 0) return -1;
            if (ShuffleOn() && order.Count == n)
            {
                int np = order.IndexOf(index) + dir;
                if (np < 0 || np >= n)
                {
                    if (!wrap) return -1;
                    np = (np + n) % n;
                }
                return order[np];
            }
            int ni = index + dir;
            if (ni < 0 || ni >= n)
            {
                if (!wrap) return -1;
                ni = (ni + n) % n;
            }
            return ni;
        }

        // ------------------------------------------------------------------ sleep timer
        private void SetSleep(int minutes)
        {
            if (sleepTimer != null)
            {
                sleepTimer.Cancel();
                sleepTimer = null;
            }
            if (minutes <= 0)
            {
                Settings[Msg.KeySleepAt] = 0L;
                return;
            }
            Settings[Msg.KeySleepAt] = DateTimeOffset.UtcNow.AddMinutes(minutes).UtcTicks;
            sleepTimer = ThreadPoolTimer.CreateTimer(async t =>
            {
                await gate.WaitAsync();
                try
                {
                    sleepTimer = null;
                    Settings[Msg.KeySleepAt] = 0L;
                    StopPlayback();
                }
                finally
                {
                    gate.Release();
                }
                Send(Msg.SleepFired, null);
            }, TimeSpan.FromMinutes(minutes));
        }

        // ------------------------------------------------------------------ lock screen + tile
        private void OnSmtcButton(SystemMediaTransportControls sender, SystemMediaTransportControlsButtonPressedEventArgs args)
        {
            switch (args.Button)
            {
                case SystemMediaTransportControlsButton.Play:
                    Player.Play();
                    break;
                case SystemMediaTransportControlsButton.Pause:
                    Player.Pause();
                    break;
                case SystemMediaTransportControlsButton.Next:
                case SystemMediaTransportControlsButton.Previous:
                    int dir = args.Button == SystemMediaTransportControlsButton.Next ? 1 : -1;
                    var ignored = Task.Run(async () =>
                    {
                        await gate.WaitAsync();
                        try
                        {
                            await SkipAsync(dir);
                        }
                        finally
                        {
                            gate.Release();
                        }
                    });
                    break;
            }
        }

        private void UpdateSmtc(Track t)
        {
            SystemMediaTransportControlsDisplayUpdater u = smtc.DisplayUpdater;
            u.Type = MediaPlaybackType.Music;
            u.MusicProperties.Title = t.Name;
            u.MusicProperties.Artist = t.Artist;
            u.Update();
        }

        private static void UpdateTile(Track t)
        {
            try
            {
                string title = Escape(t.Name), artist = Escape(t.Artist);
                string xml =
                    "<tile><visual version=\"2\">" +
                    "<binding template=\"TileSquare150x150Text02\" fallback=\"TileSquareText02\">" +
                    "<text id=\"1\">" + title + "</text><text id=\"2\">" + artist + "</text></binding>" +
                    "<binding template=\"TileWide310x150Text09\" fallback=\"TileWideText09\">" +
                    "<text id=\"1\">" + title + "</text><text id=\"2\">" + artist + "</text></binding>" +
                    "</visual></tile>";
                XmlDocument doc = new XmlDocument();
                doc.LoadXml(xml);
                TileUpdateManager.CreateTileUpdaterForApplication("App").Update(new TileNotification(doc));
            }
            catch (Exception)
            {
                // the tile is cosmetic
            }
        }

        private static string Escape(string s)
        {
            return (s ?? "").Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");
        }

        // ------------------------------------------------------------------ persistence + lifetime
        private static async Task<List<Track>> LoadQueueAsync()
        {
            try
            {
                StorageFile f = await ApplicationData.Current.LocalFolder.GetFileAsync(Msg.QueueFile);
                return Track.ListFromJson(await FileIO.ReadTextAsync(f));
            }
            catch (Exception)
            {
                return new List<Track>();
            }
        }

        private async Task SaveQueueAsync()
        {
            StorageFile f = await ApplicationData.Current.LocalFolder.CreateFileAsync(
                Msg.QueueFile, CreationCollisionOption.ReplaceExisting);
            await FileIO.WriteTextAsync(f, Track.ListToJson(queue));
            Settings[Msg.KeyIndex] = index;
        }

        private void OnCanceled(IBackgroundTaskInstance sender, BackgroundTaskCancellationReason reason)
        {
            try
            {
                Settings["bg.pos"] = Player.Position.TotalMilliseconds;
                Settings[Msg.KeyIndex] = index;
                Settings[Msg.KeyBgRunning] = false;
                Settings[Msg.KeySleepAt] = 0L;
                if (sleepTimer != null) sleepTimer.Cancel();
                BackgroundMediaPlayer.MessageReceivedFromForeground -= OnMessage;
                smtc.ButtonPressed -= OnSmtcButton;
                BackgroundMediaPlayer.Shutdown();
            }
            catch (Exception)
            {
            }
            if (deferral != null) deferral.Complete();
        }

        private void OnCompleted(BackgroundTaskRegistration sender, BackgroundTaskCompletedEventArgs args)
        {
            Settings[Msg.KeyBgRunning] = false;
            if (deferral != null) deferral.Complete();
        }
    }
}
