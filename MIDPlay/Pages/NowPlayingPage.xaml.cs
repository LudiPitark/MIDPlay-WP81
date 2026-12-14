using System;
using System.Collections.Generic;
using MIDPlay.Common;
using MIDPlay.Shared;
using Windows.Media.Playback;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Media.Imaging;
using Windows.UI.Xaml.Navigation;

namespace MIDPlay.Pages
{
    /// <summary>Now playing: cover, title, seek bar; transport controls in the app bar.</summary>
    public sealed partial class NowPlayingPage : Page
    {
        private static readonly int[] SleepMinutes = { 15, 30, 45, 60, 90, 120 };

        private readonly DispatcherTimer ticker = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        private readonly DispatcherTimer seekDelay = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
        private bool updatingSlider;
        private string coverFor;

        public NowPlayingPage()
        {
            InitializeComponent();
            ticker.Tick += (s, e) => UpdateProgress();
            seekDelay.Tick += (s, e) =>
            {
                seekDelay.Stop();
                Player.Seek(TimeSpan.FromSeconds(Seek.Value));
            };
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            AppTitle.Text = Lang.T("menu.now_playing").ToUpper();
            PrevButton.Label = Lang.T("player.previous");
            NextButton.Label = Lang.T("player.next");
            QueueButton.Label = Lang.T("player.show_playlist");
            SleepButton.Label = Lang.Lower(Lang.T("timer.sleep_timer"));
            AddButton.Label = Lang.Lower(Lang.T("playlist.add_track"));
            DetailsButton.Label = Lang.Lower(Lang.T("details.title"));
            StopButton.Label = Lang.Lower(Lang.T("player.stop"));
            Player.Changed += OnChanged;
            Player.Notice += OnNotice;
            OnChanged(null, null);
            ticker.Start();
        }

        protected override void OnNavigatedFrom(NavigationEventArgs e)
        {
            ticker.Stop();
            Player.Changed -= OnChanged;
            Player.Notice -= OnNotice;
        }

        private void OnNotice(object sender, string text)
        {
            Ui.Toast(text);
        }

        private void OnChanged(object sender, EventArgs e)
        {
            Track t = Player.Current;
            TitleText.Text = t != null ? t.Name : Lang.T("player.status.stopped");
            Artist.Text = t != null ? (t.Artist.Length > 0 ? t.Artist : Lang.T("details.unknown_artist")).ToUpper() : "";

            string key = t != null ? t.Image + "|" + t.Name : "";
            if (key != coverFor)
            {
                coverFor = key;
                string url = t != null ? Catalog.ImageUrl(t.Image, 360) : null;
                Cover.Source = url != null ? new BitmapImage(new Uri(url)) : null;
            }

            bool playing = Player.IsPlaying;
            PlayButton.Icon = new SymbolIcon(playing ? Symbol.Pause : Symbol.Play);
            PlayButton.Label = Lang.T(playing ? "player.status.paused" : "player.play");
            ShuffleButton.Label = Lang.Lower(Lang.T("player.shuffle")) + (Store.Shuffle ? ": ✓" : ": –");
            string[] rep = { "–", "1", "∞" };
            RepeatButton.Label = Lang.Lower(Lang.T("player.repeat")) + ": " + rep[Store.Repeat];
            UpdateProgress();
        }

        private void UpdateProgress()
        {
            MediaPlayerState st = Player.State;
            string state;
            switch (st)
            {
                case MediaPlayerState.Playing: state = "player.status.playing"; break;
                case MediaPlayerState.Paused: state = "player.status.paused"; break;
                case MediaPlayerState.Opening:
                case MediaPlayerState.Buffering: state = "player.status.loading"; break;
                default: state = "player.status.stopped"; break;
            }
            string pos = Player.HasQueue ? "   " + (Player.Index + 1) + "/" + Player.Queue.Count : "";
            StateText.Text = Lang.T(state) + pos;

            bool playing = st == MediaPlayerState.Playing;
            if ((PlayButton.Icon as SymbolIcon) != null && ((SymbolIcon)PlayButton.Icon).Symbol != (playing ? Symbol.Pause : Symbol.Play))
            {
                PlayButton.Icon = new SymbolIcon(playing ? Symbol.Pause : Symbol.Play);
                PlayButton.Label = Lang.T(playing ? "player.status.paused" : "player.play");
            }

            TimeSpan dur = Player.Duration;
            Total.Text = Ui.Time(dur.TotalMilliseconds);
            if (!seekDelay.IsEnabled)
            {
                updatingSlider = true;
                Seek.Maximum = Math.Max(1, dur.TotalSeconds);
                Seek.Value = Math.Min(Seek.Maximum, Player.Position.TotalSeconds);
                updatingSlider = false;
                Elapsed.Text = Ui.Time(Player.Position.TotalMilliseconds);
            }
            TimeSpan sleep = Player.SleepRemaining;
            SleepText.Text = sleep > TimeSpan.Zero ? Lang.T("timer.sleep_timer") + ": " + Ui.Time(sleep.TotalMilliseconds) : "";
        }

        private void OnSeekChanged(object sender, RangeBaseValueChangedEventArgs e)
        {
            if (updatingSlider) return;
            // the user is dragging: show the target time, seek once they settle
            Elapsed.Text = Ui.Time(e.NewValue * 1000);
            seekDelay.Stop();
            seekDelay.Start();
        }

        private void OnPrevious(object sender, RoutedEventArgs e)
        {
            Player.Previous();
        }

        private void OnPlayPause(object sender, RoutedEventArgs e)
        {
            Player.TogglePlay();
        }

        private void OnNext(object sender, RoutedEventArgs e)
        {
            Player.Next();
        }

        private void OnQueue(object sender, RoutedEventArgs e)
        {
            Frame.Navigate(typeof(QueuePage));
        }

        private void OnShuffle(object sender, RoutedEventArgs e)
        {
            Player.SetShuffle(!Store.Shuffle);
        }

        private void OnRepeat(object sender, RoutedEventArgs e)
        {
            Player.CycleRepeat();
        }

        private void OnStop(object sender, RoutedEventArgs e)
        {
            Player.Stop();
        }

        private async void OnSleep(object sender, RoutedEventArgs e)
        {
            List<string> choices = new List<string>();
            foreach (int m in SleepMinutes) choices.Add(m + " " + Lang.T("time.minutes").ToLower());
            bool active = Player.SleepRemaining > TimeSpan.Zero;
            if (active) choices.Add(Lang.T("timer.cancel"));
            int i = await Ui.PickAsync(Lang.T("timer.sleep_timer"), choices);
            if (i < 0) return;
            if (i >= SleepMinutes.Length)
            {
                Player.SetSleepTimer(0);
                Ui.Toast(Lang.T("timer.status.cancelled"));
            }
            else
            {
                Player.SetSleepTimer(SleepMinutes[i]);
                Ui.Toast(Lang.T("timer.status.set"));
            }
        }

        private async void OnAddToPlaylist(object sender, RoutedEventArgs e)
        {
            Track t = Player.Current;
            if (t != null) await Ui.AddToPlaylistAsync(t);
        }

        private async void OnDetails(object sender, RoutedEventArgs e)
        {
            Track t = Player.Current;
            if (t != null) await Ui.ShowDetailsAsync(t);
        }
    }
}
