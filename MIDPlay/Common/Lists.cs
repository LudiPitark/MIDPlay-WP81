using System;
using System.Text;
using MIDPlay.Shared;
using Windows.Foundation;
using Windows.UI.StartScreen;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;

namespace MIDPlay.Common
{
    /// <summary>Shared list behaviour: loading status text, and the press-and-hold menus.</summary>
    public static class Lists
    {
        /// <summary>Bind a paged source to a ListView, with "loading / no data / error" text.</summary>
        public static void Attach<TSource, TItem>(IncrementalList<TSource, TItem> items, ListView view, TextBlock status)
        {
            status.Text = Lang.T("status.loading");
            items.BusyChanged += (s, busy) =>
            {
                Ui.Busy(busy);
                if (busy) return;
                if (items.Count > 0) status.Text = "";
                else if (status.Text == Lang.T("status.loading")) status.Text = Lang.T("status.no_data");
            };
            items.Failed += (s, message) =>
            {
                string text = Lang.T("status.error") + ": " + message;
                if (items.Count == 0) status.Text = text;
                else Ui.Toast(text);
            };
            view.ItemsSource = items;
        }

        private static FrameworkElement Held(HoldingRoutedEventArgs e)
        {
            if (e.HoldingState != Windows.UI.Input.HoldingState.Started) return null;
            FrameworkElement el = e.OriginalSource as FrameworkElement;
            return el != null && el.DataContext != null ? el : null;
        }

        private static MenuFlyoutItem Item(string key, RoutedEventHandler click)
        {
            MenuFlyoutItem i = new MenuFlyoutItem { Text = Lang.Lower(Lang.T(key)) };
            i.Click += click;
            return i;
        }

        /// <summary>Press-and-hold on a playlist: open, add to favorites, pin to Start.</summary>
        public static void PlaylistMenu(HoldingRoutedEventArgs e, Frame frame)
        {
            FrameworkElement el = Held(e);
            if (el == null) return;
            Playlist p = el.DataContext as Playlist;
            if (p == null) return;
            MenuFlyout m = new MenuFlyout();
            m.Items.Add(Item("playlist.view_tracks", (s, a) => frame.Navigate(typeof(Pages.TracksPage), p.ToJson().Stringify())));
            if (!p.IsCustom)
            {
                m.Items.Add(Item("favorites.add", (s, a) =>
                    Ui.Toast(Lang.T(Store.AddFavorite(p) ? "favorites.status.added" : "favorites.status.already_exists"))));
            }
            m.Items.Add(Item("playlist.pin", (s, a) => PinAsync(p)));
            m.ShowAt(el);
            e.Handled = true;
        }

        /// <summary>Press-and-hold on a track: play, add to queue, add to playlist, details (+ extras).</summary>
        internal static MenuFlyout TrackMenu(HoldingRoutedEventArgs e, out Track track, out FrameworkElement target)
        {
            track = null;
            target = Held(e);
            if (target == null) return null;
            TrackItem item = target.DataContext as TrackItem;
            if (item == null) return null;
            Track t = item.Track;
            track = t;
            MenuFlyout m = new MenuFlyout();
            m.Items.Add(Item("queue.add_to_queue", (s, a) => Player.Enqueue(new[] { t })));
            m.Items.Add(Item("playlist.add_track", async (s, a) => await Ui.AddToPlaylistAsync(t)));
            m.Items.Add(Item("details.title", async (s, a) => await Ui.ShowDetailsAsync(t)));
            e.Handled = true;
            return m;
        }

        public static async void PinAsync(Playlist p)
        {
            StringBuilder id = new StringBuilder("pl");
            foreach (char c in p.Key)
                if (char.IsLetterOrDigit(c) && id.Length < 60) id.Append(c);
            if (SecondaryTile.Exists(id.ToString())) return;
            SecondaryTile tile = new SecondaryTile(id.ToString(), p.Name, p.ToJson().Stringify(),
                new Uri("ms-appx:///Assets/Logo.png"), TileSize.Square150x150);
            tile.VisualElements.ShowNameOnSquare150x150Logo = true;
            await tile.RequestCreateAsync();
        }
    }
}
