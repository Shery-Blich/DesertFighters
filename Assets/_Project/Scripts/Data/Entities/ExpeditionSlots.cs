using System.Collections.Generic;
using System.Linq;

namespace DesertFighters.Data
{
    /// <summary>A slot holds an owned character index (lineup, then bench) or nothing. Slots 1-3 (indices 0-2) are the lineup, slots 4-9 the bench. Every edit returns a new array.</summary>
    public static class ExpeditionSlots
    {
        public const int SLOT_COUNT = 9;
        public const int LINEUP_SLOT_COUNT = 3;

        public static int?[] CreateDefaultSlots(int partySize)
        {
            var slots = new int?[SLOT_COUNT];

            for (var i = 0; i < slots.Length && i < partySize; i++)
            {
                slots[i] = i;
            }

            return slots;
        }

        public static int?[] CreateSlotsFromReturningParty(int lineupCount, int benchCount)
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

        /// <summary>The previous occupant goes back to the sidebar. An owned character index already in another slot leaves that slot.</summary>
        public static int?[] DropCharacterIntoPosition(IReadOnlyList<int?> slots, int targetSlotIndex, int ownedCharacterIndex)
        {
            var result = slots.ToArray();

            for (var i = 0; i < result.Length; i++)
            {
                if (result[i] == ownedCharacterIndex)
                {
                    result[i] = null;
                }
            }

            result[targetSlotIndex] = ownedCharacterIndex;
            return result;
        }

        /// <summary>A taken target swaps the two. An empty source changes nothing.</summary>
        public static int?[] SwapCharactersPosition(IReadOnlyList<int?> slots, int fromSlotIndex, int toSlotIndex)
        {
            var result = slots.ToArray();

            if (!result[fromSlotIndex].HasValue || fromSlotIndex == toSlotIndex)
            {
                return result;
            }

            (result[fromSlotIndex], result[toSlotIndex]) = (result[toSlotIndex], result[fromSlotIndex]);
            return result;
        }

        public static int?[] RemoveCharacterFromPositionToSidebar(IReadOnlyList<int?> slots, int slotIndex)
        {
            var result = slots.ToArray();
            result[slotIndex] = null;
            return result;
        }

        public static bool CanStartExpedition(IReadOnlyList<int?> slots)
        {
            return slots.Take(LINEUP_SLOT_COUNT).Any(ownedCharacterIndex => ownedCharacterIndex.HasValue);
        }
    }
}
