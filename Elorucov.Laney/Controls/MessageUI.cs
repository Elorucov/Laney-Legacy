using Elorucov.Laney.Controls.MessageAttachments;
using Elorucov.Laney.Controls.Primitives;
using Elorucov.Laney.Models;
using Elorucov.Laney.Services;
using Elorucov.Laney.Services.Common;
using Elorucov.Laney.Services.Network;
using Elorucov.Laney.Services.UI;
using Elorucov.Toolkit.UWP.Controls;
using Elorucov.VkAPI.Objects;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using Windows.UI.Text;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Data;
using Windows.UI.Xaml.Documents;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Shapes;

namespace Elorucov.Laney.Controls {
    public static class MessageUIConstants {
        public const string SenderNameCC = "SenderName";
        public const string ReplyMessageButton = "ReplyMessage";
        public const string MsgTextBlockControlName = "Text";
        public const string StickerOrGraffitiControlName = "StickerOrGraffiti";
        public const string GiftControlName = "Gift";
        public const string PhotosContainerControlName = "Container";
        public const string LocationControlName = "Location";
        public const string ForwardedMessageControlName = "ForwardedMessage";
        public const string ForwardedMessageHeaderControlName = "ForwardedMessageHeader";
        public const string ForwardedMessageMoreButtonControlName = "ForwardedMessageMoreButton";
        public const string WallPostControlName = "Wallpost";
        public const string WallReplyControlName = "Wallreply";
        public const string LinkControlName = "Link";
        public const string PollControlName = "Poll";
        public const string CallControlName = "Call";
        public const string StoryControlName = "Story";
        public const string AudioMsgControlName = "AudioMessage";
        public const string VideoMsgControlName = "VideoMessage";
        public const string DocumentAttachmentControlName = "Document";
        public const string AudioAttachmentControlName = "Audio";
        public const string StandartAttachmentControlName = "StandartAttachment";
        public const double MaxWidth = 1280;
    }

    public sealed class BubbleMessageUI : Grid {
        LMessage msg;

        private double BubbleFixedWidth { get { return GetBubbleFixedWidth(); } }

        private double GetBubbleFixedWidth() {
            return Window.Current.Bounds.Width >= 420 ? 356 : 296;
        }

        readonly bool legoEnabled;
        readonly bool legoBlurEnabled;
        readonly bool isChat;
        readonly bool isOutgoing;
        readonly bool containsOnlyImage;
        readonly bool containsOnlyEmojis;
        readonly bool hasGift;
        readonly bool hasSticker;
        readonly bool hasAttachments;
        readonly double bubbleWidth = 0;
        readonly double sideMargin = 16;
        readonly double bubbleRadius = 0;
        readonly double photoLayoutSideMargin = 0;
        readonly double messageElementsSideMargin = 0;
        readonly string timeTemplateForImage;
        readonly int forwardedMessagesMaxCountMilkshake = 3;
        readonly int forwardedMessagesMaxCountLego = 5;

        // UI elements with events.
        // При Unloaded надо отписываться от событий
        Avatar ava;
        bool isAvatarLoaded;
        bool isAvatarHidden;
        StoryUC sc;
        HyperlinkButton rb;
        ContentPresenter strb;
        FrameworkElement bubbleBackground;

        public bool IsNameHidden { get; }

        public bool IsAvatarHidden {
            get { return isAvatarHidden; }
            set {
                isAvatarHidden = value;
                UpdateAvatar();
            }
        }

        private void UpdateAvatar() {
            if (ava == null) return;
            ava.Opacity = isAvatarHidden ? 0 : 1;
            ava.IsHitTestVisible = !isAvatarHidden;
            if (!isAvatarHidden && !isAvatarLoaded) {
                isAvatarLoaded = true;
                new System.Action(async () => { await ava.SetUriSourceAsync(msg.SenderAvatar); })();
            }
        }

