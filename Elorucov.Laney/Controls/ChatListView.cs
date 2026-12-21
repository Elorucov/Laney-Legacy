using Elorucov.Laney.Models;
using Elorucov.Laney.Services.Common;
using Elorucov.Laney.Services.Logger;
using Elorucov.Laney.Services.UI;
using Elorucov.Laney.ViewModel;
using System;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Windows.Foundation;
using Windows.UI;
using Windows.UI.Popups;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Animation;

namespace Elorucov.Laney.Controls {
    public class ChatListView : ListView {
        public ConversationViewModel ViewModel => DataContext as ConversationViewModel;

        public ScrollViewer ScrollingHost => (ScrollViewer)GetTemplateChild("ScrollViewer");
        public ItemsStackPanel ItemsStack => ItemsPanelRoot as ItemsStackPanel;

        private DisposableMutex _loadMoreLock = new DisposableMutex();
        private bool isWindowActive = false;

        private ConversationViewModel _vm;   // чат, с позицией которого сейчас работаем
        private int _switchVersion;          // отменяет восстановление, если чат снова сменился
        private bool _isScrollStateReady;    // пока false — не сохраняем позицию и не подгружаем
        private bool _hasExplicitScroll;     // был ScrollToMessage, старую позицию не восстанавливаем
        private int _pendingScrolls;         // незавершённые ScrollToMessage, пока они есть — не подгружаем
        private int _scrollRequest;          // новый ScrollToItem отменяет предыдущий
        private MessagesCollection _observedMessages; // для "слежки" за соседями сообщений
        private bool _isGroupingRefreshQueued;

        // Отступ снизу для аватарок входящих в чате
        public static readonly DependencyProperty StickyBottomOffsetProperty = DependencyProperty.Register(nameof(StickyBottomOffset), typeof(double),
            typeof(ChatListView), new PropertyMetadata(0d, (d, e) => ((ChatListView)d)._avatarLayer?.Update()));

        public double StickyBottomOffset {
            get { return (double)GetValue(StickyBottomOffsetProperty); }
            set { SetValue(StickyBottomOffsetProperty, value); }
        }

        private readonly StickyAvatarLayer _avatarLayer;

        public ChatListView() {
            if (AppParameters.StickyAvatars) {
                _avatarLayer = new StickyAvatarLayer(this);
            }
            DefaultStyleKey = typeof(ListView);

            DataContextChanged += OnDataContextChanged;
            ContainerContentChanging += ChatListView_ContainerContentChanging;
            Loaded += OnLoaded;
        }

        private void OnDataContextChanged(FrameworkElement sender, DataContextChangedEventArgs args) {
            var vm = ViewModel;
            if (vm == _vm) return;

            if (_vm != null) {
                SaveScrollState(); // сработает, только если на экране ещё элементы старого чата
                _vm.DismissNewMessagesSeparator(); // при смене чата контейнеры переиспользуются
                _vm.PropertyChanged -= OnViewModelPropertyChanged;
            }

            _vm = vm;
            _avatarLayer?.Reset();
            ObserveMessages(vm?.Messages);
            _isScrollStateReady = false;
            _hasExplicitScroll = false;
            int version = ++_switchVersion;
            if (vm == null || vm.ConversationId == 0) return; // пустая заглушка

            vm.PropertyChanged += OnViewModelPropertyChanged;

            // Коллбэк остаётся у VM и после переключения, поэтому он помнит свой чат.
            vm.ScrollToMessageCallback = (id, smooth, isNew) => ScrollToMessage(vm, id, smooth, isNew);
            RestoreScrollState(vm, vm.Messages?.Count > 0, version);
        }

        // Items и DataContext обновляются не одновременно, поэтому проверяем, чьи элементы в списке.
        internal bool ItemsBelongTo(ConversationViewModel vm) {
            return Items.Count > 0 && Items[0] is LMessage m && m.PeerId == vm.ConversationId;
        }

