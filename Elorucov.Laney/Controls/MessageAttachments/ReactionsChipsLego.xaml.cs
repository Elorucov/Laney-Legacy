using Elorucov.Laney.Models;
using Elorucov.Laney.Services.Common;
using Elorucov.Laney.Services.UI;
using Elorucov.VkAPI.Methods;
using System;
using System.Collections.ObjectModel;
using Windows.UI;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Imaging;

// The User Control item template is documented at https://go.microsoft.com/fwlink/?LinkId=234236

namespace Elorucov.Laney.Controls.MessageAttachments {
    public sealed partial class ReactionsChipsLego : UserControl {
        public static DependencyProperty ReactionsProperty = DependencyProperty.Register(nameof(Reactions), typeof(ObservableCollection<Reaction>), typeof(ReactionsChipsLego), new PropertyMetadata(null));

        public ObservableCollection<Reaction> Reactions {
            get { return (ObservableCollection<Reaction>)GetValue(ReactionsProperty); }
            set { SetValue(ReactionsProperty, value); }
        }

        public static DependencyProperty SelectedReactionIdProperty = DependencyProperty.Register(nameof(SelectedReactionId), typeof(int), typeof(ReactionsChipsLego), new PropertyMetadata(-1));

        public int SelectedReactionId {
            get { return (int)GetValue(SelectedReactionIdProperty); }
            set { SetValue(SelectedReactionIdProperty, value); }
        }

        public static DependencyProperty ButtonsStyleProperty = DependencyProperty.Register(nameof(ButtonsStyle), typeof(Style),
            typeof(ReactionsChipsLego), new PropertyMetadata(App.Current.Resources["LegoReactionButtonStyle"] as Style));

        public Style ButtonsStyle {
            get { return (Style)GetValue(ButtonsStyleProperty); }
            set { SetValue(ButtonsStyleProperty, value); }
        }

        private readonly long _peerId;
        private readonly int _convoMessageId;

        public ReactionsChipsLego(long peerId, int cmId) {
            this.InitializeComponent();
            _peerId = peerId;
            _convoMessageId = cmId;
        }

        private void Image_DataContextChanged(FrameworkElement sender, DataContextChangedEventArgs args) {
            Image image = sender as Image;
            if (args.NewValue == null) {
                image.Visibility = Visibility.Collapsed;
                image.Tag = args.NewValue;
                return;
            }

            Reaction reaction = args.NewValue as Reaction;
            if (image.Tag != null && image.Tag is Reaction or && reaction.Id == or.Id) return;
            image.Tag = args.NewValue;
            image.Visibility = Visibility.Visible;

            Uri reactionImage = reaction.ImagePath;
            if (reactionImage != null) image.Source = new SvgImageSource {
                UriSource = reactionImage,
            };
        }

        private void Button_Loaded(object sender, RoutedEventArgs e) {
            Button button = sender as Button;
            DetachButton(button);
            CheckButton(button, SelectedReactionId);

            button.Tag = RegisterPropertyChangedCallback(SelectedReactionIdProperty, (s, a) => {
                CheckButton(button, (int)GetValue(a));
            });

            CursorHelper.Register(button, CursorHelper.HandCursor);

            button.Unloaded -= Button_Unloaded;
            button.Unloaded += Button_Unloaded;
        }

        private void Button_Unloaded(object sender, RoutedEventArgs e) {
            DetachButton(sender as Button);
        }

        private void DetachButton(Button button) {
            if (button.Tag is long token) {
                UnregisterPropertyChangedCallback(SelectedReactionIdProperty, token);
                button.Tag = null;
            }
        }

        private void CheckButton(Button button, int reactionId) {
            Reaction reaction = button.DataContext as Reaction;
            if (reaction == null) return;

            if (reactionId == reaction.Id) {
                button.Background = new SolidColorBrush(Colors.White);
                button.Foreground = new SolidColorBrush(Colors.Black);
            } else {
                button.ClearValue(Button.BackgroundProperty);
                button.ClearValue(Button.ForegroundProperty);
            }
        }

        private async void Button_Click(object sender, RoutedEventArgs e) {
            if (!((sender as FrameworkElement).DataContext is Reaction reaction)) return;
            Root.IsEnabled = false;
            try {
                if (reaction.Id == SelectedReactionId) {
                    var response = await Messages.DeleteReaction(_peerId, _convoMessageId);
                    Functions.ShowHandledErrorTip(response);
                } else {
                    var response = await Messages.SendReaction(_peerId, _convoMessageId, reaction.Id);
                    Functions.ShowHandledErrorTip(response);
                }
            } finally {
                Root.IsEnabled = true;
            }
        }
    }
}