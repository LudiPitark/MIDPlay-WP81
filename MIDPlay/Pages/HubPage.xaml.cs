using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using MIDPlay.Common;
using MIDPlay.Shared;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Navigation;

namespace MIDPlay.Pages
{
    /// <summary>Hub start screen: menu, now playing, discover playlists, recent.</summary>
    public sealed partial class HubPage : Page
    {
        private readonly HubModel model = new HubModel();
        private static bool askedResume;

        public HubPage()
        {
            InitializeComponent();
            NavigationCacheMode = NavigationCacheMode.Required;
            DataContext = model;
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            MenuSection.Header = "";
            NowSection.Header = Lang.Lower(Lang.T("menu.now_playing"));
            DiscoverSection.Header = Lang.Lower(Lang.T("menu.discover_playlists"));
            RecentSection.Header = Lang.Lower(Lang.T("menu.recent"));
            SearchButton.Label = Lang.T("menu.search");
            PlayButton.Label = Lang.T("player.play");
            NowButton.Label = Lang.T("menu.now_playing");
            SettingsButton.Label = Lang.Lower(Lang.T("menu.settings"));
            AboutButton.Label = Lang.Lower(Lang.T("menu.about"));

            model.BuildMenu();
            model.RefreshRecent();
            Player.Changed += OnPlayerChanged;
            Player.Notice += OnNotice;
            OnPlayerChanged(null, null);

            // reload when first shown, or when the service / server / language changed in settings
            if (e.NavigationMode == NavigationMode.New || model.LoadedFor != HubModel.SourceKey) model.LoadDiscover();
            if (e.Parameter as string == "launch" && !askedResume)
            {
                askedResume = true;
                OfferResume();
            }
        }

        protected override void OnNavigatedFrom(NavigationEventArgs e)
        {
            Player.Changed -= OnPlayerChanged;
            Player.Notice -= OnNotice;
        }

        private void OnPlayerChanged(object sender, EventArgs e)
        {
            model.RefreshNow();
            PlayButton.Icon = new SymbolIcon(Player.IsPlaying ? Symbol.Pause : Symbol.Play);
            PlayButton.Label = Lang.T(Player.IsPlaying ? "player.status.paused" : "player.play");
            PlayButton.IsEnabled = Player.HasQueue;
            NowButton.IsEnabled = Player.HasQueue;
        }

        private void OnNotice(object sender, string text)
        {
            Ui.Toast(text);
        }

        private async void OfferResume()
        {
            if (!Store.SaveLastSession || !Player.HasQueue || Player.IsPlaying) return;
            if (await Ui.ConfirmAsync(Lang.T("session.resume_prompt")))
            {
                Player.ResumeSession();
                Frame.Navigate(typeof(NowPlayingPage));
            }
        }

        // ------------------------------------------------------------------ navigation
        private void OnMenuClick(object sender, ItemClickEventArgs e)
        {
            MenuEntry m = (MenuEntry)e.ClickedItem;
            switch (m.Key)
            {
                case "menu.search": Frame.Navigate(typeof(SearchPage)); break;
                case "menu.favorites": Frame.Navigate(typeof(FavoritesPage)); break;
                case "menu.discover_playlists": Frame.Navigate(typeof(PlaylistsPage)); break;
                case "menu.recent": Frame.Navigate(typeof(RecentPage)); break;
                case "menu.settings": Frame.Navigate(typeof(SettingsPage)); break;
                case "menu.about": Frame.Navigate(typeof(SettingsPage), "about"); break;
            }
        }

        private void OnSectionHeaderClick(object sender, HubSectionHeaderClickEventArgs e)
        {
            if (e.Section == NowSection && Player.HasQueue) Frame.Navigate(typeof(NowPlayingPage));
            else if (e.Section == DiscoverSection) Frame.Navigate(typeof(PlaylistsPage));
            else if (e.Section == RecentSection) Frame.Navigate(typeof(RecentPage));
        }

        private void OnNowTapped(object sender, TappedRoutedEventArgs e)
        {
            if (Player.HasQueue) Frame.Navigate(typeof(NowPlayingPage));
        }

        private void OnPlaylistClick(object sender, ItemClickEventArgs e)
        {
            Frame.Navigate(typeof(TracksPage), ((Playlist)e.ClickedItem).ToJson().Stringify());
        }