        private void SaveScrollState() {
            var vm = _vm;
            var scroll = ScrollingHost;
            var panel = ItemsStack;
            if (!_isScrollStateReady || vm == null || scroll == null || panel == null || !ItemsBelongTo(vm)) return;

            int first = panel.FirstVisibleIndex;
            int last = panel.LastVisibleIndex;
            if (first < 0 || last < 0 || first >= Items.Count || last >= Items.Count) return;

            var firstMsg = (LMessage)Items[first];
            vm.FirstVisibleMessage = firstMsg;
            vm.LastVisibleMessage = (LMessage)Items[last];

            for (int i = first; i <= last; i++) {
                if (Items[i] is LMessage visible && vm.ShouldShowNewMessagesSeparator(visible)) vm.MarkNewMessagesSeparatorSeen();
            }

            if (ContainerFromIndex(first) is FrameworkElement container) {
                vm.ScrollAnchorMessageId = firstMsg.ConversationMessageId;
                vm.ScrollAnchorOffset = container.TransformToVisual(scroll).TransformPoint(new Point(0, 0)).Y;
            }

            vm.IsScrolledToBottom = scroll.ScrollableHeight - scroll.VerticalOffset < 10
                && (Items[Items.Count - 1] as LMessage)?.ConversationMessageId == vm.LastMessage?.ConversationMessageId;
        }

        private async void RestoreScrollState(ConversationViewModel vm, bool wasLoaded, int version) {
            try {
                await Task.Yield(); // даём обновиться ItemsSource
                while (version == _switchVersion && (ItemsStack == null || ScrollingHost == null || !ItemsBelongTo(vm))) {
                    await Task.Delay(50);
                }
                if (version != _switchVersion) return;

                // Чат, который только загружается, позиционируется через ScrollToMessageCallback.
                if (wasLoaded && !_hasExplicitScroll) {
                    UpdateLayout();
                    bool hasState = vm.ScrollAnchorMessageId > 0;
                    bool toBottom = hasState && vm.IsScrolledToBottom;
                    int id = hasState ? vm.ScrollAnchorMessageId : vm.InRead;
                    LMessage target = toBottom
                        ? Items[Items.Count - 1] as LMessage
                        : Items.OfType<LMessage>().FirstOrDefault(m => m.ConversationMessageId == id);

                    if (target != null) {
                        ItemsStack.ItemsUpdatingScrollMode = toBottom
                            ? ItemsUpdatingScrollMode.KeepLastItemInView
                            : ItemsUpdatingScrollMode.KeepItemsInView;

                        ScrollIntoView(target, toBottom ? ScrollIntoViewAlignment.Default : ScrollIntoViewAlignment.Leading);
                        UpdateLayout(); // контейнер создан и измерен

                        if (toBottom) {
                            ScrollingHost.ChangeView(null, ScrollingHost.ScrollableHeight, null, true);
                        } else {
                            double offset = hasState ? vm.ScrollAnchorOffset : 0;
                            await ScrollToItem(target, VerticalAlignment.Top, false, offset, ScrollIntoViewAlignment.Leading, true);
                        }
                    }
                }
                await Task.Delay(100); // ChangeView применяется асинхронно
                while (_pendingScrolls > 0 && version == _switchVersion) await Task.Delay(30);
            } catch (Exception ex) {
                Log.Error(ex, "ChatListView.RestoreScrollState failed.");
            }
            if (version == _switchVersion) {
                _isScrollStateReady = true;
                SaveScrollState();
                await LoadMoreIfNeededAsync(vm);
            }
        }

        // Разделитель определился позже, чем построен контейнер (догрузили старые сообщения).
        private void OnViewModelPropertyChanged(object sender, PropertyChangedEventArgs e) {
            var vm = _vm;
            if (sender != vm) return;
            if (e.PropertyName == nameof(ConversationViewModel.Messages)) ObserveMessages(vm.Messages);
            if (e.PropertyName != nameof(ConversationViewModel.NewMessagesSeparatorId)) return;

            QueueGroupingRefresh(); // разделитель разрывает группу отправителя
            var msg = vm.Messages.FirstOrDefault(m => vm.ShouldShowNewMessagesSeparator(m));
            if (msg != null && ContainerFromItem(msg) != null) msg.NotifyReRender(); // перестроит с разделителем
        }

        #region Group by sender

        private void ObserveMessages(MessagesCollection messages) {
            if (_observedMessages != null) _observedMessages.CollectionChanged -= OnMessagesChanged;
            _observedMessages = messages;
            if (messages != null) messages.CollectionChanged += OnMessagesChanged;
        }

