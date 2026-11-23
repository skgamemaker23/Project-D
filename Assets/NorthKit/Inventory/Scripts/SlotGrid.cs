using System.Collections.Generic;
using UnityEngine;

namespace BuilderSystem
{
    /// <summary>
    /// A plain (non-MonoBehaviour) grid of <see cref="InventorySlot"/>s with the
    /// stacking/removal logic shared by every slot-based container in the project
    /// (PlayerInventory's Pocket/Bag, StorageContainer's chest grid, etc.).
    ///
    /// Deliberately knows NOTHING about weight, equip state, or auto-pickup —
    /// those are concerns of the owner (e.g. PlayerInventory checks maxWeight
    /// BEFORE calling TryAdd here; SlotGrid itself only ever reasons about slots).
    /// This keeps it equally valid for a weight-limited player inventory and a
    /// weight-free storage chest.
    ///
    /// [System.Serializable] so it still shows up nicely in the Inspector when
    /// embedded as a field (e.g. on StorageContainer).
    /// </summary>
    [System.Serializable]
    public class SlotGrid
    {
        [SerializeField] private List<InventorySlot> slots = new();

        /// <summary>Read-only view of the slots, for UI iteration.</summary>
        public List<InventorySlot> Slots => slots;

        public int Count => slots.Count;

        public SlotGrid() { }

        public SlotGrid(int slotCount) => Resize(slotCount);

        /// <summary>
        /// Sets the slot count, preserving existing slots (and their contents)
        /// up to the new size. Growing adds empty slots; shrinking drops the
        /// trailing slots (and whatever they held — callers should drop/move
        /// items out first if that matters).
        /// </summary>
        public void Resize(int slotCount)
        {
            slotCount = Mathf.Max(0, slotCount);
            if (slots.Count > slotCount)
                slots.RemoveRange(slotCount, slots.Count - slotCount);
            else
                while (slots.Count < slotCount)
                    slots.Add(new InventorySlot());
        }

        public InventorySlot this[int index] => slots[index];

        /// <summary>Total count of [item] across all slots in this grid.</summary>
        public int CountOf(ItemData item)
        {
            if (item == null) return 0;
            int n = 0;
            foreach (var s in slots)
                if (s.item == item) n += s.quantity;
            return n;
        }

        /// <summary>Sum of TotalWeight across all slots in this grid.</summary>
        public float TotalWeight()
        {
            float w = 0f;
            foreach (var s in slots) w += s.TotalWeight;
            return w;
        }

        /// <summary>
        /// Try to add [amount] of [item] into this grid: stacks onto existing
        /// matching slots first, then fills empty slots. No weight check — that
        /// is the caller's job before invoking this. Returns the amount that
        /// could NOT be placed (0 means everything fit).
        /// </summary>
        public int TryAdd(ItemData item, int amount)
        {
            if (item == null || amount <= 0) return amount;

            int remaining = StackInto(item, amount);
            if (remaining > 0) remaining = FillEmpty(item, remaining);
            return remaining;
        }

        /// <summary>
        /// Like <see cref="TryAdd"/>, but preserves per-instance durability across the
        /// placement — every cross-container move (Pocket/Bag/chest) needs this instead of
        /// TryAdd, since TryAdd/FillEmpty always reset a newly placed stack's durability to
        /// -1 ("full"). Mirrors the durable-item handling already used by <see cref="Sort"/>
        /// (see PlaceDurable): a durable item is never stacked, so exactly ONE unit goes into
        /// the first empty slot with [durability]. A non-durable item ignores [durability]
        /// and simply delegates to TryAdd. Returns the amount that could NOT be placed.
        /// </summary>
        public int TryAddPreservingDurability(ItemData item, int amount, float durability)
        {
            if (item == null || amount <= 0) return amount;
            if (!item.HasDurability) return TryAdd(item, amount);

            foreach (var s in slots)
            {
                if (!s.IsEmpty) continue;
                s.item = item;
                s.quantity = 1;
                s.currentDurability = durability;
                return amount - 1;
            }
            return amount;   // no empty slot — nothing placed
        }

