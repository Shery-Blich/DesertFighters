using UnityEngine;
using UnityEngine.UI;

namespace DesertFighters.Presentation
{
    /// <summary>The inventory's responsive sizing: the sidebar width and card size follow the screen shape between a tablet and a wide phone, and Go lines up with the bottom of the bench row.</summary>
    public sealed class InventoryLayout
    {
        private readonly Canvas canvas;
        private readonly RectTransform layoutRoot;
        private readonly LayoutElement sidebarLayout;
        private readonly GridLayoutGroup sidebarGrid;
        private readonly RectTransform benchRow;
        private readonly RectTransform rightColumn;
        private readonly VerticalLayoutGroup rightColumnLayout;
        private readonly Settings settings;
        private readonly Vector3[] corners = new Vector3[4];

        /// <summary>The tuning values, set in the scene on the screen.</summary>
        public readonly struct Settings
        {
            public readonly float WideAspect;
            public readonly float TabletAspect;
            public readonly float SidebarMinWidth;
            public readonly float SidebarMaxWidth;
            public readonly float SidebarPadding;
            public readonly float CardWidth;
            public readonly float CardHeight;
            public readonly float SelectSpacing;
            public readonly float ViewSpacing;
            public readonly float MinGoPadding;

            public Settings(float wideAspect, float tabletAspect, float sidebarMinWidth, float sidebarMaxWidth, float sidebarPadding, float cardWidth, float cardHeight, float selectSpacing, float viewSpacing, float minGoPadding)
            {
                WideAspect = wideAspect;
                TabletAspect = tabletAspect;
                SidebarMinWidth = sidebarMinWidth;
                SidebarMaxWidth = sidebarMaxWidth;
                SidebarPadding = sidebarPadding;
                CardWidth = cardWidth;
                CardHeight = cardHeight;
                SelectSpacing = selectSpacing;
                ViewSpacing = viewSpacing;
                MinGoPadding = minGoPadding;
            }
        }

        public InventoryLayout(Canvas canvas, RectTransform layoutRoot, LayoutElement sidebarLayout, GridLayoutGroup sidebarGrid, RectTransform benchRow, RectTransform rightColumn, VerticalLayoutGroup rightColumnLayout, Settings settings)
        {
            this.canvas = canvas;
            this.layoutRoot = layoutRoot;
            this.sidebarLayout = sidebarLayout;
            this.sidebarGrid = sidebarGrid;
            this.benchRow = benchRow;
            this.rightColumn = rightColumn;
            this.rightColumnLayout = rightColumnLayout;
            this.settings = settings;
        }

        /// <summary>The card scale that fits the sidebar, or 0 while the screen has no size yet.</summary>
        public float Resize(bool selectMode)
        {
            var rootRect = layoutRoot.rect;

            if (rootRect.height <= 0f)
            {
                return 0f;
            }

            var shape = Mathf.Clamp01((rootRect.width / rootRect.height - settings.TabletAspect) / (settings.WideAspect - settings.TabletAspect));
            var width = Mathf.Round(Mathf.Lerp(settings.SidebarMinWidth, settings.SidebarMaxWidth, shape));
            var scale = (width - settings.SidebarPadding) / settings.CardWidth;
            sidebarLayout.preferredWidth = width;
            sidebarLayout.flexibleWidth = selectMode ? 0f : 1f;
            sidebarGrid.cellSize = new Vector2(settings.CardWidth * scale, settings.CardHeight * scale);
            sidebarGrid.spacing = new Vector2(settings.ViewSpacing, selectMode ? settings.SelectSpacing : settings.ViewSpacing);
            return scale;
        }

        public void Rebuild(bool selectMode)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(layoutRoot);
            AlignGoWithBench(selectMode);
        }

        /// <summary>Go's bottom lines up with the bottom of the row of six card slots.</summary>
        private void AlignGoWithBench(bool selectMode)
        {
            var padding = rightColumnLayout.padding;
            var bottom = settings.MinGoPadding;

            if (selectMode)
            {
                benchRow.GetWorldCorners(corners);
                var benchBottom = corners[0].y;
                rightColumn.GetWorldCorners(corners);
                bottom = Mathf.Max(settings.MinGoPadding, (benchBottom - corners[0].y) / canvas.scaleFactor);
            }

            if (!Mathf.Approximately(padding.bottom, bottom))
            {
                padding.bottom = Mathf.RoundToInt(bottom);
                LayoutRebuilder.ForceRebuildLayoutImmediate(rightColumn);
            }
        }
    }
}
