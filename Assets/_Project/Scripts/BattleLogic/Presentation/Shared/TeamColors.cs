using DesertFighters.Simulation;
using UnityEngine;

namespace DesertFighters.Presentation
{
    /// <summary>The colour of each team, the same everywhere in the game: a unit's name and class labels, its placeholder body, and the slot gizmos.</summary>
    public static class TeamColors
    {
        public static readonly Color PLAYER = new Color(0.35f, 0.6f, 0.95f);
        public static readonly Color ENEMY = new Color(0.95f, 0.45f, 0.4f);

        public static Color Get(TeamTypeEnum team)
        {
            return team == TeamTypeEnum.Player ? PLAYER : ENEMY;
        }
    }
}