        private void OnMessagesChanged(object sender, NotifyCollectionChangedEventArgs e) {
            QueueGroupingRefresh();
        }

        private FrameworkElement BuildMessageUI(LMessage msg) {
            GetNeighbors(msg, out LMessage prev, out LMessage next);

            bool isAvatarLayerAttached = _avatarLayer != null && _avatarLayer.IsAttached;
            return MessageUIHelper.Build(msg, prev, ScrollingHost, next: next, stickyAvatar: isAvatarLayerAttached);
        }

        private void GetNeighbors(LMessage msg, out LMessage prev, out LMessage next) {
            prev = null;
            next = null;

            var vm = ViewModel;
            var messages = vm?.Messages;
            if (messages == null) return;

            int index = messages.IndexOf(msg);
            if (index < 0) return;

            if (index > 0 && !vm.ShouldShowNewMessagesSeparator(msg)) prev = messages[index - 1];
            if (index < messages.Count - 1 && !vm.ShouldShowNewMessagesSeparator(messages[index + 1])) next = messages[index + 1];
        }

        // Подгрузка вставляет сообщения по одному, поэтому объединяем обновления.
        private void QueueGroupingRefresh() {
            if (_isGroupingRefreshQueued) return;
            _isGroupingRefreshQueued = true;
            var ignored = Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal, RefreshGrouping);
        }

        // Уже построенные UI не получают ContainerContentChanging при изменении соседей.
        private void RefreshGrouping() {
            _isGroupingRefreshQueued = false;

            var panel = ItemsStack;
            if (panel == null || panel.FirstCacheIndex < 0) return;

            for (int i = panel.FirstCacheIndex; i <= panel.LastCacheIndex; i++) {
                if (!(ContainerFromIndex(i) is ListViewItem lvi
                    && lvi.ContentTemplateRoot is Microsoft.UI.Xaml.Controls.SwipeControl swc
                    && swc.Tag is LMessage msg)) continue;

                var bubble = swc.Content as BubbleMessageUI
                    ?? (swc.Content as StackPanel)?.Children.OfType<BubbleMessageUI>().FirstOrDefault();
                if (bubble == null) continue;

                GetNeighbors(msg, out LMessage prev, out LMessage next);
                bubble.IsAvatarHidden = MessageUIHelper.IsSameSenderGroup(msg, next);
                if (bubble.IsNameHidden != MessageUIHelper.IsSameSenderGroup(prev, msg)) msg.NotifyReRender();
            }
        }

        #endregion

        // Render message with new messages separator if needed.
        private object RenderMessage(LMessage msg, UIElement messageUI) {
            if (ViewModel == null || !ViewModel.ShouldShowNewMessagesSeparator(msg)) return messageUI;

            var separator = new ContentControl {
                MaxWidth = 1280,
                Template = (ControlTemplate)Application.Current.Resources[App.LegoStyleEnabled ? "UnreadMessagesSeparatorLegoTemplate" : "UnreadMessagesSeparatorTemplate"],
            };
            separator.DoubleTapped += (a, b) => b.Handled = true;
            separator.ContextRequested += (a, b) => b.Handled = true;

            var panel = new StackPanel { Tag = NewMessagesSeparatorTag };
            panel.Children.Add(separator);
            panel.Children.Add(messageUI);
            return panel;
        }

        private const string NewMessagesSeparatorTag = "NewMessagesSeparator";

