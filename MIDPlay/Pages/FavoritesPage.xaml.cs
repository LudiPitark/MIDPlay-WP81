using System;
using System.Collections.Generic;
using MIDPlay.Common;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Navigation;

namespace MIDPlay.Pages
{
    /// <summary>Favorite playlists and the user's own playlists.</summary>
    public sealed partial class FavoritesPage : Page
    {
        public FavoritesPage()
        {
            InitializeComponent();
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            PageTitle.Text = Lang.Lower(Lang.T("menu.favorites"));
            NewButton.Label = Lang.T("playlist.create");
            Load();
        }

        private void Load()
        {
            TheList.ItemsSource = new List<Playlist>(Store.Favorites);
            Status.Text = Store.Favorites.Count == 0 ? Lang.T("status.no_data") : "";
        }

        private void OnItemClick(object sender, ItemClickEventArgs e)
        {
            Frame.Navigate(typeof(TracksPage), ((Playlist)e.ClickedItem).ToJson().Stringify());
        }

        private async void OnNew(object sender, RoutedEventArgs e)
        {
            string name = await Ui.PromptAsync(Lang.T("playlist.create"), "");
            if (name == null) return;
            if (name.Length == 0)
            {
                Ui.Toast(Lang.T("playlist.error.empty_name"));
                return;
            }
            Store.CreateCustomPlaylist(name);
            Ui.Toast(Lang.T("playlist.status.created"));
            Load();
        }

        private void OnHolding(object sender, HoldingRoutedEventArgs e)
        {
            if (e.HoldingState != Windows.UI.Input.HoldingState.Started) return;
            FrameworkElement el = e.OriginalSource as FrameworkElement;
            Playlist p = el != null ? el.DataContext as Playlist : null;
            if (p == null) return;
            e.Handled = true;
            int pos = IndexOf(p);

            MenuFlyout m = new MenuFlyout();
            Add(m, Lang.T("player.play"), () => PlayAsync(p));
            if (p.IsCustom) Add(m, Lang.T("playlist.rename"), () => RenameAsync(p));
            Add(m, Lang.T("favorites.remove"), () => RemoveAsync(p));
            if (pos > 0) Add(m, "↑ " + Lang.T("menu.reorder"), () => { Store.MoveFavorite(pos, pos - 1); Load(); });
            if (pos < Store.Favorites.Count - 1) Add(m, "↓ " + Lang.T("menu.reorder"), () => { Store.MoveFavorite(pos, pos + 1); Load(); });
            Add(m, Lang.T("playlist.pin"), () => Lists.PinAsync(p));
            m.ShowAt(el);
        }

        private static int IndexOf(Playlist p)
        {
            for (int i = 0; i < Store.Favorites.Count; i++)
                if (Store.Favorites[i].Key == p.Key) return i;
            return -1;
        }

        private static void Add(MenuFlyout m, string text, Action click)
        {
            MenuFlyoutItem i = new MenuFlyoutItem { Text = Lang.Lower(text) };
            i.Click += (s, a) => click();
            m.Items.Add(i);
        }

        private async void PlayAsync(Playlist p)
        {
            Ui.Busy(true);
            try
            {
                ResultPage<MIDPlay.Shared.Track> r = await Catalog.PlaylistTracksAsync(p);
                if (r.Items.Count == 0)
                {
                    Ui.Toast(Lang.T("status.no_data"));
                    return;
                }
                Player.PlayList(r.Items, 0);
                Frame.Navigate(typeof(NowPlayingPage));
            }
            catch (Exception ex)
            {
                Ui.Toast(Lang.T("status.error") + ": " + ex.Message);
            }
            finally
            {
                Ui.Busy(false);
            }
        }

        private async void RenameAsync(Playlist p)
        {
            string name = await Ui.PromptAsync(Lang.T("playlist.rename"), p.Name);
            if (name == null) return;
            if (name.Length == 0)
            {
                Ui.Toast(Lang.T("playlist.error.empty_name"));
                return;
            }
            Store.RenameFavorite(p, name);
            Ui.Toast(Lang.T("playlist.status.renamed"));
            Load();
        }

        private async void RemoveAsync(Playlist p)
        {
            if (p.IsCustom && Store.CustomTracks(p).Count > 0 &&
                !await Ui.ConfirmAsync(Lang.T("playlist.confirm.delete_with_tracks"))) return;
            Store.RemoveFavorite(p);
            Ui.Toast(Lang.T("favorites.status.removed"));
            Load();
        }
    }
}
