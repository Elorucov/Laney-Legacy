using Elorucov.Laney.Services;
using Elorucov.Laney.Services.Common;
using Elorucov.Toolkit.UWP.Controls;
using Elorucov.VkAPI.Objects;
using Windows.UI.Xaml;

namespace Elorucov.Laney.Pages.Dialogs {
    public sealed partial class WallPostModal : Modal {
        public WallPostModal(WallPost post) {
            this.InitializeComponent();
            Title = Locale.Get("wallpost");
            double width = Window.Current.Bounds.Width > MaxWidth ? MaxWidth : Window.Current.Bounds.Width;
            FindName(nameof(WallPostView));
            WallPostView.MaybeActualWidth = width - 24;
            WallPostView.Post = post;
        }

        public WallPostModal(ChannelMessage post) {
            this.InitializeComponent();
            Title = Locale.Get("atch_channel_message").Capitalize();
            double width = Window.Current.Bounds.Width > MaxWidth ? MaxWidth : Window.Current.Bounds.Width;
            FindName(nameof(ChannelPostView));
            ChannelPostView.MaybeActualWidth = width - 24;
            ChannelPostView.Post = post;
        }
    }
}