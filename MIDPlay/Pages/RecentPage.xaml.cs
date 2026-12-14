using System.Collections.Generic;
using MIDPlay.Common;
using MIDPlay.Shared;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;

namespace MIDPlay.Pages
{
    /// <summary>Recently played songs and opened playlists.</summary>
    public sealed partial class RecentPage : Page
    {
        public RecentPage()
        {
            InitializeComponent();
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            PageTitle.Text = Lang.Lower(Lang.T("menu.recent"));
            ClearButton.Label = Lang.T("recent.clear");
            Load();
        }

        private void Load()
        {
            TheList.ItemsSource = new List<RecentItem>(Store.Recent);
            Status.Text = Store.Recent.Count == 0 ? Lang.T("status.no_data") : "";
        }

        private void OnItemClick(object sender, ItemClickEventArgs e)
        {
            RecentItem r = (RecentItem)e.ClickedItem;
            if (r.Track != null)
            {
                Player.PlayList(new List<Track> { r.Track }, 0);
                Frame.Navigate(typeof(NowPlayingPage));
            }
            else
            {
                Frame.Navigate(typeof(TracksPage), r.Folder.ToJson().Stringify());
            }
        }

        private async void OnClear(object sender, RoutedEventArgs e)
        {
            if (!await Ui.ConfirmAsync(Lang.T("recent.confirm.clear"))) return;
            Store.ClearRecent();
            Ui.Toast(Lang.T("recent.status.cleared"));
            Load();
        }
    }
}
