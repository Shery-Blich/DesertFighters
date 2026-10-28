using System.Collections.Generic;
using UnityEngine;

namespace DesertFighters.Presentation
{
    /// <summary>The fixed set of unit views of the board, created once from the prefab: a view for every player anchor, one for every enemy anchor and one more for the setup drag copy. Views not in use are simply disabled. Nothing is created or destroyed after the constructor.</summary>
    public sealed class UnitViewsController
    {
        /// <summary>The player's views, one per player anchor. Which unit a view shows is the board's decision.</summary>
        public IReadOnlyList<UnitView> PlayerViews { get; }

        /// <summary>The enemy's views, one per enemy anchor.</summary>
        public IReadOnlyList<UnitView> EnemyViews { get; }

        /// <summary>The spare player-side view that shows the semi-transparent copy while dragging in setup.</summary>
        public UnitView CopyView { get; }

        /// <summary>Creates the views, all disabled, as children of parent.</summary>
        public UnitViewsController(UnitView prefab, Transform parent, int playerSlots, int enemySlots)
        {
            PlayerViews = Create(prefab, parent, "PlayerView", playerSlots);
            EnemyViews = Create(prefab, parent, "EnemyView", enemySlots);
            CopyView = Create(prefab, parent, "CopyView", 1)[0];
        }

        private static List<UnitView> Create(UnitView prefab, Transform parent, string namePrefix, int count)
        {
            var views = new List<UnitView>(count);

            for (var i = 0; i < count; i++)
            {
                var view = Object.Instantiate(prefab, parent);
                view.name = $"{namePrefix}{i}";
                view.gameObject.SetActive(false);
                views.Add(view);
            }

            return views;
        }
    }
}
