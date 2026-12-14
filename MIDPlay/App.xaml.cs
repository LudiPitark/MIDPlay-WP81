using System;
using MIDPlay.Common;
using MIDPlay.Pages;
using Windows.ApplicationModel;
using Windows.ApplicationModel.Activation;
using Windows.Phone.UI.Input;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media.Animation;

namespace MIDPlay
{
    public sealed partial class App : Application
    {
        private static bool loaded;

        public App()
        {
            InitializeComponent();
            Suspending += OnSuspending;
        }

        protected override async void OnLaunched(LaunchActivatedEventArgs e)
        {
            Frame root = Window.Current.Content as Frame;
            if (root == null)
            {
                root = new Frame();
                root.CacheSize = 1;
                root.ContentTransitions = new TransitionCollection { new NavigationThemeTransition() };
                Window.Current.Content = root;
                HardwareButtons.BackPressed += OnBackPressed;
            }
            if (!loaded)
            {
                await Store.LoadAsync();
                await Lang.LoadAsync(Store.Language);
                Player.Init(Window.Current.Dispatcher);
                loaded = true;
            }
            root.FlowDirection = Lang.IsRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

            // a playlist pinned to Start opens straight into it
            if (!string.IsNullOrEmpty(e.Arguments) && e.Arguments.StartsWith("{", StringComparison.Ordinal))
            {
                root.Navigate(typeof(HubPage));
                root.Navigate(typeof(TracksPage), e.Arguments);
            }
            else if (root.Content == null)
            {
                root.Navigate(typeof(HubPage), "launch");
            }
            Window.Current.Activate();
        }

        private static void OnBackPressed(object sender, BackPressedEventArgs e)
        {
            Frame f = Window.Current.Content as Frame;
            if (f != null && f.CanGoBack)
            {
                e.Handled = true;
                f.GoBack();
            }
        }

        /// <summary>After a language change: rebuild every page from the hub (and set RTL for Hebrew).</summary>
        public static void Restart()
        {
            Frame f = Window.Current.Content as Frame;
            if (f == null) return;
            f.FlowDirection = Lang.IsRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            f.Navigate(typeof(HubPage));
            f.BackStack.Clear();
        }

        private void OnSuspending(object sender, SuspendingEventArgs e)
        {
            // state is saved as it changes (Store) and by the background task (queue)
        }
    }
}
