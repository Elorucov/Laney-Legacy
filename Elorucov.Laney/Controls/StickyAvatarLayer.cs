using Elorucov.Laney.Models;
using Elorucov.Laney.Services;
using Elorucov.Laney.Services.Common;
using Elorucov.Laney.Services.Logger;
using Elorucov.Laney.Services.Network;
using Elorucov.Laney.Services.UI;
using Elorucov.Toolkit.UWP.Controls;
using System;
using System.Collections.Generic;
using System.Linq;
using Windows.Foundation;
using Windows.UI.Composition;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Hosting;
using Windows.UI.Xaml.Media;

namespace Elorucov.Laney.Controls {
    // Sticky avatars (for incoming messages in chats) in a layer above the message list rather than within the messages themselves.
    // This is necessary because in a virtualized list, required containers (the first and last messages of a group) might not even exist.
    // The avatar's position is calculated by the compositor based on the `ScrollViewer` offset (ExpressionAnimation):
    // top = max(top of the first message, min(pinning line - avatar height, bottom of the last message - avatar height))
    
    internal sealed class StickyAvatarLayer {
        private const float Far = 1e7f;          // "infinity" for unplated containers
        private const double AvatarSize = 32;
        private const double AvatarLeftMargin = 16; // these 2 consts is dirty but ok (from MessageUI).

        private class Entry {
            public Avatar Control;
            public ExpressionAnimation Animation;
            public bool Started;
            public float FirstTop, LastTop, PinTop;
            public double Left = double.NaN;
        }

        private readonly ChatListView _list;
        private readonly Dictionary<int, Entry> _entries = new Dictionary<int, Entry>(); // key - first message's id in group
        private Canvas _canvas;
        private ScrollViewer _scroll;
        private CompositionPropertySet _scrollProps;
        private bool _useTranslation;

        public StickyAvatarLayer(ChatListView list) {
            _list = list;
            _useTranslation = true;
        }

        public bool IsAttached => _canvas != null;

        public void Attach(ScrollViewer scroll) {
            if (scroll == null || _scroll == scroll) return;

            var border = scroll.Parent as Border;
            if (border == null) {
                System.Diagnostics.Debug.WriteLine("StickyAvatarLayer: unexpected ListView template.");
                return;
            }

            _canvas = new Canvas {
                MaxWidth = 1280 // also dirty but ok (default MaxWidth for BubbleMessageUI)
            };
            _canvas.SizeChanged += (a, b) => {
                _canvas.Clip = new RectangleGeometry { Rect = new Rect(0, 0, b.NewSize.Width, b.NewSize.Height) };
            };

            var grid = new Grid();
            border.Child = null;
            grid.Children.Add(scroll);
            grid.Children.Add(_canvas);
            border.Child = grid;

            _scroll = scroll;
            _scrollProps = ElementCompositionPreview.GetScrollViewerManipulationPropertySet(scroll);
            scroll.LayoutUpdated += (a, b) => Update();
        }

        public void Reset() {
            foreach (var e in _entries.Values) Dispose(e);
            _entries.Clear();
        }

        public void Update() {
            if (_canvas == null) return;

            try {
                var vm = _list.ViewModel;
                var panel = _list.ItemsStack;
                var items = _list.Items;
                if (vm == null || vm.ConversationId == 0 || !vm.ConversationId.IsChat() || vm.Messages == null || panel == null
                    || panel.FirstCacheIndex < 0 || panel.LastCacheIndex < panel.FirstCacheIndex || panel.LastCacheIndex >= items.Count
                    || !_list.ItemsBelongTo(vm)) {
                    Reset();
                    return;
                }

                var messages = vm.Messages;
                float pinTop = (float)(_scroll.ActualHeight - _list.StickyBottomOffset - AvatarSize);
                var alive = new HashSet<int>();

                int i = panel.FirstCacheIndex;
                int last = panel.LastCacheIndex;
                while (i <= last) {
                    var msg = items[i] as LMessage;
                    if (msg == null || !HasAvatar(msg)) {
                        i++;
                        continue;
                    }

                    int j = i;
                    while (j < last && IsSameGroup(vm, items[j] as LMessage, items[j + 1] as LMessage)) j++;

                    // the containers for the first and last messages may not have been created, so the group boundaries are derived from the data.
                    int idx = messages.IndexOf(msg);
                    if (idx >= 0) {
                        int f = idx, l = idx;
                        while (f > 0 && IsSameGroup(vm, messages[f - 1], messages[f])) f--;
                        while (l < messages.Count - 1 && IsSameGroup(vm, messages[l], messages[l + 1])) l++;
                        Place(messages[f], messages[l], msg, pinTop, alive);
                    }
                    i = j + 1;
                }

                foreach (int key in _entries.Keys.Where(k => !alive.Contains(k)).ToList()) {
                    Dispose(_entries[key]);
                    _entries.Remove(key);
                }
            } catch (Exception ex) {
                Log.Error($"StickyAvatarLayer.Update failed. 0x{ex.HResult.ToString("x8")}: {ex.Message}");
            }
        }