        private void ChatListView_ContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args) {
            if (args.InRecycleQueue) {
                if (args.ItemContainer?.ContentTemplateRoot is Microsoft.UI.Xaml.Controls.SwipeControl recycled) {
                    // Удалённое или заменённое при перезагрузке сообщение не считается.
                    if (recycled.Content is StackPanel panel && NewMessagesSeparatorTag.Equals(panel.Tag)
                        && recycled.Tag is LMessage old && _vm != null && old.PeerId == _vm.ConversationId && _vm.Messages.Contains(old)) {
                        _vm.DismissNewMessagesSeparator();
                    }
                    recycled.Tag = null;
                    recycled.RightItems = null;
                    recycled.Content = null;
                }
                return;
            }

            var msg = args.Item as LMessage;
            if (ViewModel == null) return;
            if (msg == null) {
                Log.Warn($"No message associated for ListView item container! InRecycleQueue: {args.InRecycleQueue}; Index: {args.ItemIndex}; Phase: {args.Phase}");
                return;
            }
            bool isGroupChannel = ViewModel.ChatSettings != null && ViewModel.ChatSettings.IsGroupChannel;

            if (args.ItemContainer != null &&
                args.ItemContainer is ListViewItem lvi &&
                lvi.ContentTemplateRoot is Microsoft.UI.Xaml.Controls.SwipeControl swc &&
                msg != null) {
                if (isGroupChannel || msg.IsExpired || msg.Action != null || ViewModel.ConversationId == Int32.MaxValue) {
                    swc.RightItems = null;
                } else {
                    var replyCommand = new Microsoft.UI.Xaml.Controls.SwipeItem {
                        BehaviorOnInvoked = Microsoft.UI.Xaml.Controls.SwipeBehaviorOnInvoked.Close,
                        Background = new SolidColorBrush(Colors.Transparent),
                    };
                    replyCommand.Invoked += (a, b) => {
                        ViewModel.MessageFormViewModel.AddReplyMessage(msg);
                    };
                    swc.RightItems = new Microsoft.UI.Xaml.Controls.SwipeItems {
                        Mode = Microsoft.UI.Xaml.Controls.SwipeMode.Execute
                    };
                    swc.RightItems.Add(replyCommand);
                }

                Debug.WriteLine($"Build UI for {msg.PeerId}_{msg.ConversationMessageId}");
                Stopwatch sw = Stopwatch.StartNew();

                args.ItemContainer.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                args.ItemContainer.MinHeight = 0;
                args.ItemContainer.BorderThickness = new Thickness(0);

                swc.Tag = msg;
                try {
                    swc.Content = RenderMessage(msg, BuildMessageUI(msg));

                    // Disappearing message
                    if (msg.TTL > 0) {
                        TimeSpan expiration = DateTime.Now - msg.Date;
                        int remaining = msg.TTL - Convert.ToInt32(expiration.TotalSeconds);
                    }

                    sw.Stop();
                    Debug.WriteLine($"UI for {msg.PeerId}_{msg.ConversationMessageId} built in {sw.ElapsedMilliseconds} ms.");

                    msg.MessageEditedCallback = async () => {
                        if (msg.Action != null) await Task.Delay(500); // иногда в кэше не оказывается member_id
                        if (swc.Tag != msg) return; // контейнер уже отдан другому сообщению
                        swc.Content = RenderMessage(msg, BuildMessageUI(msg));
                        if (msg.TTL > 0) {
                            TimeSpan expiration = DateTime.Now - msg.Date;
                            int remaining = msg.TTL - Convert.ToInt32(expiration.TotalSeconds);
                        }
                    };
                } catch (Exception ex) {
                    HyperlinkButton hbtn = new HyperlinkButton {
                        Padding = new Thickness(0),
                        FontSize = 13,
                        ContentTemplate = (DataTemplate)Application.Current.Resources["TextLikeHyperlinkBtnTemplate"],
                        Content = "An error occured when rendering this message. Click here for more info."
                    };
                    hbtn.Click += async (a, b) => {
                        await new MessageDialog($"{ex.Message}\n\nStackTrace:\n{ex.StackTrace}", $"HResult: 0x{ex.HResult.ToString("x8")}").ShowAsync();
                    };
                    swc.Content = RenderMessage(msg, new ContentControl {
                        Template = (ControlTemplate)Application.Current.Resources["ActionMessageTemplate"],
                        HorizontalAlignment = HorizontalAlignment.Stretch,
                        Content = hbtn
                    });
                }
            }
        }

        private void OnLoaded(object sender, RoutedEventArgs e) {
            SetScrollMode();
        }

        protected override void OnApplyTemplate() {
            ScrollingHost.ViewChanged += ScrollingHost_ViewChanged;

            // Костыль для того, чтобы сообщения не отмечались прочитанными при неактивном окне.
            Window.Current.Activated += (a, b) => {
                isWindowActive = b.WindowActivationState != Windows.UI.Core.CoreWindowActivationState.Deactivated;
                if (ItemsStack == null) return;
                if (ItemsStack.ItemsUpdatingScrollMode == ItemsUpdatingScrollMode.KeepLastItemInView && !isWindowActive)
                    ItemsStack.ItemsUpdatingScrollMode = ItemsUpdatingScrollMode.KeepScrollOffset;
            };
            base.OnApplyTemplate();
            _avatarLayer?.Attach(ScrollingHost);
        }

        private async void ScrollingHost_ViewChanged(object sender, ScrollViewerViewChangedEventArgs e) {
            var vm = _vm;
            if (!_isScrollStateReady || _pendingScrolls > 0 || vm == null || vm != ViewModel || !ItemsBelongTo(vm)) return;

            SaveScrollState();
            if (!e.IsIntermediate) await LoadMoreIfNeededAsync(vm);
        }

        private async Task LoadMoreIfNeededAsync(ConversationViewModel vm) {
            try {
                using (await _loadMoreLock.WaitAsync()) {
                    // пока ждали блокировку, чат мог смениться
                    if (vm != _vm || !_isScrollStateReady || _pendingScrolls > 0 || !ItemsBelongTo(vm)) return;

                    if (ScrollingHost.VerticalOffset < ScrollingHost.ActualHeight) {
                        Debug.WriteLine("Load previous");
                        SetScrollMode(ItemsUpdatingScrollMode.KeepLastItemInView, true);
                        await vm.LoadPreviousMessagesAsync();
                    } else if (ScrollingHost.VerticalOffset > ScrollingHost.ScrollableHeight - 10) {
                        if ((Items.Last() as LMessage).ConversationMessageId == vm.LastMessage?.ConversationMessageId) {
                            SetScrollMode(ItemsUpdatingScrollMode.KeepLastItemInView, true);
                        } else {
                            Debug.WriteLine("Load next");
                            SetScrollMode(ItemsUpdatingScrollMode.KeepItemsInView, true);
                            await vm.LoadNextMessagesAsync();
                        }
                    }
                }
            } catch (Exception ex) {
                Log.Error($"Error in LoadMoreIfNeededAsync! 0x{ex.HResult.ToString("x8")}");
            }
        }

        private ItemsUpdatingScrollMode? _pendingMode;
        private bool? _pendingForce;

        public void SetScrollMode() {
            if (_pendingMode is ItemsUpdatingScrollMode mode && _pendingForce is bool force) {
                _pendingMode = null;
                _pendingForce = null;

                SetScrollMode(mode, force);
            }
        }

        public void SetScrollMode(ItemsUpdatingScrollMode mode, bool force) {
            if (ItemsStack == null) {
                _pendingMode = mode;
                _pendingForce = force;

                return;
            }

            var scroll = ScrollingHost;
            if (scroll == null) {
                _pendingMode = mode;
                _pendingForce = force;

                return;
            }

            if (mode == ItemsUpdatingScrollMode.KeepItemsInView && (force || scroll.VerticalOffset < 200)) {
                Debug.WriteLine("Changed scrolling mode to KeepItemsInView");
                ItemsStack.ItemsUpdatingScrollMode = ItemsUpdatingScrollMode.KeepItemsInView;
            } else if (mode == ItemsUpdatingScrollMode.KeepLastItemInView && (force || scroll.ScrollableHeight - scroll.VerticalOffset < 200)) {
                Debug.WriteLine($"Changed scrolling mode to KeepLastItemInView. isWindowActive: {isWindowActive}");
                if (isWindowActive) ItemsStack.ItemsUpdatingScrollMode = ItemsUpdatingScrollMode.KeepLastItemInView;
            }
        }

        private void ScrollToMessage(ConversationViewModel vm, int messageId, bool smoothScroll, bool isNewMessage) {
            if (vm != _vm) return; // сообщение из фонового чата

            _pendingScrolls++; // сразу, до того как отработает RestoreScrollState или ViewChanged
            if (!isNewMessage) _hasExplicitScroll = true;

            // Через Dispatcher: заодно ItemsSource успевает обновиться.
            var ignored = Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal, async () => {
                try {
                    Debug.WriteLine($"ScrollToMessage callback {vm.ConversationId}_{messageId}. Current VM: {_vm?.ConversationId}");
                    if (vm != _vm) return;
                    if (isNewMessage && vm.LastVisibleMessage?.ConversationMessageId != messageId) return;

                    // Сообщения InRead может не быть (например, удалено), тогда берём ближайшее.
                    var m = isNewMessage
                        ? vm.Messages.FirstOrDefault(q => q.ConversationMessageId == messageId)
                        : vm.Messages.FirstOrDefault(q => q.ConversationMessageId >= messageId) ?? vm.Messages.LastOrDefault();
                    if (m == null) return;

                    await ScrollToItem(m, VerticalAlignment.Center, !isNewMessage, null, ScrollIntoViewAlignment.Leading, !smoothScroll);
                } catch (Exception ex) {
                    Log.Error(ex, $"ScrollToMessage failed. MsgID: {vm.ConversationId}_{messageId}");
                } finally {
                    _pendingScrolls--;
                    if (_pendingScrolls == 0 && vm == _vm) await LoadMoreIfNeededAsync(vm);
                }
            });
        }

        public async Task ScrollToItem(object item, VerticalAlignment alignment, bool highlight, double? pixel = null, ScrollIntoViewAlignment direction = ScrollIntoViewAlignment.Leading, bool disableAnimation = false) {
            var scrollViewer = ScrollingHost;
            if (scrollViewer == null) return;

            int request = ++_scrollRequest;
            if (!Theme.IsAnimationsEnabled) disableAnimation = true;

            // Иначе панель может утащить список обратно к концу.
            if (ItemsStack != null && Items.Count > 0 && Items.Last() != item)
                ItemsStack.ItemsUpdatingScrollMode = ItemsUpdatingScrollMode.KeepItemsInView;

            // Высоты ещё не созданных элементов панель лишь оценивает, поэтому после прокрутки
            // позиция может уточниться. Повторяем, пока смещение не совпадёт с расчётным.
            for (int attempt = 0; attempt < 6; attempt++) {
                if (request != _scrollRequest || !Items.Contains(item)) return;

                var container = ContainerFromItem(item) as SelectorItem;
                if (container == null) {
                    ScrollIntoView(item, direction); // заставляет создать контейнер
                }
                UpdateLayout();

                container = ContainerFromItem(item) as SelectorItem;
                if (container == null || container.ActualHeight <= 0) {
                    await Task.Delay(32);
                    continue;
                }

                double target = GetOffsetFor(container, scrollViewer, alignment, pixel);
                if (attempt > 0 && Math.Abs(scrollViewer.VerticalOffset - target) < 1) break;

                scrollViewer.ChangeView(null, target, null, disableAnimation);
                if (!disableAnimation) break; // повторный вызов перезапустил бы анимацию
                await Task.Delay(32);
            }

            if (highlight && request == _scrollRequest && ContainerFromItem(item) is SelectorItem result) {
                Highlight(result.ContentTemplateRoot is Microsoft.UI.Xaml.Controls.SwipeControl root ? (Control)root : result);
            }
        }

        private double GetOffsetFor(SelectorItem container, ScrollViewer scrollViewer, VerticalAlignment alignment, double? pixel) {
            double y = container.TransformToVisual((UIElement)scrollViewer.Content).TransformPoint(new Point(0, 0)).Y;

            if (alignment == VerticalAlignment.Top) {
                y -= pixel ?? 0;
            } else if (alignment == VerticalAlignment.Center) {
                y -= container.ActualHeight < ActualHeight - 48 ? (ActualHeight - container.ActualHeight) / 2d : 48 + 4;
            } else if (alignment == VerticalAlignment.Bottom) {
                y -= ActualHeight - container.ActualHeight;
                y += pixel ?? 0;
            }

            return Math.Max(0, Math.Min(y, scrollViewer.ScrollableHeight));
        }

        private void Highlight(Control element) {
            element.Background = new SolidColorBrush { Color = (Color)element.Resources["SystemAccentColor"], Opacity = 0.7 };

            ColorAnimation ca = new ColorAnimation {
                To = Colors.Transparent,
                Duration = TimeSpan.FromSeconds(3)
            };

            Storyboard.SetTarget(ca, element.Background);
            Storyboard.SetTargetProperty(ca, "Color");

            Storyboard sb = new Storyboard();
            sb.Children.Add(ca);

            sb.Begin();
        }
    }
}