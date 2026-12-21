using Elorucov.VkAPI.Objects;
using System;
using System.Collections.Generic;
using System.Linq;
using Windows.Foundation;

namespace Elorucov.Laney.Services.UI {
    public static class MediaThumbnailLayout {
        public class MediaLayoutItem {
            public IPreview Media { get; set; }
            public double Width { get; set; }
            public double Height { get; set; }
            public double PreferredWidth { get; set; }
            public Size EstimatedSize { get; set; }
        }

        public class MediaLayoutRow {
            public List<MediaLayoutItem> Items { get; set; }
            public double MaxHeight { get; set; }
        }

        const double MAX_GRID_WIDTH = 320;
        const double MAX_GRID_HEIGHT = 600;
        const double MAX_ITEM_HEIGHT = 500;
        const double TARGET_ROW_HEIGHT = 220;
        const double MIN_ITEM_SIZE = 50;
        public const double ITEM_GAP = 2;

        public static List<MediaLayoutRow> Generate(List<IPreview> previews, double pixelDensity, double initialMaxWidth, out double maxWidth) {
            List<MediaLayoutItem> layoutItems = new List<MediaLayoutItem>();

            foreach (IPreview preview in previews) {
                double w = preview.PreviewImageSize.Width == 0 ? 320 : preview.PreviewImageSize.Width;
                double h = preview.PreviewImageSize.Height == 0 ? 320 : preview.PreviewImageSize.Height;

                layoutItems.Add(new MediaLayoutItem { 
                    Media = preview,
                    Width = w,
                    Height = h
                });
            }

            var result = new List<MediaLayoutRow>();
            if (initialMaxWidth <= 0) initialMaxWidth = MAX_GRID_WIDTH;
            maxWidth = initialMaxWidth;

            foreach (var row in GroupMediaIntoRows(layoutItems)) {
                double totalRatio = row.Sum(item => item.Width / item.Height);
                double preferredHeight = Math.Min(
                    MAX_ITEM_HEIGHT,
                    row.Sum(item => item.Width) / totalRatio
                );

                double availableWidth = initialMaxWidth - (row.Count - 1) * ITEM_GAP;
                double maxHeight = Math.Max(MIN_ITEM_SIZE, preferredHeight);
                double estimatedHeight = Math.Min(maxHeight, availableWidth / totalRatio);

                var items = new List<MediaLayoutItem>(row.Count);

                foreach (var item in row) {
                    double ratio = item.Width / item.Height;

                    var layoutItem = new MediaLayoutItem {
                        Media = item.Media,
                        Width = item.Width,
                        Height = item.Height,

                        PreferredWidth = preferredHeight * ratio,
                        EstimatedSize = new Size(
                            Math.Ceiling(Math.Max(MIN_ITEM_SIZE, estimatedHeight * ratio) * pixelDensity),
                            Math.Ceiling(Math.Max(MIN_ITEM_SIZE, estimatedHeight) * pixelDensity)
                        )
                    };

                    items.Add(layoutItem);

                    maxWidth = Math.Max(maxWidth, layoutItem.EstimatedSize.Width);
                }

                result.Add(new MediaLayoutRow {
                    Items = items,
                    MaxHeight = maxHeight
                });
            }

            return result;
        }

        private static List<List<MediaLayoutItem>> GroupMediaIntoRows(List<MediaLayoutItem> items) {
            int count = items.Count;
            int maxItemsPerRow = Math.Max(4, (int)Math.Ceiling(count / 4.0));

            var layouts = new List<List<List<MediaLayoutItem>>> {
                new List<List<MediaLayoutItem>> { items }
            };

            for (int i = 1; i < count; i++) {
                layouts.Add(new List<List<MediaLayoutItem>> {
                    items.GetRange(0, i),
                    items.GetRange(i, count - i)
                });

                for (int j = i + 1; j < count; j++) {
                    layouts.Add(new List<List<MediaLayoutItem>> {
                        items.GetRange(0, i),
                        items.GetRange(i, j - i),
                        items.GetRange(j, count - j)
                    });

                    for (int k = j + 1; k < count; k++) {
                        layouts.Add(new List<List<MediaLayoutItem>> {
                            items.GetRange(0, i),
                            items.GetRange(i, j - i),
                            items.GetRange(j, k - j),
                            items.GetRange(k, count - k)
                        });
                    }
                }
            }

            return layouts.Where(rows => rows.All(row => row.Count <= maxItemsPerRow))
                .Aggregate((best, layout) => ScoreLayout(layout, count) < ScoreLayout(best, count) ? layout : best);
        }

        private static double ScoreLayout(List<List<MediaLayoutItem>> rows, int count) {
            double score = 0;
            double totalHeight = (rows.Count - 1) * ITEM_GAP;

            double targetHeight = Math.Max(
                TARGET_ROW_HEIGHT,
                MAX_GRID_HEIGHT / count
            );

            foreach (var row in rows) {
                double totalRatio = row.Sum(item => (double)item.Width / item.Height);

                double availableWidth = MAX_GRID_WIDTH - (row.Count - 1) * ITEM_GAP;
                double height = availableWidth / totalRatio;

                totalHeight += height;
                score += Math.Pow(height - targetHeight, 2) * row.Count;
            }

            return score + Math.Pow(Math.Max(0, totalHeight - MAX_GRID_HEIGHT), 2);
        }
    }
}
