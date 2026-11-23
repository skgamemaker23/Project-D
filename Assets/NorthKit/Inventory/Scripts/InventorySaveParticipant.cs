using System.Collections.Generic;
using UnityEngine;

namespace BuilderSystem
{
    /// <summary>
    /// The Inventory module's block: the player's slots (pocket / bag / equip row), what
    /// is held in each hand, and the contents of every StorageChest in the world.
    ///
    /// <b>Chests.</b> The chest's CONTENTS are inventory data and live here. The chest as
    /// an OBJECT (a placed building piece with a position) is Builder's business. The two
    /// meet on a string — the chest's <see cref="ISaveIdentified.SaveId"/> — never on a
    /// reference. That is why Builder can restore a chest it knows nothing about, and this
    /// participant can fill a chest it did not create. Order = 20 &gt; Builder's 10, so by
    /// the time we run, the chests exist.
    ///
    /// Add this component next to SaveSystem.
    /// </summary>
    [DisallowMultipleComponent]
    public class InventorySaveParticipant : MonoBehaviour, ISaveParticipant
    {
        public string Key => "inventory";
        public int Order => 20;     // after Builder (10): chests must already exist
        public int Version => 1;

        void OnEnable() => SaveRegistry.Register(this);
        void OnDisable() => SaveRegistry.Unregister(this);

        // ── DTOs ──────────────────────────────────────────────────────────────

        [System.Serializable]
        class SlotDto
        {
            public string itemId;
            public int quantity;
            public int index;
            public string section;   // "Pocket" / "Bag" / "Equip" — opaque to us, set by the container
            public string tag;       // equip slot tag; "" otherwise
            public float durability; // per-instance durability (-1 = full/none)
        }

        [System.Serializable]
        class ChestDto
        {
            public string saveId;
            public List<SlotDto> slots = new List<SlotDto>();
        }

        [System.Serializable]
        class InventoryBlock
        {
            public bool hasPlayer;
            public List<SlotDto> playerSlots = new List<SlotDto>();
            public string rightHandItemId = "";
            public string leftHandItemId = "";
            public List<ChestDto> chests = new List<ChestDto>();
        }

        // ── Capture ───────────────────────────────────────────────────────────

        public string Capture()
        {
            var block = new InventoryBlock();

            // The player goes through IInventory / ISlotSnapshot — never around it. A buyer
            // with their own inventory implementing IInventory is saved by this same code.
            var inv = InventoryProvider.Current;
            if (inv != null)
            {
                block.hasPlayer = true;
                block.playerSlots = ToDtos(inv.GetSnapshot());
                block.rightHandItemId = ItemRegistry.GetId(inv.EquippedItem) ?? "";

                // The off hand (torch) is now part of the IInventory contract. A buyer's inventory
                // with no left hand simply returns null — there's no more cast to PlayerInventory, and
                // their own system saves through this same code.
                block.leftHandItemId = ItemRegistry.GetId(inv.OffHandItem) ?? "";
            }

            foreach (var chest in FindObjectsByType<StorageChest>())
            {
                if (chest == null || string.IsNullOrEmpty(chest.SaveId)) continue;
                block.chests.Add(new ChestDto
                {
                    saveId = chest.SaveId,
                    slots = ToDtos(chest.GetSnapshot()),
                });
            }

            return JsonUtility.ToJson(block);
        }

        // ── Restore ───────────────────────────────────────────────────────────

        public void Restore(string json, int version)
        {
            var block = JsonUtility.FromJson<InventoryBlock>(json);
            if (block == null) return;


            var inv = InventoryProvider.Current;
            if (inv != null && block.hasPlayer)
            {
                inv.LoadSnapshot(FromDtos(block.playerSlots, "the player's inventory"));

                // Hands are NOT part of the slot snapshot: PlayerInventory holds the equipped
                // tool/torch by reference while the item stays in its pocket/bag slot. Restore
                // them explicitly, through the public API — the items are already back in the
                // bag by now, so Equip/ToggleTorch accept them.
                ItemData right = ItemRegistry.Resolve(block.rightHandItemId);
                if (right != null) inv.Equip(right);

                ItemData left = ItemRegistry.Resolve(block.leftHandItemId);
                if (left != null) inv.SetOffHand(left);
            }

            if (block.chests == null) return;

            // Index the chests that exist right now (Builder has already respawned the built
            // ones; hand-placed ones were in the scene all along).
            var inScene = new Dictionary<string, StorageChest>();
            foreach (var chest in FindObjectsByType<StorageChest>())
            {
                if (chest == null || string.IsNullOrEmpty(chest.SaveId)) continue;
                inScene[chest.SaveId] = chest;
            }

            foreach (var dto in block.chests)
            {
                if (dto == null || string.IsNullOrEmpty(dto.saveId)) continue;

                if (!inScene.TryGetValue(dto.saveId, out var chest))
                {
                    // The file has contents for a chest that isn't here. Normal when the buyer
                    // uninstalled Builder (built chests can't be respawned) — the contents are
                    // simply dropped, not an error.
                    Debug.LogWarning($"[Save] Chest \"{dto.saveId}\" from the save file isn't in the " +
                              "scene — its contents are skipped.");
                    continue;
                }

                chest.LoadSnapshot(FromDtos(dto.slots, $"chest {dto.saveId}"));
            }
        }

        // ── DTO ⇄ snapshot ────────────────────────────────────────────────────

        static List<SlotDto> ToDtos(IReadOnlyList<InventorySlotSnapshot> snapshot)
        {
            var list = new List<SlotDto>();
            if (snapshot == null) return list;

            foreach (var s in snapshot)
            {
                if (s.item == null || s.quantity <= 0) continue;
                string id = ItemRegistry.GetId(s.item);
                if (string.IsNullOrEmpty(id))
                {
                    Debug.LogWarning($"[Save] Item \"{s.item.name}\" has no id and cannot be " +
                                     "saved — that slot is dropped. Open the asset once so its " +
                                     "id is filled in.", s.item);
                    continue;
                }
                list.Add(new SlotDto
                {
                    itemId = id,
                    quantity = s.quantity,
                    index = s.index,
                    section = s.section ?? "",
                    tag = s.tag ?? "",
                    durability = s.durability,
                });
            }
            return list;
        }

        static List<InventorySlotSnapshot> FromDtos(List<SlotDto> dtos, string what)
        {
            var list = new List<InventorySlotSnapshot>();
            if (dtos == null) return list;

            foreach (var d in dtos)
            {
                if (d == null || d.quantity <= 0) continue;

                ItemData item = ItemRegistry.Resolve(d.itemId);
                if (item == null)
                {
                    // The buyer deleted this item from the project. Skip the slot; everything
                    // else in the container still loads.
                    Debug.LogWarning($"[Save] Item \"{d.itemId}\" is not in the project any more — " +
                              $"that slot of {what} is skipped.");
                    continue;
                }
                list.Add(new InventorySlotSnapshot(item, d.quantity, d.index, d.section, d.tag, d.durability));
            }
            return list;
        }
    }
}