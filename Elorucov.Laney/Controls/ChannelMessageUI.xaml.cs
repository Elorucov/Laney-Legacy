using Elorucov.Laney.Services;
using Elorucov.Laney.Services.Common;
using Elorucov.Laney.Services.Network;
using Elorucov.Laney.Services.UI;
using Elorucov.VkAPI.Objects;
using System;
using System.Collections.Generic;
using Windows.ApplicationModel.Core;
using Windows.System;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

// The User Control item template is documented at https://go.microsoft.com/fwlink/?LinkId=234236

namespace Elorucov.Laney.Controls {
    public sealed partial class ChannelMessageUI : UserControl {
        public static DependencyProperty PostProperty = DependencyProperty.Register(nameof(Post), typeof(ChannelMessage), typeof(ChannelMessageUI), new PropertyMetadata(null));

        public ChannelMessage Post {
            get { return (ChannelMessage)GetValue(PostProperty); }
            set { SetValue(PostProperty, value); }
        }

        public double MaybeActualWidth { get; set; }

        bool dontTriggerSizeChanged = false;
        long id = 0;

        public ChannelMessageUI() {
            this.InitializeComponent();

            CoreApplication.GetCurrentView().CoreWindow.ResizeStarted += CoreWindow_ResizeStarted;
            CoreApplication.GetCurrentView().CoreWindow.ResizeCompleted += CoreWindow_ResizeCompleted;
            SizeChanged += OnSizeChanged;
            Unloaded += ChannelMessageUI_Unloaded;

            id = RegisterPropertyChangedCallback(PostProperty, (a, p) => SetUp((ChannelMessage)GetValue(p)));
            SetUp(Post);
        }

        private void ChannelMessageUI_Unloaded(object sender, RoutedEventArgs e) {
            UnregisterPropertyChangedCallback(PostProperty, id);
            CoreApplication.GetCurrentView().CoreWindow.ResizeStarted -= CoreWindow_ResizeStarted;
            CoreApplication.GetCurrentView().CoreWindow.ResizeCompleted -= CoreWindow_ResizeCompleted;
            SizeChanged -= OnSizeChanged;
            Unloaded -= ChannelMessageUI_Unloaded;
        }

        private void SetUp(ChannelMessage post) {
            if (post == null) {
                IsHitTestVisible = false;
                Opacity = 0;
                return;
            }

            IsHitTestVisible = true;
            Opacity = 1;

            AuthorName.Text = post.ChannelInfo.Title;
            new System.Action(async () => await Ava.SetUriSourceAsync(new Uri(post.ChannelInfo.PhotoBase)))();
            PostTime.Text = post.Date.ToTimeAndDate();

            // Text
            if (!String.IsNullOrEmpty(post.Text)) {
                FindName(nameof(PostText));
                PostText.FontSize = AppParameters.MessageFontSize;
                var parsedTextInfo = VKTextParser.ParseText(post.Text, post.FormatData);
                MessageUIHelper.SetupRichTextBlock(PostText, parsedTextInfo, noChatTheme: true);
            }

            // Attachments
            AddAttachments(post.ChannelId * post.CMID, post.Attachments);

            foreach (FrameworkElement element in AttachmentsContainer.Children) {
                element.Margin = new Thickness(0, 0, 0, 12);
            }

            // Place, signer, copyright
            if (post.Payload?.Geo != null) {
                FindName(nameof(Place));
                PlaceName.Text = $"{post.Payload.Geo.Coordinates.Latitude}; {post.Payload.Geo.Coordinates.Longitude}";
            }

            if (post.Payload != null && post.Payload.SignerId.IsUser()) {
                var u = AppSession.GetCachedUser(post.Payload.SignerId);
                if (u != null) {
                    FindName(nameof(Signer));
                    SignerName.Text += $"{u.FirstName} {u.LastName}";
                }
            }

            // Counters
            if (post.Payload?.Counters?.Reactions == null && post.Payload?.Counters?.Comments == null && post.Payload?.Counters?.Views == null) return;

            FindName(nameof(PostCounters));

            if (post.Payload.Counters.Reactions?.Count > 0) {
                FindName(nameof(LikeButton));
                FindName(nameof(LikeCounter));
                SetLike(post.Payload.Counters.Reactions.Count, false);
            }

            if (post.Payload.Counters.Comments?.Count > 0) {
                FindName(nameof(CommentButton));
                FindName(nameof(CommentCounter));
                CommentCounter.Text = post.Payload.Counters.Comments.Count.ToString();
            }

            if (post.Payload.Counters.Views?.Count > 0) {
                FindName(nameof(ViewsButton));
                ViewsCounter.Text = post.Payload.Counters.Views.Count.ToString();
            }
        }

        private void AddAttachments(long id, List<Attachment> attachments) {
            if (attachments == null || attachments.Count == 0) return;
            double width = ActualWidth;

            if (width == 0) width = MaybeActualWidth;
            if (width > 480) width = 480;

            AttachmentsContainer.Children.Clear();
            MessageUIHelper.AddAttachmentsToPanel(id, AttachmentsContainer, attachments,
                width, new Thickness(0, 0, 0, 12), atchsOwner: AuthorName.Text,
                stickerControlWidth: 168,
                graffitiControlWidth: width);

            foreach (FrameworkElement element in AttachmentsContainer.Children) {
                element.Margin = new Thickness(0, 0, 0, 12);
            }
        }

        private void SetLike(int count, bool isLiked) {
            LikeCounter.Text = count.ToString();
            LikeCounter.Visibility = count == 0 ? Visibility.Collapsed : Visibility.Visible;
            LikeIcon.Id = VK.VKUI.Controls.VKIconName.Icon24LikeOutline;
            LikeButton.Style = (Style)Application.Current.Resources["VKPostButtonStyle"];
        }

        private void ShowUserOrGroupInfo(long id) {
            VKLinks.ShowPeerInfoModal(id);
        }

        private void CoreWindow_ResizeStarted(Windows.UI.Core.CoreWindow sender, object args) {
            dontTriggerSizeChanged = true;
        }

        private void CoreWindow_ResizeCompleted(Windows.UI.Core.CoreWindow sender, object args) {
            if (Post.Attachments?.Count > 0) AddAttachments(Post.ChannelId * Post.CMID, Post.Attachments);
            dontTriggerSizeChanged = false;
        }

        double oldWidth = 0;
        private void OnSizeChanged(object sender, SizeChangedEventArgs e) {
            if (dontTriggerSizeChanged || e.NewSize.Width == oldWidth) return;
            oldWidth = e.NewSize.Width;
            if (Post?.Attachments?.Count > 0) AddAttachments(Post.ChannelId * Post.CMID, Post.Attachments);
        }

        private void ShowSignerInfo(object sender, RoutedEventArgs e) {
            ShowUserOrGroupInfo(Post.Payload.SignerId);
        }

        private void OpenPostInBrowser(object sender, RoutedEventArgs e) {
            new System.Action(async () => { await Launcher.LaunchUriAsync(new Uri($"https://vk.ru/im/channels/{Post.ChannelId}?cmid={Post.CMID}")); })();
        }

        private void OpenMap(object sender, RoutedEventArgs e) {
            new System.Action(async () => {
                try {
                    var coords = Post.Payload.Geo.Coordinates;
                    bool result = await Launcher.LaunchUriAsync(new Uri($"bingmaps:cp={coords.Latitude}~{coords.Longitude}"));
                    if (!result) Tips.Show(Locale.Get("global_error"));
                } catch (Exception ex) {
                    Functions.ShowHandledErrorDialog(ex);
                }
            })();
        }
    }
}
