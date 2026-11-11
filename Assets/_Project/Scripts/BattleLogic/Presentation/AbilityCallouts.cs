using System.Collections.Generic;
using DesertFighters.Simulation;
using UnityEngine;

namespace DesertFighters.Presentation
{
    /// <summary>The ability windows: one per slot, each at a fixed place next to its slot, kept inside the board view. They run on the board clock (BoardClock), so they pause with the battle.</summary>
    public sealed class AbilityCallouts : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("The camera that draws the board. Callouts stay inside its view (right of the sidebar).")]
        [SerializeField] private Camera boardCamera;
        [Tooltip("Full-screen rect the callouts are placed in.")]
        [SerializeField] private RectTransform area;
        [Tooltip("The callout under the area. It is copied once for every slot.")]
        [SerializeField] private AbilityCallout template;

        [Header("Places (front slot first)")]
        [Tooltip("Where each player slot's callout is centred. Move these in the scene to place them.")]
        [SerializeField] private Transform[] playerPoints;
        [Tooltip("Where each enemy slot's callout is centred. Move these in the scene to place them.")]
        [SerializeField] private Transform[] enemyPoints;

        [Header("Config")]
        [Tooltip("How long the fight waits per word while a callout shows, at x1 speed. 0.25 is half a second for every two words.")]
        [SerializeField, Min(0f)] private float secondsPerWord = 0.25f;
        [Tooltip("Share of the reading time for an ability its unit has already shown this battle.")]
        [SerializeField, Range(0f, 1f)] private float repeatReadShare = 1f / 3f;
        [Tooltip("Space kept between a callout and the edge of the board view, in canvas units.")]
        [SerializeField, Min(0f)] private float edgeMargin = 16f;

        private readonly List<AbilityCallout> playerCallouts = new List<AbilityCallout>();
        private readonly List<AbilityCallout> enemyCallouts = new List<AbilityCallout>();
        private readonly Vector3[] corners = new Vector3[4];

        private void Awake()
        {
            Fill(playerCallouts, playerPoints.Length);
            Fill(enemyCallouts, enemyPoints.Length);
            template.Hide();
            HideAll();
        }

        private void LateUpdate()
        {
            Place(playerCallouts, playerPoints);
            Place(enemyCallouts, enemyPoints);
        }

        /// <summary>The reading time at x1 speed. repeat: the unit has shown an ability before in this battle, so it is shorter.</summary>
        public float GetReadSeconds(string text, bool repeat)
        {
            return CountWords(text) * secondsPerWord * (repeat ? repeatReadShare : 1f);
        }

        /// <summary>Words are runs of letters or digits, so "->" is not one and "+2" is.</summary>
        private static int CountWords(string text)
        {
            var words = 0;
            var inWord = false;

            foreach (var character in text)
            {
                var isWordCharacter = char.IsLetterOrDigit(character);

                if (isWordCharacter && !inWord)
                {
                    words++;
                }

                inWord = isWordCharacter;
            }

            return words;
        }

        public void Show(TeamTypeEnum team, int slot, string text, float seconds)
        {
            if (TryGet(team, slot, out var callout))
            {
                callout.Show(text, seconds);
                LateUpdate();
            }
        }

        /// <summary>Stays open until Hide (a selected unit's window).</summary>
        public void ShowHeld(TeamTypeEnum team, int slot, string text)
        {
            if (TryGet(team, slot, out var callout))
            {
                callout.ShowHeld(text);
                LateUpdate();
            }
        }

        public void Hide(TeamTypeEnum team, int slot)
        {
            if (TryGet(team, slot, out var callout))
            {
                callout.Hide();
            }
        }

        private bool TryGet(TeamTypeEnum team, int slot, out AbilityCallout callout)
        {
            var callouts = team == TeamTypeEnum.Player ? playerCallouts : enemyCallouts;
            callout = slot >= 0 && slot < callouts.Count ? callouts[slot] : null;
            return callout != null;
        }

        public void HideAll()
        {
            foreach (var callout in playerCallouts)
            {
                callout.Hide();
            }

            foreach (var callout in enemyCallouts)
            {
                callout.Hide();
            }
        }

        private void Fill(List<AbilityCallout> callouts, int count)
        {
            for (var i = 0; i < count; i++)
            {
                callouts.Add(Instantiate(template, area));
            }
        }

        private void Place(List<AbilityCallout> callouts, Transform[] points)
        {
            for (var i = 0; i < callouts.Count; i++)
            {
                if (callouts[i].IsActive)
                {
                    Place(callouts[i], points[i].position);
                }
            }
        }

        /// <summary>Centred on the point's place on screen, then pushed back inside the board view.</summary>
        private void Place(AbilityCallout callout, Vector3 worldPoint)
        {
            var screenPoint = boardCamera.WorldToScreenPoint(worldPoint);
            var view = boardCamera.pixelRect;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(area, screenPoint, null, out var centre);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(area, view.min, null, out var viewMin);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(area, view.max, null, out var viewMax);

            var rect = callout.Rect;
            rect.GetLocalCorners(corners);
            var half = (corners[2] - corners[0]) * 0.5f + Vector3.one * edgeMargin;
            var pivotOffset = (Vector2)(corners[0] + corners[2]) * 0.5f;

            centre.x = ClampInside(centre.x, viewMin.x + half.x, viewMax.x - half.x);
            centre.y = ClampInside(centre.y, viewMin.y + half.y, viewMax.y - half.y);
            rect.localPosition = centre - pivotOffset;
        }

        /// <summary>A callout wider than the view is centred in it.</summary>
        private static float ClampInside(float value, float min, float max)
        {
            return min > max ? (min + max) * 0.5f : Mathf.Clamp(value, min, max);
        }
    }
}