        private void OnRecentClick(object sender, ItemClickEventArgs e)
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

        private void OnSearch(object sender, RoutedEventArgs e)
        {
            Frame.Navigate(typeof(SearchPage));
        }

        private void OnPlayPause(object sender, RoutedEventArgs e)
        {
            Player.TogglePlay();
        }

        private void OnNowPlaying(object sender, RoutedEventArgs e)
        {
            if (Player.HasQueue) Frame.Navigate(typeof(NowPlayingPage));
        }

        private void OnSettings(object sender, RoutedEventArgs e)
        {
            Frame.Navigate(typeof(SettingsPage));
        }

        private void OnAbout(object sender, RoutedEventArgs e)
        {
            Frame.Navigate(typeof(SettingsPage), "about");
        }
    }

    /// <summary>Bindable state for the hub sections (their content lives in DataTemplates).</summary>
    public sealed class HubModel : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        public ObservableCollection<MenuEntry> Menu { get; private set; }
        public ObservableCollection<Playlist> Discover { get; private set; }
        public ObservableCollection<RecentItem> Recent { get; private set; }

        private string discoverStatus, recentStatus, nowTitle, nowArtist, nowThumb;
        private bool hasNow;
        private int discoverGen;

        public string LoadedFor { get; private set; }

        public static string SourceKey
        {
            get { return Store.Service + "|" + Store.ServerUrl + "|" + Lang.Code; }
        }

        public HubModel()
        {
            Menu = new ObservableCollection<MenuEntry>();
            Discover = new ObservableCollection<Playlist>();
            Recent = new ObservableCollection<RecentItem>();
        }

        public string DiscoverStatus { get { return discoverStatus; } private set { discoverStatus = value; Raise("DiscoverStatus"); } }
        public string RecentStatus { get { return recentStatus; } private set { recentStatus = value; Raise("RecentStatus"); } }
        public string NowTitle { get { return nowTitle; } private set { nowTitle = value; Raise("NowTitle"); } }
        public string NowArtist { get { return nowArtist; } private set { nowArtist = value; Raise("NowArtist"); } }
        public string NowThumb { get { return nowThumb; } private set { nowThumb = value; Raise("NowThumb"); } }
        public bool HasNow { get { return hasNow; } private set { hasNow = value; Raise("HasNow"); } }

        public string NothingText
        {
            get { return Lang.T("player.status.stopped"); }
        }

        private void Raise(string name)
        {
            PropertyChangedEventHandler h = PropertyChanged;
            if (h != null) h(this, new PropertyChangedEventArgs(name));
        }

        public void BuildMenu()
        {
            Menu.Clear();
            string[] keys = { "menu.search", "menu.favorites", "menu.discover_playlists", "menu.recent", "menu.settings", "menu.about" };
            foreach (string k in keys) Menu.Add(new MenuEntry { Key = k, Title = Lang.Lower(Lang.T(k)) });
            Raise("NothingText");
        }

        public void RefreshNow()
        {
            Track t = Player.Current;
            HasNow = t != null;
            NowTitle = t != null ? t.Name : "";
            NowArtist = t != null ? t.Artist : "";
            NowThumb = t != null ? Catalog.ImageUrl(t.Image, 300) : null;
        }

        public void RefreshRecent()
        {
            Recent.Clear();
            int n = 0;
            foreach (RecentItem r in Store.Recent)
            {
                if (n++ >= 6) break;
                Recent.Add(r);
            }
            RecentStatus = Recent.Count == 0 ? Lang.T("status.no_data") : null;
        }

        public async void LoadDiscover()
        {
            int gen = ++discoverGen;
            LoadedFor = SourceKey;
            Discover.Clear();
            DiscoverStatus = Lang.T("status.loading");
            Ui.Busy(true);
            try
            {
                ResultPage<Playlist> p = await Catalog.HotPlaylistsAsync(1);
                if (gen != discoverGen) return;
                int n = 0;
                foreach (Playlist pl in p.Items)
                {
                    if (n++ >= 8) break;
                    Discover.Add(pl);
                }
                DiscoverStatus = Discover.Count == 0 ? Lang.T("status.no_data") : null;
            }
            catch (Exception ex)
            {
                if (gen == discoverGen) DiscoverStatus = Lang.T("status.error") + ": " + ex.Message;
            }
            finally
            {
                Ui.Busy(false);
            }
        }
    }
}
