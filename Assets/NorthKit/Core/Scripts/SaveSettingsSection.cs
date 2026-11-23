using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BuilderSystem
{
    /// <summary>
    /// The save/load UI — a sub-tab in the settings window, not a window of its own.
    ///
    /// <para><b>Why a section and not a new window.</b> <see cref="ISettingsSection"/> already
    /// exists for exactly this: a layer adds its own tab by registering, and the settings window
    /// is never touched. Escape handling, skinning, canvas, language switching are all inherited
    /// for free. A separate window would duplicate every one of those.</para>
    ///
    /// <para><b>No autosave, no autoload.</b> WHEN a game saves is a design decision and belongs
    /// to the buyer, not to this package. This section only exposes explicit buttons. A buyer who
    /// wants "Continue" on a main menu calls <c>SaveSystem.HasSave(slot)</c> + <c>Load(slot)</c>
    /// in one line.</para>
    ///
    /// Put this component next to SaveSystem.
    /// </summary>
    [DisallowMultipleComponent]
    public class SaveSettingsSection : MonoBehaviour, ISettingsSection, ISettingsGrouped
    {
        [Tooltip("How many save slots to show.")]
        [Range(1, 8)] public int slotCount = 3;

        [Tooltip("Slot name prefix. Slot 1 → \"save1\".")]
        public string slotPrefix = "save";

        [Tooltip("Ask for confirmation before overwriting a slot that already has a save.")]
        public bool confirmOverwrite = true;

        [Tooltip("Ask for confirmation before deleting a save.")]
        public bool confirmDelete = true;

        void OnEnable() => SettingsWindow.Register(this);
        void OnDisable() => SettingsWindow.Unregister(this);

        // ── ISettingsSection ──────────────────────────────────────────────────

        public int SettingsOrder => 20;   // after Language (0) and Gameplay (10)

        // Saving is not a game rule you tune — it is an action you take on the game itself,
        // so it is filed under System rather than sitting between gameplay sliders.
        public string SettingsGroup
        {
            get
            {
                var loc = LocalizationManager.Current;
                return SettingsUI.L(loc != null ? loc.settingsGroupSystem : null, "System");
            }
        }

        public string SettingsTabTitle
        {
            get
            {
                var loc = LocalizationManager.Current;
                return SettingsUI.L(loc != null ? loc.settingsTabSaves : null, "Saves");
            }
        }

        // Rebuilt from scratch every time the window (re)builds, so nothing is cached
        // across rebuilds — the MissingReferenceException trap we already got burned by.
        RectTransform _content;
        CoreBaseSkin _skin;
        string _pendingConfirmSlot;
        bool _pendingConfirmIsDelete;

        public void BuildSettings(RectTransform content, CoreBaseSkin skin)
        {
            _content = content;
            _skin = skin;
            _pendingConfirmSlot = null;
            BuildRows();
        }

        void Rebuild()
        {
            if (_content == null) return;

            // Wipe the previous rows before redrawing — otherwise every save stacks another
            // copy of the list on top of the old one.
            for (int i = _content.childCount - 1; i >= 0; i--)
                UIBuilderHelpers.SafeDestroy(_content.GetChild(i).gameObject);

            BuildRows();
        }

        void BuildRows()
        {
            var loc = LocalizationManager.Current;
            var system = SaveSystem.Instance;

            const float rowH = 76f, gap = 8f;
            const float BtnW = 118f, DelW = 46f, BtnH = 38f, Gap = 8f, Pad = 12f;
            float y = 0f;

            if (system == null)
            {
                var warn = SettingsUI.Row(_content, _skin, y, rowH);
                var wt = SettingsUI.MakeText(warn.transform, "Lbl",
                    "SaveSystem is not in the scene.",
                    new Vector2(0.04f, 0f), new Vector2(0.96f, 1f),
                    26, FontStyle.Bold, _skin.chrome.label, _skin.bodyFont);
                wt.alignment = TextAnchor.MiddleCenter;
                return;
            }

            // One header read per slot — the whole point of SaveInfo. Drawing "Slot 2,
            // yesterday 21:14" must not require loading that save first.
            var infos = new Dictionary<string, SaveInfo>();
            foreach (var info in system.ListSaves())
                infos[info.slot] = info;

            for (int i = 1; i <= slotCount; i++)
            {
                string slot = slotPrefix + i;
                bool exists = infos.TryGetValue(slot, out var info);

                var row = SettingsUI.Row(_content, _skin, y, rowH);

                // Slot label + timestamp.
                string title = SettingsUI.L(loc != null ? loc.saveSlot : null, "Slot") + " " + i;
                var lbl = SettingsUI.MakeText(row.transform, "Lbl", title,
                    new Vector2(0.03f, 0.5f), new Vector2(0.55f, 1f),
                    26, FontStyle.Bold, _skin.chrome.label, _skin.bodyFont);
                lbl.alignment = TextAnchor.LowerLeft;

                string sub = exists
                    ? info.SavedAtLocal.ToString("dd.MM.yyyy  HH:mm")
                    : SettingsUI.L(loc != null ? loc.saveEmpty : null, "Empty");

                var subLbl = SettingsUI.MakeText(row.transform, "Sub", sub,
                    new Vector2(0.03f, 0f), new Vector2(0.55f, 0.5f),
                    19, FontStyle.Normal, _skin.accentColors.textSecondary, _skin.bodyFont);
                subLbl.alignment = TextAnchor.UpperLeft;

                // A slot pending confirmation swaps its buttons for Yes / No, so we never
                // need a modal dialog or a second canvas.
                if (_pendingConfirmSlot == slot)
                {
                    string question = _pendingConfirmIsDelete
                        ? SettingsUI.L(loc != null ? loc.saveDeleteConfirm : null, "Delete?")
                        : SettingsUI.L(loc != null ? loc.saveOverwriteConfirm : null, "Overwrite?");

                    var q = SettingsUI.MakeText(row.transform, "Q", question,
                        new Vector2(0.30f, 0f), new Vector2(0.58f, 1f),
                        24, FontStyle.Bold, _skin.chrome.label, _skin.bodyFont);
                    q.alignment = TextAnchor.MiddleRight;

                    string yes = SettingsUI.L(loc != null ? loc.saveYes : null, "Yes");
                    string no = SettingsUI.L(loc != null ? loc.saveNo : null, "No");

                    bool isDelete = _pendingConfirmIsDelete;
                    SettingsUI.ButtonRight(row.transform, "Yes", yes, BtnW, BtnH, Pad + BtnW + Gap, _skin,
                        () =>
                        {
                            _pendingConfirmSlot = null;
                            if (isDelete) system.DeleteSave(slot);
                            else system.Save(slot);
                            Rebuild();
                        });

                    SettingsUI.ButtonRight(row.transform, "No", no, BtnW, BtnH, Pad, _skin,
                        () => { _pendingConfirmSlot = null; Rebuild(); }, primary: false);
                }
                else
                {
                    string saveTxt = SettingsUI.L(loc != null ? loc.saveSave : null, "Save");
                    string loadTxt = SettingsUI.L(loc != null ? loc.saveLoad : null, "Load");

                    // Stacked right-to-left: Delete, Load, Save. On a slot that already holds a
                    // game, loading is what the player came for, so Save steps down to secondary.
                    float saveX = exists ? Pad + (DelW + Gap) + (BtnW + Gap) : Pad;
                    SettingsUI.ButtonRight(row.transform, "Save", saveTxt, BtnW, BtnH, saveX, _skin,
                        () =>
                        {
                            if (exists && confirmOverwrite)
                            {
                                _pendingConfirmSlot = slot;
                                _pendingConfirmIsDelete = false;
                                Rebuild();
                            }
                            else
                            {
                                system.Save(slot);
                                Rebuild();   // the row now shows a fresh timestamp
                            }
                        }, primary: !exists);

                    // Load and Delete are meaningless on an empty slot — don't draw them.
                    if (exists)
                    {
                        SettingsUI.ButtonRight(row.transform, "Load", loadTxt, BtnW, BtnH,
                            Pad + DelW + Gap, _skin,
                            () =>
                            {
                                system.Load(slot);
                                // Close the settings window: the world the player was looking
                                // at behind it no longer exists.
                                var win = FindAnyObjectByType<SettingsWindow>();
                                if (win != null) win.Close();
                            });

                        SettingsUI.ButtonRight(row.transform, "Del", "×", DelW, BtnH, Pad, _skin,
                            () =>
                            {
                                if (confirmDelete)
                                {
                                    _pendingConfirmSlot = slot;
                                    _pendingConfirmIsDelete = true;
                                    Rebuild();
                                }
                                else
                                {
                                    system.DeleteSave(slot);
                                    Rebuild();
                                }
                            }, primary: false, labelOverride: _skin.accentColors.textWarning);
                    }
                }

                y += rowH + gap;
            }
        }
    }
}