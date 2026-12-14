using System;
using MIDPlay.Common;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Navigation;

namespace MIDPlay.Pages
{
    /// <summary>All "discover" playlists from the selected service, loaded page by page.</summary>
    public sealed partial class PlaylistsPage : Page
    {
        private IncrementalList<Playlist, Playlist> items;

        public PlaylistsPage()
        {
            InitializeComponent();
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            PageTitle.Text = Lang.Lower(Lang.T("menu.discover_playlists"));
            AppTitle.Text = "MIDPLAY · " + Catalog.ServiceName(Store.Service).ToUpper();
            RefreshButton.Label = Lang.T("status.refresh");
            if (items == null) Reload();
        }

        private void Reload()
        {
            items = new IncrementalList<Playlist, Playlist>(Catalog.HotPlaylistsAsync, p => p);
            Lists.Attach(items, TheList, Status);
        }

        private void OnRefresh(object sender, RoutedEventArgs e)
        {
            Reload();
        }

        private void OnItemClick(object sender, ItemClickEventArgs e)
        {
            Frame.Navigate(typeof(TracksPage), ((Playlist)e.ClickedItem).ToJson().Stringify());
        }

        private void OnHolding(object sender, HoldingRoutedEventArgs e)
        {
            Lists.PlaylistMenu(e, Frame);
        }
    }
}
