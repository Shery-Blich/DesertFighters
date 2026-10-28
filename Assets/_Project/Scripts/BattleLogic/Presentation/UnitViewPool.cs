using System.Collections.Generic;
using DesertFighters.Simulation;
using UnityEngine;

namespace DesertFighters.Presentation
{
    /// <summary>The unit views of the board, created once from the prefab and reused for every unit. Each side gets a view for every team slot, and the player side one more, for the setup drag copy and as a spare. Views that are not in use stay disabled. The pool never creates a view after its constructor.</summary>
    public sealed class UnitViewPool
    {
        private readonly List<UnitView> playerViews = new List<UnitView>();
        private readonly List<UnitView> enemyViews = new List<UnitView>();
        private readonly Stack<UnitView> freePlayerViews = new Stack<UnitView>();
        private readonly Stack<UnitView> freeEnemyViews = new Stack<UnitView>();

        /// <summary>Creates viewsPerTeam views for each side plus one extra player view, all disabled, as children of parent.</summary>
        public UnitViewPool(UnitView prefab, Transform parent, int viewsPerTeam)
        {
            for (var i = 0; i < viewsPerTeam + 1; i++)
            {
                Create(prefab, parent, $"PlayerView{i}", playerViews, freePlayerViews);
            }

            for (var i = 0; i < viewsPerTeam; i++)
            {
                Create(prefab, parent, $"EnemyView{i}", enemyViews, freeEnemyViews);
            }
        }

        /// <summary>A free view of the team, still holding its previous unit. Returns null when every view of the team is in use.</summary>
        public UnitView Acquire(TeamTypeEnum team)
        {
            var free = team == TeamTypeEnum.Player ? freePlayerViews : freeEnemyViews;

            return free.Count > 0 ? free.Pop() : null;
        }

        /// <summary>Disables the view and makes it available again.</summary>
        public void Release(UnitView view)
        {
            view.gameObject.SetActive(false);
            (playerViews.Contains(view) ? freePlayerViews : freeEnemyViews).Push(view);
        }

        private static void Create(UnitView prefab, Transform parent, string viewName, List<UnitView> views, Stack<UnitView> free)
        {
            var view = Object.Instantiate(prefab, parent);
            view.name = viewName;
            view.gameObject.SetActive(false);
            views.Add(view);
            free.Push(view);
        }
    }
}
