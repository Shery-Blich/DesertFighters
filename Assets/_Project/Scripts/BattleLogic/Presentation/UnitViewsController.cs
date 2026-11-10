using System.Collections.Generic;
using UnityEngine;

namespace DesertFighters.Presentation
{
    public sealed class UnitViewsController
    {
        public IReadOnlyList<UnitView> PlayerViews { get; }

        public IReadOnlyList<UnitView> EnemyViews { get; }

        public UnitView CopyView { get; }

        /// <summary>The character a sidebar card drag holds under the pointer.</summary>
        public UnitView LiftView { get; }

        public UnitViewsController(UnitView prefab, Transform parent, int playerSlots, int enemySlots)
        {
            PlayerViews = Create(prefab, parent, "PlayerView", playerSlots);
            EnemyViews = Create(prefab, parent, "EnemyView", enemySlots);
            CopyView = Create(prefab, parent, "CopyView", 1)[0];
            LiftView = Create(prefab, parent, "LiftView", 1)[0];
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