        private void Place(LMessage first, LMessage lastMsg, LMessage visible, float pinTop, HashSet<int> alive) {
            var anyContainer = _list.ContainerFromItem(visible) as FrameworkElement;
            if (anyContainer == null || anyContainer.ActualHeight <= 0) return;

            double margin = App.LegoStyleEnabled ? 2 : 4; // верхний отступ BubbleMessageUI (from MessageUI)
            double offset = _scroll.VerticalOffset;

            // Координаты в системе содержимого списка: позиция в окне + смещение скролла.
            float firstTop = -Far;
            if (_list.ContainerFromItem(first) is FrameworkElement fc && fc.ActualHeight > 0) {
                firstTop = (float)(Top(fc) + offset + margin);
            }
            float lastTop = Far;
            if (_list.ContainerFromItem(lastMsg) is FrameworkElement lc && lc.ActualHeight > 0) {
                lastTop = (float)(Top(lc) + lc.ActualHeight + offset - margin - AvatarSize);
            }

            int key = first.ConversationMessageId;
            alive.Add(key);

            if (!_entries.TryGetValue(key, out Entry entry)) {
                entry = Create(visible);
                _entries[key] = entry;
            }

            // У BubbleMessageUI установлен MaxWidth, и сообщения центрируются при очень широком окне, учитываем этот момент.
            double centeringShift = Math.Max(0, (anyContainer.ActualWidth - MessageUIConstants.MaxWidth) / 2);
            double left = anyContainer.TransformToVisual(_canvas).TransformPoint(new Point(0, 0)).X + centeringShift + AvatarLeftMargin;
            if (entry.Left != left) {
                entry.Left = left;
                Canvas.SetLeft(entry.Control, left);
            }

            if (entry.Started && Math.Abs(entry.FirstTop - firstTop) < 0.5f && Math.Abs(entry.LastTop - lastTop) < 0.5f
                && Math.Abs(entry.PinTop - pinTop) < 0.5f) return;

            entry.FirstTop = firstTop;
            entry.LastTop = lastTop;
            entry.PinTop = pinTop;
            Start(entry);
        }

        private double Top(FrameworkElement element) {
            return element.TransformToVisual(_scroll).TransformPoint(new Point(0, 0)).Y;
        }

        private Entry Create(LMessage msg) {
            var ava = new Avatar {
                Width = AvatarSize, Height = AvatarSize, DisplayName = msg.SenderName,
                HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top
            };
            ToolTipService.SetToolTip(ava, msg.SenderName);
            if (msg.PeerId != Int64.MaxValue) {
                var senderId = msg.SenderId;
                ava.Click += (a, b) => VKLinks.ShowPeerInfoModal(senderId);
            }

            var uri = msg.SenderAvatar;
            new Action(async () => {
                try {
                    await ava.SetUriSourceAsync(uri);
                } catch (Exception ex) {
                    Log.Error($"StickyAvatarLayer: avatar loading failed. 0x{ex.HResult.ToString("x8")}");
                }
            })();

            Canvas.SetTop(ava, 0);
            if (_useTranslation) ElementCompositionPreview.SetIsTranslationEnabled(ava, true);
            _canvas.Children.Add(ava);
            return new Entry { Control = ava };
        }

        // ExpressionAnimation parameters take effect only when StartAnimation is called again...
        private void Start(Entry entry) {
            var visual = ElementCompositionPreview.GetElementVisual(entry.Control);
            if (entry.Animation == null) {
                entry.Animation = visual.Compositor.CreateExpressionAnimation(
                    "Max(firstTop + scroll.Translation.Y, Min(pinTop, lastTop + scroll.Translation.Y))");
                entry.Animation.SetReferenceParameter("scroll", _scrollProps);
            }
            entry.Animation.SetScalarParameter("firstTop", entry.FirstTop);
            entry.Animation.SetScalarParameter("lastTop", entry.LastTop);
            entry.Animation.SetScalarParameter("pinTop", entry.PinTop);
            visual.StartAnimation(_useTranslation ? "Translation.Y" : "Offset.Y", entry.Animation);
            entry.Started = true;
        }

        private void Dispose(Entry entry) {
            try {
                var visual = ElementCompositionPreview.GetElementVisual(entry.Control);
                visual.StopAnimation(_useTranslation ? "Translation.Y" : "Offset.Y");
                entry.Animation?.Dispose();
            } catch (Exception) { }
            _canvas?.Children.Remove(entry.Control);
        }

        private static bool HasAvatar(LMessage msg) {
            return msg.PeerId.IsChat() && msg.SenderId != AppParameters.UserID && msg.Action == null && !msg.IsExpired;
        }

        private static bool IsSameGroup(ViewModel.ConversationViewModel vm, LMessage previous, LMessage next) {
            return MessageUIHelper.IsSameSenderGroup(previous, next) && !vm.ShouldShowNewMessagesSeparator(next);
        }
    }
}