using System;
using System.Collections.Generic;
using MIDPlay.Common;
using MIDPlay.Shared;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Navigation;

namespace MIDPlay.Pages
{
    /// <summary>The play queue: jump to a song, remove, reorder, save as a playlist.</summary>
    public sealed partial class QueuePage : Page
    {
        public QueuePage()
        {
            InitializeComponent();
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            PageTitle.Text = Lang.Lower(Lang.T("player.show_playlist"));
            SaveButton.Label = Lang.T("queue.save_as_playlist");
            Player.Changed += OnChanged;
            OnChanged(null, null);
            if (Player.Index > 0 && TheList.Items.Count > Player.Index) TheList.ScrollIntoView(TheList.Items[Player.Index]);
        }

        protected override void OnNavigatedFrom(NavigationEventArgs e)
        {
            Player.Changed -= OnChanged;
        }

        private void OnChanged(object sender, EventArgs e)
        {
            Brush accent = (Brush)Application.Current.Resources["PhoneAccentBrush"];
            Brush normal = (Brush)Application.Current.Resources["PhoneForegroundBrush"];
            List<QueueRow> rows = new List<QueueRow>();
            IList<Track> q = Player.Queue;
            int cur = Player.Index;
            for (int i = 0; i < q.Count; i++)
            {
                rows.Add(new QueueRow(q[i], i, i == cur ? accent : normal));
            }
            TheList.ItemsSource = rows;
        }

        private void OnItemClick(object sender, ItemClickEventArgs e)
        {
            Player.PlayIndex(((QueueRow)e.ClickedItem).Index);
            Frame.GoBack();
        }

        private void OnHolding(object sender, HoldingRoutedEventArgs e)
        {
            if (e.HoldingState != Windows.UI.Input.HoldingState.Started) return;
            FrameworkElement el = e.OriginalSource as FrameworkElement;
            QueueRow row = el != null ? el.DataContext as QueueRow : null;
            if (row == null) return;
            e.Handled = true;
            int i = row.Index;
            MenuFlyout m = new MenuFlyout();
            Add(m, Lang.T("favorites.remove"), () => Player.RemoveAt(i));
            if (i > 0) Add(m, "↑ " + Lang.T("queue.sort"), () => Player.Move(i, i - 1));
            if (i < Player.Queue.Count - 1) Add(m, "↓ " + Lang.T("queue.sort"), () => Player.Move(i, i + 1));
            Add(m, Lang.T("playlist.add_track"), async () => await Ui.AddToPlaylistAsync(row.Track));
            m.ShowAt(el);
        }

        private static void Add(MenuFlyout m, string text, Action click)
        {
            MenuFlyoutItem i = new MenuFlyoutItem { Text = Lang.Lower(text) };
            i.Click += (s, a) => click();
            m.Items.Add(i);
        }

        private async void OnSave(object sender, RoutedEventArgs e)
        {
            if (!Player.HasQueue) return;
            string name = await Ui.PromptAsync(Lang.T("playlist.name"), "");
            if (name == null) return;
            if (name.Length == 0)
            {
                Ui.Toast(Lang.T("playlist.error.empty_name"));
                return;
            }
            Playlist p = Store.CreateCustomPlaylist(name);
            Store.SetCustomTracks(p, new List<Track>(Player.Queue));
            Ui.Toast(Lang.T("playlist.status.created"));
        }
    }

    public sealed class QueueRow
    {
        internal Track Track { get; private set; }
        public int Index { get; private set; }
        public Brush Brush { get; private set; }

        internal QueueRow(Track t, int index, Brush brush)
        {
            Track = t;
            Index = index;
            Brush = brush;
        }

        public string Name
        {
            get { return (Index + 1) + ". " + Track.Name; }
        }

        public string Subtitle
        {
            get { return Track.Artist; }
        }
    }
}