        public BubbleMessageUI(LMessage msg, ScrollViewer parentScroll, bool hideAvatar = false, bool hideName = false, bool stickyAvatar = false) {
            this.msg = msg;
            IsNameHidden = hideName;
            legoEnabled = App.LegoStyleEnabled;
            legoBlurEnabled = AppParameters.BlurUnderMessages;

            double verticalMargin = legoEnabled ? 2 : 4;

            Margin = new Thickness(0, verticalMargin, 0, verticalMargin);
            MaxWidth = MessageUIConstants.MaxWidth;
            Loaded += BubbleMessageUI_Loaded;
            Unloaded += BubbleMessageUI_Unloaded;

            isChat = msg.PeerId.IsChat();
            isOutgoing = msg.SenderId == AppParameters.UserID;
            containsOnlyImage = msg.ContainsOnlyImage();
            containsOnlyEmojis = msg.ContainsOnlyEmojis();
            hasGift = msg.HasGift();
            hasSticker = msg.HasSticker();
            hasAttachments = msg.HasAttachments(true);

            if (hasAttachments) bubbleWidth = BubbleFixedWidth;
            if (hasGift) bubbleWidth = 184;
            if (hasSticker) bubbleWidth = 168;
            bool useFixedWidth = bubbleWidth > 0;

            bubbleRadius = legoEnabled ? 18 : 16;
            photoLayoutSideMargin = legoEnabled ? 1 : 2;
            messageElementsSideMargin = legoEnabled ? 16 : 12;

            timeTemplateForImage = legoEnabled ? "TimeInBubbleImageLegoTemplate" : "TimeInBubbleImageTemplate";

            if (!isOutgoing) {
                ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto, MaxWidth = 40 });
                ColumnDefinitions.Add(new ColumnDefinition());
            } else {
                ColumnDefinitions.Add(new ColumnDefinition());
                ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0) });
            }
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // Show avatar in chats
            bool hasAvatarColumn = isChat && !isOutgoing;
            if (hasAvatarColumn && stickyAvatar) {
                // Оставляем место под аватарку, т. к. их будет рендерить StickerAvatarLayer
                Children.Add(new Border { Width = 32, Height = 32, Margin = new Thickness(sideMargin, 0, 0, 0), VerticalAlignment = VerticalAlignment.Bottom });
            } else if (hasAvatarColumn) {
                ava = new Avatar {
                    Margin = new Thickness(sideMargin, 0, 0, 0), Width = 32, Height = 32,
                    VerticalAlignment = VerticalAlignment.Bottom, DisplayName = msg.SenderName
                };

                IsAvatarHidden = hideAvatar;
                ToolTipService.SetToolTip(ava, msg.SenderName);
                if (msg.PeerId != Int64.MaxValue) ava.Click += OnAvatarClicked;
                Children.Add(ava);
            }

            // Bubble container
            Grid bubblecontainer = new Grid {
                Margin = new Thickness(hasAvatarColumn ? 8 : sideMargin, 0, sideMargin, 0),
                MinHeight = legoEnabled ? 44 : 32, MinWidth = 64,
                HorizontalAlignment = !isOutgoing ? HorizontalAlignment.Left : HorizontalAlignment.Right,
            };

            if (msg.IsPossibleToShowStoryControl()) { // Story
                Story s = msg.Attachments.First(q => q.Type == AttachmentType.Story).Story;
                sc = new StoryUC {
                    Story = s,
                    HorizontalAlignment = isOutgoing ? HorizontalAlignment.Right : HorizontalAlignment.Left
                };
                sc.Click += StoryClicked;

                bubblecontainer.Children.Add(sc);

                // Sticker
                Sticker ssticker = msg.Attachments.Count == 2 ?
                    msg.Attachments.First(q => q.Type == AttachmentType.Sticker).Sticker : null;
                if (ssticker != null) {
                    bubblecontainer.Margin = new Thickness(sideMargin, 0, sideMargin, bubbleWidth / 2);

                    StickerPresenter img = new StickerPresenter {
                        IsDarkThemeForced = true
                    };
                    img.Width = img.Height = 128;
                    img.Sticker = ssticker;
                    img.VerticalAlignment = VerticalAlignment.Bottom;
                    img.HorizontalAlignment = isOutgoing ? HorizontalAlignment.Right : HorizontalAlignment.Left;
                    img.RenderTransform = new CompositeTransform { TranslateY = 64 };
                    bubblecontainer.Children.Add(img);
                }

                ContentControl sstime = isOutgoing ?
                GetTimeAndStatusElement(msg, timeTemplateForImage) :
                GetSentTimeControl(msg.Date, timeTemplateForImage, msg.UpdateTime);

                if (ssticker != null) sstime.RenderTransform = new CompositeTransform { TranslateY = 64 };

                double stmargin = legoEnabled ? 12 : 4;

                sstime.Margin = new Thickness(stmargin, 0, stmargin, stmargin);
                sstime.HorizontalAlignment = isOutgoing ? HorizontalAlignment.Left : HorizontalAlignment.Right;
                bubblecontainer.Children.Add(sstime);

                // Reactions
                if (legoEnabled) {
                    AddReactionsLego(bubblecontainer);
                } else {
                    AddReactions(bubblecontainer, true, 64);
                }

                // Star and unread/delete icon
                AddStateIcons(msg, bubblecontainer, isOutgoing);

                // Return formed UI for story
                if (!isOutgoing) SetColumn(bubblecontainer, 1);
                Children.Add(bubblecontainer);
                return;
            } else if (msg.ContainsWidgets()) { // Widgets
                bubbleBackground = (FrameworkElement)(Application.Current.Resources[legoEnabled ? "LegoIncomingBubbleTemplate" : "DefaultIncomingBubbleTemplate"] as DataTemplate).LoadContent();
                bubblecontainer.Children.Insert(0, bubbleBackground);

                StackPanel widgetsContainer = new StackPanel();
                var widgets = msg.Attachments.Where(a => a.Type == AttachmentType.Widget).Select(a => a.Widget);
                foreach (var widget in widgets) {
                    FrameworkElement widgetUI = WidgetRenderer.Render(widget, async (uri) => await VKLinks.LaunchLinkAsync(uri));
                    widgetsContainer.Children.Add(widgetUI);
                }
                bubblecontainer.Children.Add(widgetsContainer);

                // Reactions
                if (legoEnabled) {
                    AddReactionsLego(bubblecontainer, (Control)bubbleBackground);
                } else {
                    AddReactions(bubblecontainer, false);
                }

                // Return formed UI for widgets
                bubblecontainer.MaxWidth = 404;
                if (!isOutgoing) SetColumn(bubblecontainer, 1);
                Children.Add(bubblecontainer);
                return;
            }

            bubblecontainer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            if (useFixedWidth) {
                if (bubbleWidth == BubbleFixedWidth) {
                    bubblecontainer.MaxWidth = bubbleWidth;
                } else {
                    bubblecontainer.Width = bubbleWidth;
                }
            }

            StackPanel sp = new StackPanel {
                CornerRadius = new CornerRadius(bubbleRadius),
            };

            bool transparentBubble = (msg.HasSticker() || msg.HasOnlyGraffiti()) && msg.ReplyMessage != null;

            if (!containsOnlyImage && !containsOnlyEmojis) {
                string template = isOutgoing ? "DefaultOutgoingBubbleTemplate" : "DefaultIncomingBubbleTemplate";
                if (msg.HasGift()) template = "GiftBubbleTemplate";

                if (legoEnabled) {
                    if (legoBlurEnabled) {
                        template = isOutgoing ? "LegoOutgoingBubbleBlurTemplate" : "LegoIncomingBubbleBlurTemplate";
                    } else {
                        template = isOutgoing ? "LegoOutgoingBubbleTemplate" : "LegoIncomingBubbleTemplate";
                    }
                    bubbleBackground = (OuterBorder)(Application.Current.Resources[template] as DataTemplate).LoadContent();
                } else {
                    if (transparentBubble) template = "TransparentWithBorderBubbleTemplate";
                    bubbleBackground = (Rectangle)(Application.Current.Resources[template] as DataTemplate).LoadContent();
                }

                bubblecontainer.Children.Insert(0, bubbleBackground);

                // CTE
                if (isOutgoing) {
                    bubblecontainer.DataContext = msg;
                    ChatThemeService.RegisterOutgoingBubbleUI(bubblecontainer, legoEnabled ? bubbleBackground : null);
                    if (!legoEnabled && parentScroll != null) ChatThemeService.RegisterForGradientBackground(bubbleBackground as Rectangle, parentScroll);
                }
            }

            // Show sender name in chats
            bool senderNameDisplayed = false;
            if (isChat && !isOutgoing && !hideName && !containsOnlyImage && !containsOnlyEmojis) {
                ContentControl ncc = new ContentControl {
                    Name = MessageUIConstants.SenderNameCC,
                    Template = (ControlTemplate)Application.Current.Resources["SenderNameInBubbleTemplate"],
                    Margin = new Thickness(messageElementsSideMargin, legoEnabled ? 11 : 7, messageElementsSideMargin, 1),
                    Content = msg.SenderName
                };
                sp.Children.Insert(0, ncc);
                senderNameDisplayed = true;
            }

            // Reply message
            if (msg.ReplyMessage != null) {
                CompactMessageControl cmc = new CompactMessageControl {
                    Message = msg.ReplyMessage,
                    BorderThickness = new Thickness(2, 0, 0, 0),
                    Padding = new Thickness(10, 0, 0, 0),
                };

                rb = new HyperlinkButton {
                    Name = MessageUIConstants.ReplyMessageButton,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    Padding = new Thickness(0),
                    Margin = new Thickness(messageElementsSideMargin, 6, messageElementsSideMargin, 0),
                    MaxWidth = 480,
                    Content = cmc
                };
                rb.Click += OnReplyMessageClick;

                sp.Children.Add(rb);
            }

            // Images (if ThumbsPosition == true and contains another content)
            bool dontAddPreviews = false;
            if (AppParameters.ThumbsPosition && !containsOnlyImage) {
                dontAddPreviews = true;
                List<IPreview> previews = new List<IPreview>();

                foreach (Attachment a in msg.Attachments) {
                    switch (a.Type) {
                        case AttachmentType.Photo: if (a.Photo.Sizes != null && a.Photo.Sizes.Count > 0) previews.Add(a.Photo); break;
                        case AttachmentType.Video: previews.Add(a.Video); break;
                        case AttachmentType.Document: if (a.Document.Preview != null) { previews.Add(a.Document); } break;
                    }
                }

                if (previews.Count > 0) {
                    Grid tg = MessageUIHelper.AddThumbnailsGrid(previews, BubbleFixedWidth - 4, msg.ConversationMessageId);
                    tg.HorizontalAlignment = HorizontalAlignment.Left;
                    tg.Margin = new Thickness(photoLayoutSideMargin, 8, photoLayoutSideMargin, 0);
                    sp.Children.Add(tg);

                    // Fix bubble width
                    bubblecontainer.MaxWidth = double.IsNaN(tg.Width) ? BubbleFixedWidth : tg.Width + (photoLayoutSideMargin * 2);
                }
            }

            // Text
            if (!String.IsNullOrEmpty(msg.Text)) {
                if (containsOnlyEmojis) {
                    TextBlock tb = new TextBlock {
                        Name = MessageUIConstants.MsgTextBlockControlName,
                        Text = msg.Text,
                        FontSize = 42,
                        MaxWidth = 420,
                        Margin = new Thickness(0, 0, 48, 8)
                    };
                    sp.Children.Add(tb);
                } else {
                    bool isTimeInline = !msg.HasAttachments(true, true) && (legoEnabled || msg.Reactions.Count == 0);
                    RichTextBlock rtb = MessageUIHelper.BuildTextBlock(msg.ParsedTextInfo, isTimeInline, msg.UpdateTime != null, isOutgoing);
                    rtb.Margin = new Thickness(messageElementsSideMargin, 5, messageElementsSideMargin, 9);
                    rtb.MaxWidth = 576;
                    sp.Children.Add(rtb);
                }
            }

            // Images (in other cases)
            if (!dontAddPreviews) {
                dontAddPreviews = true;
                List<IPreview> previews = new List<IPreview>();

                foreach (Attachment a in msg.Attachments) {
                    switch (a.Type) {
                        case AttachmentType.Photo: if (a.Photo.Sizes != null && a.Photo.Sizes.Count > 0) previews.Add(a.Photo); break;
                        case AttachmentType.Video: previews.Add(a.Video); break;
                        case AttachmentType.Document: if (a.Document.Preview != null) { previews.Add(a.Document); } break;
                    }
                }

                if (previews.Count > 0) {
                    Grid tg = MessageUIHelper.AddThumbnailsGrid(previews, containsOnlyImage ? BubbleFixedWidth : BubbleFixedWidth - 4, msg.ConversationMessageId);
                    tg.HorizontalAlignment = HorizontalAlignment.Left;
                    tg.Margin = new Thickness(photoLayoutSideMargin, !String.IsNullOrEmpty(msg.Text) ? 2 : 8, photoLayoutSideMargin, 0);
                    sp.Children.Add(tg);

                    // Fix bubble width
                    bubblecontainer.MaxWidth = double.IsNaN(tg.Width) ? BubbleFixedWidth : tg.Width + (photoLayoutSideMargin * 2);
                }
            }

            // Attachments
            double smargin = containsOnlyImage ? 0 : 16;
            MessageUIHelper.AddAttachmentsToPanel(msg.ConversationMessageId, sp, msg.Attachments,
                    containsOnlyImage ? BubbleFixedWidth : BubbleFixedWidth - (photoLayoutSideMargin * 2),
                    containsOnlyImage ? new Thickness(0) : new Thickness(photoLayoutSideMargin),
                    bubbleWidth - 8, new Thickness(4),
                    bubbleWidth - smargin, new Thickness(smargin / 2),
                    BubbleFixedWidth - 16, new Thickness(8),
                    BubbleFixedWidth - 4, new Thickness(2),
                    msg.Geo, true, msg.SenderName, true);

            // Forwarded messages 
            if (msg.ForwardedMessages.Count > 0) {
                string fwdCount = msg.ForwardedMessages.Count > 1 ?
                        $"{msg.ForwardedMessages.Count} {Locale.GetDeclension(msg.ForwardedMessages.Count, "forwarded_msgs_link").ToLower()}" :
                        Locale.Get("forwarded_msgs_link_nom");

                if (legoEnabled) {
                    FrameworkElement fwdHeader = ((DataTemplate)App.Current.Resources["ForwardedMessagesInBubbleHeaderTemplate"]).LoadContent() as FrameworkElement;
                    fwdHeader.Margin = new Thickness(messageElementsSideMargin, 6, messageElementsSideMargin, 5);
                    ((TextBlock)fwdHeader.FindName("FWDHeaderText")).Text = fwdCount;
                    sp.Children.Add(fwdHeader);
                }

                for (int i = 0; i < Math.Min(msg.ForwardedMessages.Count, forwardedMessagesMaxCountLego); i++) {
                    if (!legoEnabled && i >= forwardedMessagesMaxCountMilkshake) break;

                    LMessage fmsg = msg.ForwardedMessages[i];
                    ContentControl fwdc = new ContentControl {
                        Name = MessageUIConstants.ForwardedMessageControlName,
                        Template = legoEnabled ? null : Application.Current.Resources["ForwardedMessagesInBubbleTemplate"] as ControlTemplate,
                        Content = new LegacyMessageUI(fmsg, true, 1, isOutgoing, legoEnabled, !legoEnabled, legoEnabled ? (messageElementsSideMargin - photoLayoutSideMargin) * -1 : 0),
                    };
                    sp.Children.Add(fwdc);
                }

                if (!legoEnabled && msg.ForwardedMessages.Count >= forwardedMessagesMaxCountMilkshake) {
                    HyperlinkButton fwdlink = new HyperlinkButton {
                        Style = Application.Current.Resources["AccentHyperlinkStyle"] as Style,
                        Margin = new Thickness(messageElementsSideMargin, 7, messageElementsSideMargin, 5),
                        Padding = new Thickness(0),
                        Content = fwdCount
                    };
                    fwdlink.Click += (a, b) => MessageUIHelper.ShowForwardedMessages(msg.ForwardedMessages);
                    sp.Children.Add(fwdlink);
                }

                if (legoEnabled && msg.ForwardedMessages.Count > forwardedMessagesMaxCountLego) {
                    Button fwdbtn = new Button {
                        Name = MessageUIConstants.ForwardedMessageMoreButtonControlName,
                        HorizontalAlignment = HorizontalAlignment.Stretch,
                        Margin = new Thickness(messageElementsSideMargin, 6, messageElementsSideMargin, 6),
                        Content = Locale.Get("show_more")
                    };
                    CursorHelper.Register(fwdbtn, CursorHelper.HandCursor);
                    fwdbtn.Click += (a, b) => MessageUIHelper.ShowForwardedMessages(msg.ForwardedMessages);
                    sp.Children.Add(fwdbtn);
                }
            }

            // Fix elements
            FixElements(sp.Children, !containsOnlyImage);

            // Remove corner radius for sticker; graffiti and videomessage
            if (sp.Children.Count > 0 && ((sp.Children.Last() is Grid pcc && pcc.Name == MessageUIConstants.PhotosContainerControlName)
                || sp.Children.Last() is VideoMessageControl
                || (sp.Children.Last() is FrameworkElement gss && gss.Name == MessageUIConstants.StickerOrGraffitiControlName))) sp.CornerRadius = new CornerRadius(0);

            // And add stackpanel with content in bubble
            bubblecontainer.Children.Add(sp);

            // Check if message is empty
            if (sp.Children.Count == 0 ||
                (sp.Children.Count == 1 && sp.Children[0] is ContentControl sncc && sncc.Name == MessageUIConstants.SenderNameCC) ||
                (sp.Children.Count == 2 && sp.Children[0] is ContentControl snccc && snccc.Name == MessageUIConstants.SenderNameCC &&
                sp.Children[1] is Button rbc && rbc.Name == MessageUIConstants.ReplyMessageButton)) {
                TextBlock tb = new TextBlock { Text = Locale.Get(msg.UISentMessageState == SentMessageState.Loading ? "loading" : "empty_message"), FontStyle = Windows.UI.Text.FontStyle.Italic, Opacity = 0.7 };
                tb.Margin = new Thickness(messageElementsSideMargin, 7, 48, 9);
                sp.Children.Add(tb);
            }

            // Add sent time
            bool forImages = sp.Children.Last() is Grid pc && pc.Name == MessageUIConstants.PhotosContainerControlName ||
                (sp.Children.Last() is TextBlock stb && stb.Name == MessageUIConstants.MsgTextBlockControlName) ||
                (sp.Children.Last() is Border geo && geo.Name == MessageUIConstants.LocationControlName) ||
                (sp.Children.Last() is ArticlePreview ap) ||
                (sp.Children.Last() is VideoMessageControl vms) ||
                (sp.Children.Last() is FrameworkElement gs && gs.Name == MessageUIConstants.StickerOrGraffitiControlName && msg.ReplyMessage == null);

            string stemp = timeTemplateForImage;
            if (!forImages && !transparentBubble) {
                stemp = isOutgoing ? "TimeInBubbleOutgoingTemplate" : "TimeInBubbleIncomingTemplate";
                if (msg.HasGift()) stemp = "TimeInBubbleGiftTemplate";
                if (legoEnabled) stemp = "TimeInBubbleLegoTemplate";
            }

            ContentControl stime = isOutgoing ?
                GetTimeAndStatusElement(msg, stemp) :
                GetSentTimeControl(msg.Date, stemp, msg.UpdateTime);

            double tmargin = 0;
            if (forImages) tmargin = legoEnabled ? 12 : (containsOnlyImage ? 4 : 8);
            if (transparentBubble) tmargin = 8;
            stime.Margin = new Thickness(0, 0, tmargin, tmargin);
            bubblecontainer.Children.Add(stime);

            // Star and unread/delete icon
            AddStateIcons(msg, bubblecontainer, isOutgoing);

            // Inline keyboard
            if (msg.Keyboard != null && msg.Keyboard.Inline) {
                bubblecontainer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                sp.CornerRadius = new CornerRadius(16, 16, 0, 0);
                SetRowSpan(bubbleBackground, bubblecontainer.RowDefinitions.Count);

                ContentControl cc = new ContentControl {
                    Content = MessageUIHelper.BuildInlineKeyboard(msg.ConversationMessageId, msg.Keyboard),
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Stretch
                };
                SetRow(cc, 1);
                bubblecontainer.Children.Add(cc);
            }

            // Reactions
            if (legoEnabled) {
                AddReactionsLego(bubblecontainer, (Control)bubbleBackground);
            } else {
                AddReactions(bubblecontainer, true, messageContentPanel: sp, timeUI: stime, forImages: forImages);
            }

            // Carousel
            if (msg.Template != null && msg.Template.Type == BotTemplateType.Carousel) {
                RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                Border b = new Border {
                    Margin = new Thickness(0, 4, 0, 0),
                    Child = MessageUIHelper.BuildCarousel(msg.Template.Elements, msg.ConversationMessageId)
                };
                SetRow(b, 1);
                SetColumnSpan(b, 2);
                Children.Add(b);
            }

            // Self-destruction timer
            if (msg.TTL > 0) {
                ContentControl sdc = new ContentControl {
                    Template = (ControlTemplate)Application.Current.Resources["SelfDestructionTimerTemplate"],
                    VerticalAlignment = VerticalAlignment.Bottom,
                    HorizontalAlignment = isOutgoing ? HorizontalAlignment.Left : HorizontalAlignment.Right,
                    RenderTransform = new TranslateTransform {
                        Y = -2,
                        X = isOutgoing ? -18 : 18
                    }
                };
                bubblecontainer.Children.Add(sdc);

                DispatcherTimer timer = new DispatcherTimer {
                    Interval = TimeSpan.FromSeconds(0.5)
                };
                timer.Tick += (a, z) => {
                    TimeSpan expiration = DateTime.Now - msg.Date;
                    int remaining = msg.TTL - Convert.ToInt32(expiration.TotalSeconds);
                    if (remaining > 0) {
                        sdc.Content = TimeSpan.FromSeconds(remaining).ToNormalString();
                    } else {
                        timer.Stop();
                    }
                };
                sdc.Loaded += (a, z) => timer.Start();
                sdc.Unloaded += (a, z) => timer.Stop();
            }

            // Finish
            if (!isOutgoing) SetColumn(bubblecontainer, 1);
            Children.Add(bubblecontainer);
        }

        private void OnReplyMessageClick(object sender, RoutedEventArgs e) {
            AppSession.CurrentConversationVM.GoToMessage(msg.ReplyMessage);
        }

        #region Events

        private void OnAvatarClicked(object sender, RoutedEventArgs e) {
            VKLinks.ShowPeerInfoModal(msg.SenderId);
        }

        private void BubbleMessageUI_Loaded(object sender, RoutedEventArgs e) {
            if (strb == null) return;
            msg.PropertyChanged -= OnMessagePropertyChanged;
            msg.PropertyChanged += OnMessagePropertyChanged;
            strb.Visibility = msg.IsImportant ? Visibility.Visible : Visibility.Collapsed;
        }

        private void BubbleMessageUI_Unloaded(object sender, RoutedEventArgs e) {
            // Отписываемся только от долгоживущей модели.
            msg.PropertyChanged -= OnMessagePropertyChanged;
        }

        #endregion

        private DataTemplate GetIconByMessageStateNew(SentMessageState state) {
            switch (state) {
                case SentMessageState.Loading: return (DataTemplate)Application.Current.Resources["LoadingMsgIcon"];
                case SentMessageState.Unread: return (DataTemplate)Application.Current.Resources["DeliveredCheckInMsgIcon"];
                case SentMessageState.Read: return (DataTemplate)Application.Current.Resources["ReadCheckInMsgIcon"];
                case SentMessageState.Deleted: return (DataTemplate)Application.Current.Resources["DeletedMsgIcon"];
            }
            return null;
        }

        private ContentControl GetTimeAndStatusElement(LMessage msg, string template) {
            DateTime dateTime = msg.Date;
            DateTime? updateTime = msg.UpdateTime;

            StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal };
            TextBlock stx = new TextBlock { FontSize = 12 };
            if (updateTime != null) stx.Inlines.Add(new Run { Text = $"{Locale.Get("edited")} · " });
            stx.Inlines.Add(new Run { Text = dateTime.ToShortTimeString() });
            if (legoEnabled) stx.FontWeight = FontWeights.SemiBold;
            sp.Children.Add(stx);

            if (msg.SenderId == AppParameters.UserID) {
                ContentPresenter statusIcon = new ContentPresenter {
                    Margin = new Thickness(2, 0, 0, 0),
                    RenderTransform = new CompositeTransform { TranslateY = 1 }
                };
                statusIcon.ContentTemplate = GetIconByMessageStateNew(msg.UISentMessageState);
                sp.Children.Add(statusIcon);
                PropertyChangedEventHandler onStateChanged = (a, b) => {
                    if (b.PropertyName == nameof(msg.UISentMessageState))
                        statusIcon.ContentTemplate = GetIconByMessageStateNew(msg.UISentMessageState);
                };
                statusIcon.Loaded += (a, b) => {
                    msg.PropertyChanged -= onStateChanged;
                    msg.PropertyChanged += onStateChanged;
                    statusIcon.ContentTemplate = GetIconByMessageStateNew(msg.UISentMessageState);
                };
                statusIcon.Unloaded += (a, b) => msg.PropertyChanged -= onStateChanged;
            }

            ContentControl stime = new ContentControl {
                Name = "SentTime",
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Bottom,
                Template = Application.Current.Resources[template] as ControlTemplate,
                Content = sp
            };

            if (updateTime != null) ToolTipService.SetToolTip(stime, updateTime.Value.ToTimeAndDate());

            return stime;
        }

        private ContentControl GetSentTimeControl(DateTime dateTime, string template, DateTime? updateTime) {
            TextBlock stx = new TextBlock { FontSize = 12 };
            if (updateTime != null) stx.Inlines.Add(new Run { Text = $"{Locale.Get("edited")} · " });
            stx.Inlines.Add(new Run { Text = dateTime.ToShortTimeString() });
            if (legoEnabled) stx.FontWeight = FontWeights.SemiBold;

            ContentControl stime = new ContentControl {
                Name = "SentTime",
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Bottom,
                Template = Application.Current.Resources[template] as ControlTemplate,
                Content = stx
            };

            if (updateTime != null) ToolTipService.SetToolTip(stime, updateTime.Value.ToTimeAndDate());

            return stime;
        }

        private void AddStateIcons(LMessage msg, Grid bubblecontainer, bool isOutgoing) {
            // Star and unread/delete icon
            strb = new ContentPresenter {
                Width = 12,
                Height = 12,
                HorizontalAlignment = !isOutgoing ? HorizontalAlignment.Right : HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                RenderTransform = new CompositeTransform { TranslateX = !isOutgoing ? 12 : -12 },
                ContentTemplate = (DataTemplate)Application.Current.Resources["ImportantMessageIconTemplate"],
                Visibility = msg.IsImportant ? Visibility.Visible : Visibility.Collapsed
            };
            bubblecontainer.Children.Add(strb);

            // Update some UI when changed property in message
            msg.PropertyChanged += OnMessagePropertyChanged;
        }

        private void AddReactions(Grid bubblecontainer, bool isDefaultMessageUI, double translateY = 0,
                          StackPanel messageContentPanel = null, ContentControl timeUI = null, bool forImages = false) {
            if (msg.Reactions.Count == 0) return;

            int rowForReaction;
            ReactionsChips rc;

            if (!isDefaultMessageUI) {
                bubblecontainer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                bubblecontainer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                rowForReaction = 1;

                rc = new ReactionsChips(msg.PeerId, msg.ConversationMessageId) {
                    IsOutgoing = isOutgoing,
                    IsDarkAppearance = true,
                    HorizontalAlignment = isOutgoing ? HorizontalAlignment.Right : HorizontalAlignment.Left,
                    Margin = new Thickness(0, 4, 0, 0),
                    Reactions = msg.Reactions,
                    SelectedReactionId = msg.SelectedReactionId,
                    VerticalAlignment = VerticalAlignment.Bottom
                };
                if (translateY != 0) rc.RenderTransform = new CompositeTransform { TranslateY = translateY };
            } else {
                bubblecontainer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                rowForReaction = bubblecontainer.RowDefinitions.Count - 1;
                double rightInlineMargin = msg.UpdateTime != null ? 96 : 64;
                bool isLastElementIsPreviews = messageContentPanel.Children.LastOrDefault() is Grid pcg && pcg?.Name == MessageUIConstants.PhotosContainerControlName;

                rc = new ReactionsChips(msg.PeerId, msg.ConversationMessageId) {
                    IsDarkAppearance = containsOnlyEmojis || containsOnlyImage,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Margin = containsOnlyEmojis || containsOnlyImage ? new Thickness(0, 4, 0, 0) : new Thickness(messageElementsSideMargin, isLastElementIsPreviews ? 6 : 0, rightInlineMargin, 8),
                    Reactions = msg.Reactions,
                    SelectedReactionId = msg.SelectedReactionId
                };
            }

            Binding binding = new Binding() {
                Path = new PropertyPath(nameof(LMessage.SelectedReactionId)),
                Mode = BindingMode.OneWay
            };
            rc.SetBinding(ReactionsChips.SelectedReactionIdProperty, binding);

            SetRow(rc, rowForReaction);

            // Fix time
            if (isDefaultMessageUI && !containsOnlyEmojis && !containsOnlyImage) {
                string nstemp = isOutgoing ? "TimeInBubbleOutgoingTemplate" : "TimeInBubbleIncomingTemplate";
                timeUI.Template = Application.Current.Resources[nstemp] as ControlTemplate;
                timeUI.Margin = new Thickness(0);
                SetRow(timeUI, rowForReaction);
            }
            bubblecontainer.Children.Add(rc);

            if (isDefaultMessageUI) {
                if (bubbleBackground != null) {
                    SetRowSpan(bubbleBackground, bubblecontainer.RowDefinitions.Count);
                }

                // Fix sent time row
                if (!forImages) SetRow(timeUI, rowForReaction);
            }
        }

        private void AddReactionsLego(Grid container, Control background = null) {
            if (msg.Reactions.Count == 0) return;

            container.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            if (container.RowDefinitions.Count == 1) {
                container.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            }

            ReactionsChipsLego rc = new ReactionsChipsLego(msg.PeerId, msg.ConversationMessageId) {
                HorizontalAlignment = isOutgoing ? HorizontalAlignment.Right : HorizontalAlignment.Left,
                Margin = new Thickness(8, -10, 8, 0),
                ButtonsStyle = Application.Current.Resources[isOutgoing ? "LegoOutgoingReactionButtonStyle" : "LegoIncomingReactionButtonStyle"] as Style,
                Reactions = msg.Reactions,
                SelectedReactionId = msg.SelectedReactionId,
                VerticalAlignment = VerticalAlignment.Top
            };

            Binding binding = new Binding() {
                Path = new PropertyPath(nameof(LMessage.SelectedReactionId)),
                Mode = BindingMode.OneWay
            };
            rc.SetBinding(ReactionsChipsLego.SelectedReactionIdProperty, binding);

            SetRow(rc, container.RowDefinitions.Count - 1);
            container.Children.Add(rc);
        }

        private void OnMessagePropertyChanged(object sender, PropertyChangedEventArgs e) {
            switch (e.PropertyName) {
                case nameof(msg.IsImportant):
                    strb.Visibility = msg.IsImportant ? Visibility.Visible : Visibility.Collapsed;
                    break;
            }
        }

        private void StoryClicked(object sender, RoutedEventArgs e) {
            Story s = null;
            FrameworkElement senderElement = null;
            if (sender is StoryUC suc) {
                senderElement = suc;
                s = suc.Story;
            } else if (sender is DefaultAttachmentControl dac) {
                s = dac.Tag as Story;
            }
            if (s == null) return;
            if (ViewManagement.GetWindowType() == WindowType.Main && !s.IsDeleted && !s.IsExpired && s.CanSee)
                Pages.StoryViewer.Show(s, senderElement);
        }

        private void FixElements(UIElementCollection elements, bool isInBubble) {
            int i = 0;
            double innerCornerRadius = bubbleRadius - photoLayoutSideMargin;
            double imagesSmallRadius = legoEnabled ? 0 : 4;

            foreach (UIElement el in elements) {
                bool isFirst = i == 0;
                bool isLast = i == elements.Count - 1;

                if (el is RichTextBlock tb && tb.Name == MessageUIConstants.MsgTextBlockControlName) {
                    double firstTop = legoEnabled ? 11 : 7;
                    double lastBottom = legoEnabled ? 13 : 9;
                    tb.Margin = new Thickness(messageElementsSideMargin, isFirst ? firstTop : 5, messageElementsSideMargin, isLast ? lastBottom : 5);
                }
                if (el is Grid pc && pc.Name == MessageUIConstants.PhotosContainerControlName) {
                    double mb = isInBubble ? photoLayoutSideMargin : 0;
                    pc.Margin = new Thickness(pc.Margin.Left, isFirst ? mb : 6, pc.Margin.Right, isLast ? mb : 6);
                    pc.CornerRadius = new CornerRadius(isFirst ? bubbleRadius - 2 : 0,
                        isFirst ? bubbleRadius - 2 : 0,
                        isLast ? bubbleRadius - 2 : 0,
                        isLast ? bubbleRadius - 2 : 0);
                }
                if (el is Border map && map.Name == MessageUIConstants.LocationControlName) {
                    map.Margin = new Thickness(map.Margin.Left, map.Margin.Top, map.Margin.Right, isLast ? 2 : 6);
                    map.CornerRadius = new CornerRadius(isFirst ? innerCornerRadius : imagesSmallRadius,
                        isFirst ? innerCornerRadius : imagesSmallRadius,
                        isLast ? innerCornerRadius : imagesSmallRadius,
                        isLast ? innerCornerRadius : imagesSmallRadius);
                }

                double topPaddingFirst = legoEnabled ? 16 : 12;
                double bottomPaddingLast = legoEnabled ? 16 : 12;
                double bottomPaddingLastReserved = legoEnabled ? 34 : 28;
                if (el is DefaultAttachmentControl uc) {
                    uc.Margin = new Thickness(messageElementsSideMargin, isFirst ? topPaddingFirst : 6, messageElementsSideMargin, isLast ? bottomPaddingLast : 6);
                }
                if (el is ExtendedAttachmentControl eac) {
                    eac.Margin = new Thickness(messageElementsSideMargin, isFirst ? topPaddingFirst : 6, messageElementsSideMargin, isLast ? bottomPaddingLast : 6);
                }
                if (el is ArticlePreview ap) {
                    ap.Margin = new Thickness(photoLayoutSideMargin, isFirst ? photoLayoutSideMargin : 6, photoLayoutSideMargin, isLast ? photoLayoutSideMargin : 6);
                }
                if (el is VideoMessageControl vms) {
                    vms.Margin = new Thickness(isFirst && isLast ? 0 : 4, isFirst ? 0 : 6, isFirst && isLast ? 0 : 4, isLast ? 4 : 6);
                }
                if (el is VoiceMessageControl vmc) {
                    vmc.Margin = new Thickness(messageElementsSideMargin, isFirst ? topPaddingFirst : 6, messageElementsSideMargin, isLast ? bottomPaddingLast : 6);
                }
                if (el is AudioUC auc) {
                    auc.Margin = new Thickness(messageElementsSideMargin, isFirst ? topPaddingFirst : 6, messageElementsSideMargin, isLast ? bottomPaddingLast : 6);
                }
                if (el is ContentControl cc && cc.Name == MessageUIConstants.ForwardedMessageControlName) {
                    cc.Margin = new Thickness(messageElementsSideMargin, isFirst ? topPaddingFirst : 6, messageElementsSideMargin, isLast ? bottomPaddingLastReserved : 6);
                }
                if (el is FrameworkElement fwdh && fwdh.Name == MessageUIConstants.ForwardedMessageHeaderControlName) {
                    fwdh.Margin = new Thickness(messageElementsSideMargin, isFirst ? 12 : fwdh.Margin.Top, messageElementsSideMargin, fwdh.Margin.Bottom);
                }
                if (el is HyperlinkButton rb && rb.Name == MessageUIConstants.ReplyMessageButton) {
                    rb.Margin = new Thickness(rb.Margin.Left, isFirst ? 12 : rb.Margin.Top, rb.Margin.Right, rb.Margin.Bottom);
                }
                if (el is HyperlinkButton hbtn && hbtn.Name != MessageUIConstants.ReplyMessageButton) {
                    hbtn.Margin = new Thickness(messageElementsSideMargin, isFirst ? 7 : 0, messageElementsSideMargin, isLast ? 9 : 5);
                }
                if (el is Button btn && btn.Name == MessageUIConstants.ForwardedMessageMoreButtonControlName) {
                    btn.Margin = new Thickness(btn.Margin.Left, btn.Margin.Top, btn.Margin.Right, isLast ? bottomPaddingLastReserved : 6);
                }
                i++;
            }
        }
    }

    public class LegacyMessageUI : Grid {
        public LegacyMessageUI(LMessage msg, bool showSentDay, int recursive = 0, bool isInOutgoingBubble = false, bool compact = false, bool showForwardedMessages = true, double photosSideMargin = 0) {
            MaxWidth = 1280;
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto, MaxWidth = 40 });
            ColumnDefinitions.Add(new ColumnDefinition());

            // Avatar
            Avatar ava = new Avatar {
                Margin = new Thickness(0, 0, compact ? 6 : 8, 0),
                Width = compact ? 16 : 32, Height = compact ? 16 : 32,
                VerticalAlignment = VerticalAlignment.Top, DisplayName = msg.SenderName
            };

            new System.Action(async () => { await ava.SetUriSourceAsync(msg.SenderAvatar); })();
            ava.Visibility = Visibility.Visible;
            ToolTipService.SetToolTip(ava, msg.SenderName);
            ava.Click += (a, b) => VKLinks.ShowPeerInfoModal(msg.SenderId);
            Children.Add(ava);

            // Sender info and sent time
            StackPanel sinfo = new StackPanel { Visibility = Visibility.Visible, VerticalAlignment = VerticalAlignment.Center };
            HyperlinkButton hbtn = new HyperlinkButton {
                FontWeight = new Windows.UI.Text.FontWeight { Weight = 600 },
                Padding = new Thickness(0),
                FontSize = 13,
                ContentTemplate = (DataTemplate)Application.Current.Resources["TextLikeHyperlinkBtnTemplate"],
                Content = msg.SenderName
            };
            hbtn.RightTapped += (a, b) => b.Handled = false;
            hbtn.Click += (a, b) => VKLinks.ShowPeerInfoModal(msg.SenderId);
            sinfo.Children.Add(hbtn);
            if (!compact) {
                sinfo.Children.Add(new TextBlock {
                    FontWeight = new Windows.UI.Text.FontWeight { Weight = 300 },
                    FontSize = 13,
                    Opacity = 0.8,
                    Text = !showSentDay ? msg.Date.ToShortTimeString() : msg.Date.ToTimeAndDate(),
                });
            }
            sinfo.Margin = new Thickness(0, -3, 0, 0);
            SetColumn(sinfo, 1);
            Children.Add(sinfo);

            // Message content
            StackPanel sp = new StackPanel();
            SetRow(sp, 1);
            SetColumnSpan(sp, 2);

            if (msg.ContainsWidgets()) { // Widgets
                var widgets = msg.Attachments.Where(a => a.Type == AttachmentType.Widget).Select(a => a.Widget);
                foreach (var widget in widgets) {
                    FrameworkElement widgetUI = WidgetRenderer.Render(widget, async (uri) => await VKLinks.LaunchLinkAsync(uri));
                    sp.Children.Add(widgetUI);
                }

                // Return formed UI for widgets
                sp.Margin = new Thickness(-12, 0, -12, 0);
                Children.Add(sp);
                return;
            }

            // Images (if ThumbsPosition == true)
            bool dontAddPreviews = false;
            if (AppParameters.ThumbsPosition) {
                dontAddPreviews = true;
                List<IPreview> previews = new List<IPreview>();

                foreach (Attachment a in msg.Attachments) {
                    switch (a.Type) {
                        case AttachmentType.Photo: if (a.Photo.Sizes != null && a.Photo.Sizes.Count > 0) previews.Add(a.Photo); break;
                        case AttachmentType.Video: previews.Add(a.Video); break;
                        case AttachmentType.Document: if (a.Document.Preview != null) { previews.Add(a.Document); } break;
                    }
                }

                if (previews.Count > 0) {
                    Grid tg = MessageUIHelper.AddThumbnailsGrid(previews, 296, msg.ConversationMessageId);
                    tg.HorizontalAlignment = HorizontalAlignment.Left;
                    tg.Margin = new Thickness(0, 6, 0, 6);
                    sp.Children.Add(tg);
                }
            }

            // Text
            if (!String.IsNullOrEmpty(msg.Text)) {
                RichTextBlock rtb = MessageUIHelper.BuildTextBlock(msg.ParsedTextInfo, isForOutgoingBubble: isInOutgoingBubble);
                rtb.Name = MessageUIConstants.MsgTextBlockControlName;
                rtb.Margin = new Thickness(0, 6, 0, 6);
                sp.Children.Add(rtb);
            }

            double photosContainerWidth = 296;
            photosContainerWidth = photosSideMargin != 0 ? photosContainerWidth - (photosSideMargin * 2) : photosContainerWidth;

            // Attachments
            MessageUIHelper.AddAttachmentsToPanel(msg.ConversationMessageId, sp, msg.Attachments,
                    photosContainerWidth, new Thickness(photosSideMargin, 6, photosSideMargin, 6),
                    176, new Thickness(0, 6, 0, 6),
                    168, new Thickness(0, 6, 0, 6),
                    168, new Thickness(0, 6, 0, 6),
                    296, new Thickness(0, 6, 0, 6),
                    msg.Geo, true, msg.SenderName, dontAddPreviews);

            // Forwarded messages 
            if (msg.ForwardedMessages.Count > 0) {
                System.Diagnostics.Debug.WriteLine($"BuildNonBubbleMessage > Recursive: {recursive}");
                if (showForwardedMessages && msg.ForwardedMessages.Count <= 1 && recursive < 3) {
                    for (int i = 0; i < Math.Min(msg.ForwardedMessages.Count, 1); i++) {
                        LMessage fmsg = msg.ForwardedMessages[i];
                        ContentControl fwdc = new ContentControl {
                            Name = MessageUIConstants.ForwardedMessageControlName,
                            Template = Application.Current.Resources["ForwardedMessagesInBubbleTemplate"] as ControlTemplate,
                            Content = new LegacyMessageUI(fmsg, true, recursive + 1),
                            Margin = new Thickness(0, 6, 0, 6),
                        };
                        sp.Children.Add(fwdc);
                    }
                } else {
                    HyperlinkButton fwdlink = new HyperlinkButton {
                        Style = Application.Current.Resources["AccentHyperlinkStyle"] as Style,
                        Margin = new Thickness(0, 3, 0, 5),
                        Padding = new Thickness(0),
                        Content = msg.ForwardedMessages.Count > 1 ?
                        $"{msg.ForwardedMessages.Count} {Locale.GetDeclension(msg.ForwardedMessages.Count, "forwarded_msgs_link").ToLower()}" :
                        Locale.Get("forwarded_msgs_link_nom"),
                    };
                    fwdlink.Click += (a, b) => MessageUIHelper.ShowForwardedMessages(msg.ForwardedMessages);
                    sp.Children.Add(fwdlink);
                }
            }

            // Reply message 
            if (msg.ReplyMessage != null) {
                HyperlinkButton replink = new HyperlinkButton {
                    Style = Application.Current.Resources["AccentHyperlinkStyle"] as Style,
                    Margin = new Thickness(0, 0, 0, 6),
                    Padding = new Thickness(0),
                    Content = Locale.Get("reply_msg_link"),
                };
                replink.Click += (a, b) => MessageUIHelper.ShowForwardedMessages(new List<LMessage> { msg.ReplyMessage });
                sp.Children.Add(replink);
            }

            if (sp.Children.Count > 0) {
                FrameworkElement lfe = sp.Children.Last() as FrameworkElement;
                lfe.Margin = new Thickness(lfe.Margin.Left, lfe.Margin.Top, lfe.Margin.Right, 0);
            } else {
                TextBlock tb = new TextBlock { Text = Locale.Get("empty_message"), FontStyle = Windows.UI.Text.FontStyle.Italic, Opacity = 0.7 };
                tb.Margin = new Thickness(0, 6, 0, 0);
                sp.Children.Add(tb);
            }

            Children.Add(sp);
        }
    }
}