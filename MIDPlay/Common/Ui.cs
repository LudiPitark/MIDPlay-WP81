using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MIDPlay.Shared;
using Windows.UI.Popups;
using Windows.UI.ViewManagement;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;

namespace MIDPlay.Common
{
    /// <summary>Small UI helpers: status-bar progress/messages, dialogs, time formatting.</summary>
    public static class Ui
    {
        private static int busyCount;

        public static string Time(double ms)
        {
            int s = Math.Max(0, (int)(ms / 1000));
            return (s / 60) + ":" + (s % 60).ToString("00");
        }

        /// <summary>Shows/hides the system-tray progress dots (counted, so overlapping loads work).</summary>
        public static async void Busy(bool on)
        {
            busyCount = Math.Max(0, busyCount + (on ? 1 : -1));
            StatusBarProgressIndicator p = StatusBar.GetForCurrentView().ProgressIndicator;
            if (busyCount > 0)
            {
                p.Text = Lang.T("status.loading");
                p.ProgressValue = null;
                await p.ShowAsync();
            }
            else
            {
                await p.HideAsync();
            }
        }

        /// <summary>A short message in the status bar (the Metro way to say "added to queue").</summary>
        public static async void Toast(string text)
        {
            StatusBarProgressIndicator p = StatusBar.GetForCurrentView().ProgressIndicator;
            p.Text = text;
            p.ProgressValue = 0;
            await p.ShowAsync();
            await Task.Delay(2200);
            if (busyCount > 0)
            {
                p.Text = Lang.T("status.loading");
                p.ProgressValue = null;
            }
            else if (p.Text == text)
            {
                await p.HideAsync();
            }
        }

        public static async Task<bool> ConfirmAsync(string message)
        {
            MessageDialog d = new MessageDialog(message);
            bool yes = false;
            d.Commands.Add(new UICommand(Lang.T("action.ok"), c => yes = true));
            d.Commands.Add(new UICommand(Lang.T("action.cancel")));
            d.DefaultCommandIndex = 0;
            d.CancelCommandIndex = 1;
            await d.ShowAsync();
            return yes;
        }

        public static async Task AlertAsync(string title, string message)
        {
            MessageDialog d = new MessageDialog(message, title);
            d.Commands.Add(new UICommand(Lang.T("action.ok")));
            await d.ShowAsync();
        }

        /// <summary>A Metro ContentDialog with a text box; null when cancelled.</summary>
        public static async Task<string> PromptAsync(string title, string initial)
        {
            TextBox box = new TextBox { Text = initial ?? "", Margin = new Thickness(0, 12, 0, 0) };
            ContentDialog d = new ContentDialog
            {
                Title = Lang.Lower(title),
                Content = box,
                PrimaryButtonText = Lang.T("action.ok"),
                SecondaryButtonText = Lang.T("action.cancel")
            };
            ContentDialogResult r = await d.ShowAsync();
            return r == ContentDialogResult.Primary ? box.Text.Trim() : null;
        }

        /// <summary>Pick one item from a list (Metro list picker); -1 when cancelled.</summary>
        public static async Task<int> PickAsync(string title, IList<string> items)
        {
            ListPickerFlyout f = new ListPickerFlyout { ItemsSource = items };
            PickerFlyoutBase.SetTitle(f, title.ToUpper()); // picker titles are upper-case in Metro
            IReadOnlyList<object> picked = await f.ShowAtAsync(Window.Current.Content as FrameworkElement);
            if (picked == null || picked.Count == 0) return -1;
            return items.IndexOf(picked[0] as string);
        }

        /// <summary>"Add to playlist": pick a custom playlist or create one.</summary>
        internal static async Task AddToPlaylistAsync(Track t)
        {
            IList<Playlist> customs = Store.CustomPlaylists;
            List<string> names = new List<string>();
            foreach (Playlist p in customs) names.Add(p.Name);
            names.Add("+ " + Lang.T("playlist.create"));
            int i = await PickAsync(Lang.T("playlist.select"), names);
            if (i < 0) return;
            Playlist target;
            if (i < customs.Count)
            {
                target = customs[i];
            }
            else
            {
                string name = await PromptAsync(Lang.T("playlist.create"), "");
                if (name == null) return;
                if (name.Length == 0)
                {
                    Toast(Lang.T("playlist.error.empty_name"));
                    return;
                }
                target = Store.CreateCustomPlaylist(name);
            }
            Toast(Lang.T(Store.AddToCustom(target, t) ? "playlist.status.track_added" : "playlist.error.track_already_exists"));
        }

        internal static async Task ShowDetailsAsync(Track t)
        {
            string msg = Lang.T("details.name") + ": " + t.Name + "\n"
                + Lang.T("details.artist") + ": " + (t.Artist.Length > 0 ? t.Artist : Lang.T("details.unknown_artist")) + "\n"
                + Lang.T("details.duration") + ": " + (t.Duration > 0 ? Time(t.Duration * 1000) : Lang.T("details.unknown_duration"));
            await AlertAsync(Lang.T("details.title"), msg);
        }
    }
}
