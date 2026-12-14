using System;
using System.Collections.Generic;
using MIDPlay.Common;
using MIDPlay.Shared;
using Windows.System;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Navigation;

namespace MIDPlay.Pages
{
    /// <summary>Search: one box, results in a pivot of playlists / albums / songs.</summary>
    public sealed partial class SearchPage : Page
    {
        private string query = "";
        // which pivot already shows results for the current query
        private readonly string[] shownFor = new string[3];
        private IncrementalList<Track, TrackItem> songs;

        public SearchPage()
        {
            InitializeComponent();
            NavigationCacheMode = NavigationCacheMode.Enabled;
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            Results.Title = "MIDPLAY · " + Lang.T("menu.search").ToUpper();
            PlaylistsItem.Header = Lang.Lower(Lang.T("media.playlist"));
            AlbumsItem.Header = Lang.Lower(Lang.T("media.album"));
            SongsItem.Header = Lang.Lower(Lang.T("media.track"));
            Query.PlaceholderText = Lang.T("search.placeholder");
            if (e.NavigationMode == NavigationMode.New)
            {
                int start = Array.IndexOf(new[] { Store.SearchPlaylist, Store.SearchAlbum, Store.SearchTrack }, Store.SearchType);
                Results.SelectedIndex = Math.Max(0, start);
                Query.Focus(FocusState.Programmatic);
            }
        }

        private void OnQueryKeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key != VirtualKey.Enter) return;
            e.Handled = true;
            string q = Query.Text.Trim();
            if (q.Length == 0)
            {
                Ui.Toast(Lang.T("search.error.empty_keyword"));
                return;
            }
            query = q;
            for (int i = 0; i < shownFor.Length; i++) shownFor[i] = null;
            Results.Focus(FocusState.Programmatic); // hides the keyboard
            RunForCurrentPivot();
        }

        private void OnPivotChanged(object sender, SelectionChangedEventArgs e)
        {
            if (Results.SelectedIndex >= 0)
            {
                Store.SearchType = new[] { Store.SearchPlaylist, Store.SearchAlbum, Store.SearchTrack }[Results.SelectedIndex];
            }
            RunForCurrentPivot();
        }

        private void RunForCurrentPivot()
        {
            int i = Results.SelectedIndex;
            if (query.Length == 0 || i < 0 || shownFor[i] == query) return;
            shownFor[i] = query;
            string q = query;
            if (i == 0)
            {
                var list = new IncrementalList<Playlist, Playlist>(
                    page => Catalog.SearchPlaylistsAsync(q, Store.SearchPlaylist, page), p => p);
                Lists.Attach(list, PlaylistsList, PlaylistsStatus);
                NoResultsText(list, PlaylistsStatus);
            }
            else if (i == 1)
            {
                var list = new IncrementalList<Playlist, Playlist>(
                    page => Catalog.SearchPlaylistsAsync(q, Store.SearchAlbum, page), p => p);
                Lists.Attach(list, AlbumsList, AlbumsStatus);
                NoResultsText(list, AlbumsStatus);
            }
            else
            {
                songs = new IncrementalList<Track, TrackItem>(
                    page => Catalog.SearchTracksAsync(q, page), t => new TrackItem(t));
                Lists.Attach(songs, SongsList, SongsStatus);
                NoResultsText(songs, SongsStatus);
            }
        }

        private static void NoResultsText<TS, TI>(IncrementalList<TS, TI> list, TextBlock status)
        {
            list.BusyChanged += (s, busy) =>
            {
                if (!busy && list.Count == 0 && status.Text == Lang.T("status.no_data"))
                    status.Text = Lang.T("search.status.no_results");
            };
        }

        private void OnPlaylistClick(object sender, ItemClickEventArgs e)
        {
            Frame.Navigate(typeof(TracksPage), ((Playlist)e.ClickedItem).ToJson().Stringify());
        }

        private void OnPlaylistHolding(object sender, HoldingRoutedEventArgs e)
        {
            Lists.PlaylistMenu(e, Frame);
        }

        private List<Track> SongTracks()
        {
            List<Track> list = new List<Track>();
            if (songs != null) foreach (TrackItem i in songs) list.Add(i.Track);
            return list;
        }

        private void OnSongClick(object sender, ItemClickEventArgs e)
        {
            Player.PlayList(SongTracks(), songs.IndexOf((TrackItem)e.ClickedItem));
            Frame.Navigate(typeof(NowPlayingPage));
        }

        private void OnSongHolding(object sender, HoldingRoutedEventArgs e)
        {
            Track t;
            FrameworkElement target;
            MenuFlyout m = Lists.TrackMenu(e, out t, out target);
            if (m != null) m.ShowAt(target);
        }
    }
}