        /// <summary>
        /// Remove up to [amount] of [item] from this grid (partial stacks first,
        /// scanning from the end so newer stacks deplete before older ones).
        /// Returns the amount that could NOT be removed (0 means fully removed).
        /// </summary>
        public int TryRemove(ItemData item, int amount)
        {
            if (item == null || amount <= 0) return amount;

            for (int i = slots.Count - 1; i >= 0 && amount > 0; i--)
            {
                var s = slots[i];
                if (s.item != item) continue;
                int take = Mathf.Min(s.quantity, amount);
                s.quantity -= take;
                amount -= take;
                if (s.quantity <= 0) s.Clear();
            }
            return amount;
        }

        /// <summary>True if there is at least one empty slot.</summary>
        public bool HasEmptySlot()
        {
            foreach (var s in slots)
                if (s.IsEmpty) return true;
            return false;
        }

        /// <summary>Clears every slot in the grid.</summary>
        public void Clear()
        {
            foreach (var s in slots) s.Clear();
        }

        /// <summary>
        /// Tidy in place: merge equal stacks up to maxStackSize, remove gaps, and order items by
        /// type then display name. Empty slots collect at the end.
        /// </summary>
        public void Sort()
        {
            // Durable items (per-instance wear) MUST NOT be collapsed by type — otherwise the
            // instances' durability would mix/get lost. Kept one-by-one; stackables are aggregated as before.
            var durable = new List<(ItemData item, float dur)>();
            var totals = new List<KeyValuePair<ItemData, int>>();

            foreach (var s in slots)
            {
                if (s == null || s.IsEmpty || s.item == null) continue;

                if (s.item.HasDurability)
                {
                    // Tools are non-stackable (quantity == 1), but unroll into units just in case.
                    for (int q = 0; q < s.quantity; q++) durable.Add((s.item, s.currentDurability));
                    continue;
                }

                int i = totals.FindIndex(kv => kv.Key == s.item);
                if (i >= 0) totals[i] = new KeyValuePair<ItemData, int>(s.item, totals[i].Value + s.quantity);
                else totals.Add(new KeyValuePair<ItemData, int>(s.item, s.quantity));
            }

            System.Comparison<ItemData> byTypeName = (a, b) =>
            {
                int t = a.type.CompareTo(b.type);
                return t != 0 ? t
                    : string.Compare(a.DisplayName, b.DisplayName, System.StringComparison.CurrentCultureIgnoreCase);
            };
            durable.Sort((a, b) => byTypeName(a.item, b.item));
            totals.Sort((a, b) => byTypeName(a.Key, b.Key));

            Clear();

            // Durable — one by one, preserving each one's durability (TryAdd doesn't carry durability).
            foreach (var d in durable) PlaceDurable(d.item, d.dur);

            foreach (var kv in totals)
                TryAdd(kv.Key, kv.Value);
        }

        /// <summary>Places one durable item into the first empty slot, preserving its durability.</summary>
        void PlaceDurable(ItemData item, float durability)
        {
            foreach (var s in slots)
            {
                if (!s.IsEmpty) continue;
                s.item = item;
                s.quantity = 1;
                s.currentDurability = durability;
                return;
            }
        }

        // ── Private helpers ───────────────────────────────────────────────────

        /// <summary>Stack [amount] onto existing matching, non-full slots. Returns leftover.</summary>
        int StackInto(ItemData item, int amount)
        {
            foreach (var s in slots)
            {
                if (s.IsEmpty || s.item != item) continue;
                if (item.HasDurability) continue;   // don't stack durable items — each has its own durability
                int space = item.maxStackSize - s.quantity;
                if (space <= 0) continue;
                int add = Mathf.Min(space, amount);
                s.quantity += add;
                amount -= add;
                if (amount == 0) break;
            }
            return amount;
        }

        /// <summary>Fill empty slots with [item]. Returns leftover.</summary>
        int FillEmpty(ItemData item, int amount)
        {
            foreach (var s in slots)
            {
                if (!s.IsEmpty) continue;
                int add = Mathf.Min(item.maxStackSize, amount);
                s.item = item;
                s.quantity = add;
                s.currentDurability = -1f;   // new item: durability "full" (lazily initialized on first spend)
                amount -= add;
                if (amount == 0) break;
            }
            return amount;
        }
    }
}