using System;
using System.Collections.Generic;
using MIDPlay.Common;
using Windows.ApplicationModel;
using Windows.System;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Navigation;

namespace MIDPlay.Pages
{
    /// <summary>Settings and about, as a two-item pivot.</summary>
    public sealed partial class SettingsPage : Page
    {
        private bool loading;

        public SettingsPage()
        {
            InitializeComponent();
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            loading = true;
            SettingsItem.Header = Lang.Lower(Lang.T("menu.settings"));
            AboutItem.Header = Lang.Lower(Lang.T("menu.about"));

            ServiceBox.Header = Lang.T("settings.service");
            List<string> services = new List<string>();
            foreach (string s in Catalog.Services) services.Add(Catalog.ServiceName(s));
            ServiceBox.ItemsSource = services;
            ServiceBox.SelectedIndex = Math.Max(0, Array.IndexOf(Catalog.Services, Store.Service));

            ServerBox.Header = Lang.T("settings.server");
            ServerBox.Text = Store.ServerUrl;

            LanguageBox.Header = Lang.T("settings.language");
            List<string> langs = new List<string>();
            foreach (string c in Lang.Codes) langs.Add(Lang.T("language." + c));
            LanguageBox.ItemsSource = langs;
            LanguageBox.SelectedIndex = Math.Max(0, Array.IndexOf(Lang.Codes, Store.Language));

            QualityBox.Header = Lang.T("settings.audio_quality");
            QualityBox.ItemsSource = Store.Qualities;
            QualityBox.SelectedIndex = Math.Max(0, Array.IndexOf(Store.Qualities, Store.Quality));

            SessionSwitch.Header = Lang.T("settings.save_last_session");
            SessionSwitch.IsOn = Store.SaveLastSession;
            ThumbsSwitch.Header = Lang.T("settings.load_thumbnails");
            ThumbsSwitch.IsOn = Store.Thumbnails;
            ThemeNote.Text = Lang.T("settings.theme_note");

            PackageVersion v = Package.Current.Id.Version;
            VersionText.Text = v.Major + "." + v.Minor + "." + v.Build;
            AboutText.Text = Lang.T("about.text") + "\n\n"
                + Lang.T("settings.service") + ": " + Catalog.ServiceName(Store.Service) + "\n"
                + Store.ServerUrl + "\n\nMIT License\nhttps://github.com/phd051199/MIDPlay";

            if (e.NavigationMode == NavigationMode.New && e.Parameter as string == "about") ThePivot.SelectedIndex = 1;
            loading = false;
        }

        private static void Saved()
        {
            Ui.Toast(Lang.T("settings.status.saved"));
        }

        private void OnServiceChanged(object sender, SelectionChangedEventArgs e)
        {
            if (loading || ServiceBox.SelectedIndex < 0) return;
            Store.Service = Catalog.Services[ServiceBox.SelectedIndex];
            Saved();
        }

        private void OnServerKeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key == VirtualKey.Enter) Focus(FocusState.Programmatic);
        }

        private void OnServerLostFocus(object sender, RoutedEventArgs e)
        {
            if (loading) return;
            string url = ServerBox.Text.Trim();
            if (url.Length == 0) url = Catalog.DefaultServer;
            if (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) url = "http://" + url;
            ServerBox.Text = url;
            if (url == Store.ServerUrl) return;
            Store.ServerUrl = url;
            Saved();
        }

        private async void OnLanguageChanged(object sender, SelectionChangedEventArgs e)
        {
            if (loading || LanguageBox.SelectedIndex < 0) return;
            string code = Lang.Codes[LanguageBox.SelectedIndex];
            if (code == Store.Language) return;
            Store.Language = code;
            await Lang.LoadAsync(code);
            App.Restart();
        }

        private void OnQualityChanged(object sender, SelectionChangedEventArgs e)
        {
            if (loading || QualityBox.SelectedIndex < 0) return;
            Store.Quality = Store.Qualities[QualityBox.SelectedIndex];
            Saved();
        }

        private void OnSessionToggled(object sender, RoutedEventArgs e)
        {
            if (loading) return;
            Store.SaveLastSession = SessionSwitch.IsOn;
        }

        private void OnThumbsToggled(object sender, RoutedEventArgs e)
        {
            if (loading) return;
            Store.Thumbnails = ThumbsSwitch.IsOn;
        }
    }
}
