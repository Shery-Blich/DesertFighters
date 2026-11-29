using System.Collections.Generic;
using System.Linq;

namespace DesertFighters.Data
{
    /// <summary>Pure edits of the nine expedition slots. A slot holds a party position (lineup, then bench) or nothing. Slots 1-3 (indices 0-2) are the lineup, slots 4-9 the bench. Every edit returns a new array.</summary>
    public static class ExpeditionSlots
    {
        public const int SLOT_COUNT = 9;
        public const int LINEUP_SLOT_COUNT = 3;

        /// <summary>The first party positions fill the slots in order. An empty party gives all-empty slots.</summary>
        public static int?[] Default(int partySize)
        {
            var slots = new int?[SLOT_COUNT];

            for (var i = 0; i < slots.Length && i < partySize; i++)
            {
                slots[i] = i;
            }

            return slots;
        }

        /// <summary>The slots of a party as it is arranged: the lineup positions fill slots 1-3 in order, the bench positions fill slots 4-9 in order. What does not fit is left out.</summary>
        public static int?[] Arrangement(int lineupCount, int benchCount)
        {
            var slots = new int?[SLOT_COUNT];

            for (var i = 0; i < lineupCount && i < LINEUP_SLOT_COUNT; i++)
            {
                slots[i] = i;
            }

            for (var i = 0; i < benchCount && LINEUP_SLOT_COUNT + i < SLOT_COUNT; i++)
            {
                slots[LINEUP_SLOT_COUNT + i] = lineupCount + i;
            }

            return slots;
        }

        /// <summary>Puts a position in a slot. The previous occupant goes back to the sidebar. A position already in another slot leaves that slot.</summary>
        public static int?[] Place(IReadOnlyList<int?> slots, int slot, int position)
        {
            var result = slots.ToArray();

            for (var i = 0; i < result.Length; i++)
            {
                if (result[i] == position)
                {
                    result[i] = null;
                }
            }

            result[slot] = position;
            return result;
        }

        /// <summary>Moves a slot's character to another slot. A taken target swaps the two. An empty source changes nothing.</summary>
        public static int?[] Move(IReadOnlyList<int?> slots, int from, int to)
        {
            var result = slots.ToArray();

            if (!result[from].HasValue || from == to)
            {
                return result;
            }

            (result[from], result[to]) = (result[to], result[from]);
            return result;
        }

        public static int?[] Remove(IReadOnlyList<int?> slots, int slot)
        {
            var result = slots.ToArray();
            result[slot] = null;
            return result;
        }

        /// <summary>Go needs something in slots 1-3, so the first battle always has a lineup.</summary>
        public static bool CanGo(IReadOnlyList<int?> slots)
        {
            return slots.Take(LINEUP_SLOT_COUNT).Any(position => position.HasValue);
        }
    }
}
