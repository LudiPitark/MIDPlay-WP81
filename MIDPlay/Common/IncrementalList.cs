using System;
using System.Collections.ObjectModel;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading.Tasks;
using Windows.Foundation;
using Windows.UI.Xaml.Data;

namespace MIDPlay.Common
{
    /// <summary>
    /// A ListView source that fetches the next page as the user scrolls near the end
    /// (ISupportIncrementalLoading), like the J2ME "Load more...".
    /// </summary>
    public sealed class IncrementalList<TSource, TItem> : ObservableCollection<TItem>, ISupportIncrementalLoading
    {
        private readonly Func<int, Task<ResultPage<TSource>>> fetch;
        private readonly Func<TSource, TItem> wrap;
        private int page;
        private bool more = true;
        private bool busy;

        /// <summary>Raised on the UI thread when loading starts/ends, or fails (message).</summary>
        public event EventHandler<bool> BusyChanged;
        public event EventHandler<string> Failed;

        public bool Loaded { get; private set; }

        public IncrementalList(Func<int, Task<ResultPage<TSource>>> fetch, Func<TSource, TItem> wrap)
        {
            this.fetch = fetch;
            this.wrap = wrap;
        }

        public bool HasMoreItems
        {
            get { return more; }
        }

        public IAsyncOperation<LoadMoreItemsResult> LoadMoreItemsAsync(uint count)
        {
            return AsyncInfo.Run(async ct => new LoadMoreItemsResult { Count = await LoadNextAsync() });
        }

        private async Task<uint> LoadNextAsync()
        {
            if (busy || !more) return 0;
            busy = true;
            if (BusyChanged != null) BusyChanged(this, true);
            uint added = 0;
            try
            {
                ResultPage<TSource> p = await fetch(page + 1);
                page++;
                foreach (TSource s in p.Items)
                {
                    Add(wrap(s));
                    added++;
                }
                more = p.HasMore && p.Items.Count > 0;
            }
            catch (Exception ex)
            {
                more = false; // stop the ListView from retrying in a loop; "refresh" starts over
                if (Failed != null) Failed(this, ex.Message);
            }
            finally
            {
                busy = false;
                Loaded = true;
                if (BusyChanged != null) BusyChanged(this, false);
            }
            return added;
        }

        /// <summary>Load the first page explicitly (for lists not in a ListView yet).</summary>
        public Task StartAsync()
        {
            return LoadNextAsync();
        }
    }
}
