using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MIDPlay.Common;
using MIDPlay.Shared;
using Windows.Data.Json;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Navigation;

namespace MIDPlay.Pages
{
    /// <summary>The songs of a playlist / album (from the service, or a custom playlist).</summary>
    public sealed partial class TracksPage : Page
    {
        private Playlist playlist;
        private IncrementalList<Track, TrackItem> items;

        public TracksPage()
        {
            InitializeComponent();
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            JsonObject o;
            string arg = e.Parameter as string;
            playlist = arg != null && JsonObject.TryParse(arg, out o) ? Playlist.FromJson(o) : null;
            if (playlist == null)
            {
                if (Frame.CanGoBack) Frame.GoBack();
                return;
            }
            // prefer our stored copy (the name may have been renamed)
            foreach (Playlist f in Store.Favorites)
                if (f.Key == playlist.Key) playlist = f;

            AppTitle.Text = (playlist.IsCustom ? "MIDPLAY" : "MIDPLAY · " + Catalog.ServiceName(Store.Service).ToUpper());
            PageTitle.Text = Lang.Lower(playlist.Name);
            PlayAllButton.Label = Lang.T("player.play");
            ShuffleAllButton.Label = Lang.T("player.shuffle");
            QueueAllButton.Label = Lang.T("queue.add_all_to_queue");
            FavoriteButton.Label = Lang.T("favorites.add");
            FavoriteButton.Visibility = playlist.IsCustom ? Visibility.Collapsed : Visibility.Visible;
            PinButton.Label = Lang.Lower(Lang.T("playlist.pin"));
            RefreshButton.Label = Lang.Lower(Lang.T("status.refresh"));

            if (e.NavigationMode == NavigationMode.New) Store.RecordRecent(new RecentItem(null, playlist));
            if (items == null || playlist.IsCustom) Reload();
        }

        private void Reload()
        {
            Playlist p = playlist;
            items = new IncrementalList<Track, TrackItem>(
                page => page > 1 ? Task.FromResult(new ResultPage<Track>(new List<Track>(), false)) : Catalog.PlaylistTracksAsync(p),
                t => new TrackItem(t));
            Lists.Attach(items, TheList, Status);
        }

        private List<Track> Tracks()
        {
            List<Track> list = new List<Track>();
            foreach (TrackItem i in items) list.Add(i.Track);
            return list;
        }

        private void OnItemClick(object sender, ItemClickEventArgs e)
        {
            Player.PlayList(Tracks(), items.IndexOf((TrackItem)e.ClickedItem));
            Frame.Navigate(typeof(NowPlayingPage));
        }

        private void OnPlayAll(object sender, RoutedEventArgs e)
        {
            if (items == null || items.Count == 0) return;
            Player.SetShuffle(false);
            Player.PlayList(Tracks(), 0);
            Frame.Navigate(typeof(NowPlayingPage));
        }

        private void OnShuffleAll(object sender, RoutedEventArgs e)
        {
            if (items == null || items.Count == 0) return;
            Player.SetShuffle(true);
            Player.PlayList(Tracks(), new Random().Next(items.Count));
            Frame.Navigate(typeof(NowPlayingPage));
        }

        private void OnQueueAll(object sender, RoutedEventArgs e)
        {
            if (items != null && items.Count > 0) Player.Enqueue(Tracks());
        }

        private void OnFavorite(object sender, RoutedEventArgs e)
        {
            Ui.Toast(Lang.T(Store.AddFavorite(playlist) ? "favorites.status.added" : "favorites.status.already_exists"));
        }

        private void OnPin(object sender, RoutedEventArgs e)
        {
            Lists.PinAsync(playlist);
        }

        private void OnRefresh(object sender, RoutedEventArgs e)
        {
            Reload();
        }

        private void OnHolding(object sender, HoldingRoutedEventArgs e)
        {
            Track t;
            FrameworkElement target;
            MenuFlyout m = Lists.TrackMenu(e, out t, out target);
            if (m == null) return;
            if (playlist.IsCustom)
            {
                List<Track> all = Tracks();
                int pos = all.FindIndex(x => x.IsSame(t));
                AddItem(m, "favorites.remove", () =>
                {
                    Store.RemoveFromCustom(playlist, t);
                    Ui.Toast(Lang.T("playlist.status.track_removed"));
                    Reload();
                });
                if (pos > 0) AddItem(m, "↑ " + Lang.T("queue.sort"), () => MoveTrack(all, pos, pos - 1));
                if (pos >= 0 && pos < all.Count - 1) AddItem(m, "↓ " + Lang.T("queue.sort"), () => MoveTrack(all, pos, pos + 1));
            }
            m.ShowAt(target);
        }

        private void MoveTrack(List<Track> all, int from, int to)
        {
            Track t = all[from];
            all.RemoveAt(from);
            all.Insert(to, t);
            Store.SetCustomTracks(playlist, all);
            Reload();
        }

        private static void AddItem(MenuFlyout m, string keyOrText, Action click)
        {
            string text = keyOrText.Contains(".") && !keyOrText.Contains(" ") ? Lang.T(keyOrText) : keyOrText;
            MenuFlyoutItem i = new MenuFlyoutItem { Text = Lang.Lower(text) };
            i.Click += (s, a) => click();
            m.Items.Add(i);
        }
    }
}
