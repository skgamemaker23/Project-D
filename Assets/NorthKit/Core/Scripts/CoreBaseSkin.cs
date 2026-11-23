using UnityEngine;
using UnityEngine.UI;

namespace BuilderSystem
{
    /// <summary>
    /// The MASTER skin: shared, window-agnostic VISUAL STYLE — the reusable style
    /// bricks (ImageStyle / ButtonStyle / colour-block TYPES), the window chrome
    /// (background / card / label / title), the fonts, and the cost/cell palette.
    /// Lives in Core.
    ///
    /// The per-layer skins InventorySkin (inventory / craft / storage) and
    /// BuilderSkin (build) REFERENCE one shared CoreBaseSkin via their [core] field
    /// and pull this common style live. Each can override any block locally without
    /// touching the master.
    /// </summary>
    [CreateAssetMenu(
        fileName = "NewCoreBaseSkin",
        menuName = "NorthKit/Core/UI/Core Base Skin (Style)")]
    public class CoreBaseSkin : ScriptableObject
    {
        // ── Reusable style structs (shared TYPES, used by every layer skin) ────

        [System.Serializable]
        public class ImageStyle
        {
            [Tooltip("Leave null to use the solid-colour fallback.")]
            public Sprite sprite;
            [Tooltip("Tint applied on top of the sprite (white = no tint).")]
            public Color color = Color.white;
            public Image.Type imageType = Image.Type.Sliced;

            public bool HasSprite => sprite != null;

            public void Apply(Image img)
            {
                if (!HasSprite) return;
                img.sprite = sprite;
                img.type = imageType;
                img.color = color;
            }
        }

        [System.Serializable]
        public class ButtonStyle
        {
            public Sprite normal;
            public Sprite highlighted;
            public Sprite pressed;
            public Sprite disabled;
            public Color tint = Color.white;
            public Image.Type imageType = Image.Type.Sliced;

            public bool HasSprites => normal != null;

            public void ApplyToButton(Button btn, Image targetImage)
            {
                if (!HasSprites) return;
                targetImage.sprite = normal;
                targetImage.type = imageType;
                targetImage.color = tint;
                btn.transition = Selectable.Transition.SpriteSwap;
                btn.spriteState = new SpriteState
                {
                    highlightedSprite = highlighted != null ? highlighted : normal,
                    pressedSprite = pressed != null ? pressed : normal,
                    disabledSprite = disabled != null ? disabled : normal,
                };
            }
        }

        // ── Grouped colour blocks (named TYPES for a tidy Inspector) ───────────

        [System.Serializable]
        public class TabColors
        {
            public Color normal = new Color(0.18f, 0.18f, 0.22f, 1f);
            public Color active = new Color(0.30f, 0.55f, 0.85f, 1f);
            public Color disabled = new Color(0.11f, 0.11f, 0.14f, 1f);
            public Color textNormal = new Color(0.85f, 0.85f, 0.88f, 1f);
            public Color textActive = new Color(0.03f, 0.05f, 0.08f, 1f);
            public Color textDisabled = new Color(0.35f, 0.35f, 0.40f, 1f);
        }

        [System.Serializable]
        public class InventoryColors
        {
            public Color background = new Color(0.08f, 0.08f, 0.10f, 0.96f);
            public Color slotEmpty = new Color(0.12f, 0.12f, 0.15f, 0.85f);
            public Color slotFilled = new Color(0.16f, 0.16f, 0.20f, 0.95f);
            public Color slotEquipped = new Color(0.30f, 0.55f, 0.85f, 1f);
            public Color slotHover = new Color(0.24f, 0.24f, 0.30f, 1f);
            public Color label = new Color(0.92f, 0.92f, 0.92f, 1f);
            public Color weightFull = new Color(0.20f, 0.78f, 0.22f, 1f);
            public Color weightHeavy = new Color(0.90f, 0.38f, 0.10f, 1f);
            public Color contextMenu = new Color(0.10f, 0.10f, 0.13f, 0.97f);
            public Color title = new Color(0.95f, 0.80f, 0.20f, 1f);

            [Tooltip("Colour of the quantity numbers on items.")]
            public Color count = new Color(1f, 1f, 0.6f, 1f);
            [Tooltip("Cell highlight on hover.")]
            public Color hoverTint = new Color(1f, 1f, 1f, 0.85f);
            [Tooltip("Drag ghost tint.")]
            public Color dragTint = new Color(0.85f, 0.65f, 0.20f, 0.85f);
            [Tooltip("Context menu row background.")]
            public Color contextEntry = new Color(0.20f, 0.14f, 0.07f, 1f);
            [Tooltip("Context menu row background on hover.")]
            public Color contextEntryHi = new Color(0.36f, 0.24f, 0.10f, 1f);
        }

        /// <summary>Cost / cell colours shared by inventory, craft AND build cards.</summary>
        [System.Serializable]
        public class CostColors
        {
            [Tooltip("Affordable cost text / indicators.")]
            public Color afford = new Color(0.82f, 0.86f, 0.92f, 1f);
            [Tooltip("Unaffordable cost text / indicators.")]
            public Color unafford = new Color(0.95f, 0.45f, 0.45f, 1f);
            [Tooltip("Cell background fill when affordable. Alpha 0 = transparent.")]
            public Color cellBg = new Color(0f, 0f, 0f, 0f);
            [Tooltip("Cell background fill when unaffordable. Alpha 0 = transparent.")]
            public Color cellBgUnafford = new Color(0f, 0f, 0f, 0f);
            [Tooltip("Dim overlay on unaffordable cells. Alpha 0 = no dimming.")]
            public Color cellDim = new Color(0f, 0f, 0f, 0.55f);
            [Tooltip("Highlight tint when hovering a cell.")]
            public Color cellHighlight = new Color(0.24f, 0.24f, 0.30f, 1f);
        }

        /// <summary>Shared window "chrome": background / card / label / title.
        /// This is the canonical palette the build window now reads from, so the
        /// whole UI shares one look set in ONE place.</summary>
        [System.Serializable]
        public class WindowChrome
        {
            [Tooltip("Window background (fill, if the window has no sprite background of its own).")]
            public Color background = new Color(0.08f, 0.08f, 0.10f, 0.96f);
            [Tooltip("Card / cell background. Alpha < 1 gives transparency, like the inventory cells.")]
            public Color card = new Color(0.16f, 0.16f, 0.20f, 0.95f);
            [Tooltip("Primary text colour.")]
            public Color label = new Color(0.92f, 0.92f, 0.92f, 1f);
            [Tooltip("Window title colour.")]
            public Color title = new Color(0.95f, 0.80f, 0.20f, 1f);
        }

        [System.Serializable]
        public class AutoPickupColors
        {
            [Tooltip("Button background.")]
            public Color background = new Color(0.16f, 0.26f, 0.12f, 0.95f);
            [Tooltip("Text colour when auto-pickup is ON.")]
            public Color textOn = new Color(0.28f, 1.00f, 0.38f, 1f);
            [Tooltip("Text colour when auto-pickup is OFF.")]
            public Color textOff = new Color(0.78f, 0.78f, 0.70f, 1f);
        }

        [System.Serializable]
        public class StorageColors
        {
            [Tooltip("Storage window background colour (used if no sprite).")]
            public Color background = new Color(0.08f, 0.08f, 0.10f, 0.96f);
            public Color slotEmpty = new Color(0.12f, 0.12f, 0.15f, 0.85f);
            public Color slotFilled = new Color(0.16f, 0.16f, 0.20f, 0.95f);
            public Color slotHover = new Color(0.24f, 0.24f, 0.30f, 1f);
            public Color label = new Color(0.92f, 0.92f, 0.92f, 1f);
            public Color title = new Color(0.95f, 0.80f, 0.20f, 1f);
        }

        // ── Variant A style bricks (surfaces / gradient button / progress) ────

        /// <summary>
        /// A universal "surface": Flat (one colour) / Sprite (like ImageStyle)
        /// / Gradient (vertical gradient top→bottom) + optional border.
        /// Applied to the window background, panels, cards and fills. Sprite draws
        /// an Image, everything else — GradientImage (UGUI Image can't do a border and a gradient).
        /// </summary>
        [System.Serializable]
        public class SurfaceStyle
        {
            public enum Mode { Flat, Sprite, Gradient }

            [Tooltip("Flat = one colour; Sprite = a sprite; Gradient = vertical gradient top→bottom.")]
            public Mode mode = Mode.Gradient;

            [Header("Sprite (mode = Sprite)")]
            public Sprite sprite;
            public Image.Type imageType = Image.Type.Sliced;
            public Color spriteTint = Color.white;

            [Header("Flat (mode = Flat)")]
            public Color flatColor = new Color32(0x24, 0x14, 0x07, 230);

            [Header("Gradient (mode = Gradient)")]
            public Color gradientTop = new Color32(0x2A, 0x17, 0x0B, 240);
            public Color gradientBottom = new Color32(0x12, 0x0A, 0x05, 245);

            [Header("Border (borderWidth = 0 → no border)")]
            public Color borderColor = new Color32(0xB9, 0x78, 0x24, 255);
            [Min(0f)] public float borderWidth = 1f;

            public static SurfaceStyle MakeGradient(Color top, Color bottom, Color border, float borderPx = 1f)
            {
                return new SurfaceStyle
                {
                    mode = Mode.Gradient,
                    gradientTop = top,
                    gradientBottom = bottom,
                    borderColor = border,
                    borderWidth = borderPx,
                };
            }

            public static SurfaceStyle MakeFlat(Color fill, Color border, float borderPx = 0f)
            {
                return new SurfaceStyle
                {
                    mode = Mode.Flat,
                    flatColor = fill,
                    borderColor = border,
                    borderWidth = borderPx,
                };
            }

            /// <summary>
            /// Adds the appropriate Graphic to the GameObject (Image for Sprite,
            /// GradientImage otherwise) and configures it. Call on a FRESH object
            /// with no other Graphic (UGUI allows one Graphic per GameObject).
            /// </summary>
            public MaskableGraphic Attach(GameObject go, bool raycastTarget = false)
            {
                if (go.GetComponent<CanvasRenderer>() == null) go.AddComponent<CanvasRenderer>();

                if (mode == Mode.Sprite && sprite != null)
                {
                    var img = go.GetComponent<Image>();
                    if (img == null) img = go.AddComponent<Image>();
                    img.sprite = sprite;
                    img.type = imageType;
                    img.color = spriteTint;
                    img.raycastTarget = raycastTarget;
                    return img;
                }

                var g = go.GetComponent<GradientImage>();
                if (g == null) g = go.AddComponent<GradientImage>();
                if (mode == Mode.Flat) g.SetFlat(flatColor, borderColor, borderWidth);
                else g.Configure(gradientTop, gradientBottom,
                        GradientImage.Direction.Vertical, borderColor, borderWidth);
                g.raycastTarget = raycastTarget;
                return g;
            }

            /// <summary>Recolour an already-existing GradientImage (without Attach).</summary>
            public void ApplyTo(GradientImage g)
            {
                if (g == null) return;
                if (mode == Mode.Flat) g.SetFlat(flatColor, borderColor, borderWidth);
                else g.Configure(gradientTop, gradientBottom,
                        GradientImage.Direction.Vertical, borderColor, borderWidth);
            }
        }

        /// <summary>
        /// A gradient button with Normal/Hover/Pressed/Disabled states
        /// (Variant A: the amber Start button). Background — GradientImage; the window
        /// itself switches states (UGUI colour Transition doesn't work on a gradient).
        /// </summary>
        [System.Serializable]
        public class GradientButtonStyle
        {
            public enum State { Normal, Hover, Pressed, Disabled }

            [Header("Normal")]
            public Color normalTop = new Color32(0xC8, 0x84, 0x2B, 255);
            public Color normalBottom = new Color32(0x8A, 0x4F, 0x18, 255);
            public Color borderColor = new Color32(0xE0, 0xA1, 0x3A, 255);
            public Color textNormal = new Color32(0xFF, 0xF0, 0xC0, 255);

            [Header("Hover")]
            public Color hoverTop = new Color32(0xE0, 0xA1, 0x3A, 255);
            public Color hoverBottom = new Color32(0xA6, 0x5F, 0x1D, 255);

            [Header("Pressed")]
            public Color pressedTop = new Color32(0x7A, 0x42, 0x14, 255);
            public Color pressedBottom = new Color32(0x4A, 0x26, 0x0B, 255);

            [Header("Disabled")]
            public Color disabledTop = new Color32(0x3A, 0x2A, 0x1A, 255);
            public Color disabledBottom = new Color32(0x3A, 0x2A, 0x1A, 255);
            public Color textDisabled = new Color32(0x7A, 0x6A, 0x55, 255);

            [Min(0f)] public float borderWidth = 1f;

            /// <summary>Paints the button background for the state; returns the text colour.</summary>
            public Color ApplyState(GradientImage g, State s)
            {
                if (g != null)
                {
                    switch (s)
                    {
                        case State.Hover:
                            g.Configure(hoverTop, hoverBottom,
                                GradientImage.Direction.Vertical, borderColor, borderWidth);
                            break;
                        case State.Pressed:
                            g.Configure(pressedTop, pressedBottom,
                                GradientImage.Direction.Vertical, borderColor, borderWidth);
                            break;
                        case State.Disabled:
                            g.Configure(disabledTop, disabledBottom,
                                GradientImage.Direction.Vertical, borderColor, borderWidth);
                            break;
                        default:
                            g.Configure(normalTop, normalBottom,
                                GradientImage.Direction.Vertical, borderColor, borderWidth);
                            break;
                    }
                }
                return s == State.Disabled ? textDisabled : textNormal;
            }
        }

        /// <summary>Station progress bar colours (Variant A). Sizes (height) —
        /// on the window instance, only appearance here.</summary>
        [System.Serializable]
        public class ProgressBarColors
        {
            public Color background = new Color32(0x12, 0x0A, 0x05, 255);
            [Tooltip("Left edge of the fill (horizontal gradient).")]
            public Color fillStart = new Color32(0xD9, 0x95, 0x2B, 255);
            [Tooltip("Right edge of the fill.")]
            public Color fillEnd = new Color32(0xFF, 0xD8, 0x4A, 255);
            public Color border = new Color32(0x5A, 0x35, 0x12, 255);
        }

        /// <summary>Recipe row card colours (Variant A): normal/hover/selected,
        /// each — a vertical top/bottom gradient + border + text colour.</summary>
        [System.Serializable]
        public class RecipeRowColors
        {
            [Header("Normal")]
            public Color normalTop = new Color32(0x2A, 0x17, 0x0B, 235);
            public Color normalBottom = new Color32(0x1E, 0x10, 0x06, 235);
            public Color normalBorder = new Color32(0x5A, 0x35, 0x12, 255);
            public Color normalText = new Color32(0xF2, 0xE7, 0xD0, 255);

            [Header("Hover")]
            public Color hoverTop = new Color32(0x3A, 0x22, 0x0E, 240);
            public Color hoverBottom = new Color32(0x2A, 0x17, 0x0B, 240);
            public Color hoverBorder = new Color32(0xD9, 0x95, 0x2B, 255);
            public Color hoverText = new Color32(0xF2, 0xE7, 0xD0, 255);

            [Header("Selected")]
            public Color selectedTop = new Color32(0x4A, 0x2A, 0x10, 243);
            public Color selectedBottom = new Color32(0x35, 0x1D, 0x0C, 243);
            public Color selectedBorder = new Color32(0xFF, 0xD8, 0x4A, 255);
            public Color selectedTitle = new Color32(0xFF, 0xD8, 0x4A, 255);
        }

        /// <summary>Cell/slot state colours (Variant A). Process slots
        /// (empty/processing/ready) and inventory/storage cells
        /// (empty/filled/equipped/disabled), each — a top/bottom gradient + border;
        /// hoverBorder — the shared border highlight colour under the cursor.</summary>
        [System.Serializable]
        public class SlotStateColors
        {
            [Header("Process · Empty")]
            public Color emptyTop = new Color32(0x1A, 0x0F, 0x08, 242);
            public Color emptyBottom = new Color32(0x12, 0x0A, 0x05, 242);
            public Color emptyBorder = new Color32(0x5A, 0x35, 0x12, 255);
            [Header("Process · Processing")]
            public Color processingTop = new Color32(0x2A, 0x17, 0x0B, 242);
            public Color processingBottom = new Color32(0x1A, 0x0F, 0x08, 242);
            public Color processingBorder = new Color32(0xD9, 0x95, 0x2B, 255);
            [Header("Process · Ready")]
            public Color readyTop = new Color32(0x2D, 0x26, 0x10, 242);
            public Color readyBottom = new Color32(0x1D, 0x18, 0x08, 242);
            public Color readyBorder = new Color32(0xFF, 0xD8, 0x4A, 255);

            [Header("Cell · Empty")]
            public Color cellEmptyTop = new Color32(0x24, 0x14, 0x07, 242);
            public Color cellEmptyBottom = new Color32(0x1A, 0x0F, 0x08, 242);
            public Color cellEmptyBorder = new Color32(0x5A, 0x35, 0x12, 255);
            [Header("Cell · Filled")]
            public Color cellFilledTop = new Color32(0x35, 0x1D, 0x0C, 245);
            public Color cellFilledBottom = new Color32(0x24, 0x14, 0x07, 245);
            public Color cellFilledBorder = new Color32(0x7A, 0x4A, 0x1E, 255);
            [Header("Cell · Equipped")]
            public Color cellEquippedTop = new Color32(0x4A, 0x2A, 0x10, 247);
            public Color cellEquippedBottom = new Color32(0x35, 0x1D, 0x0C, 247);
            public Color cellEquippedBorder = new Color32(0xFF, 0xD8, 0x4A, 255);
            [Header("Cell · Disabled")]
            public Color cellDisabledTop = new Color32(0x1A, 0x0F, 0x08, 115);
            public Color cellDisabledBottom = new Color32(0x12, 0x0A, 0x05, 115);
            public Color cellDisabledBorder = new Color32(0x3A, 0x2A, 0x1A, 255);

            [Header("Hover")]
            public Color hoverBorder = new Color32(0xD9, 0x95, 0x2B, 255);
        }

        /// <summary>Text/accents for Variant A (the warm amber station palette).</summary>
        [System.Serializable]
        public class AccentColors
        {
            [Tooltip("Primary accent.")]
            public Color accent = new Color32(0xD9, 0x95, 0x2B, 255);
            [Tooltip("Bright accent / titles.")]
            public Color accentBright = new Color32(0xFF, 0xD8, 0x4A, 255);
            [Tooltip("Primary text.")]
            public Color textPrimary = new Color32(0xF2, 0xE7, 0xD0, 255);
            [Tooltip("Secondary text.")]
            public Color textSecondary = new Color32(0xBF, 0xA9, 0x8A, 255);
            [Tooltip("Disabled text.")]
            public Color textDisabled = new Color32(0x5A, 0x4A, 0x38, 255);
            [Tooltip("Warning text / insufficient resources.")]
            public Color textWarning = new Color32(0xE0, 0x6A, 0x5A, 255);
        }

        // ══════════════════════════════════════════════════════════════════════
        //  ▌▌▌  SHARED  (shared by all windows)
        // ══════════════════════════════════════════════════════════════════════

        [Header("════ SHARED ════")]
        [Tooltip("Fallback window background, used when a window's own background is null.")]
        public ImageStyle panel = new ImageStyle();

        [Header("Shared · Window chrome (background/card/text/title)")]
        [Tooltip("The base window palette. Building takes its look from here. " +
                 "Child skins can override it locally.")]
        public WindowChrome windowChrome = new WindowChrome();

        [Tooltip("Font for window/section titles. Null → body font.")]
        public Font titleFont;
        [Tooltip("Font for all other text. Null → Unity's built-in font.")]
        public Font bodyFont;

        [Header("Shared · Cost/cell colours")]
        [Tooltip("Cost and card background colours — shared across inventory, crafting and building.")]
        public CostColors costColors = new CostColors();

        [Header("Shared · Cell sprites (bricks)")]
        public ImageStyle slotEmpty = new ImageStyle();
        public ImageStyle slotFilled = new ImageStyle();
        public ImageStyle slotEquipped = new ImageStyle();
        public Color slotHoverTint = new Color(1f, 1f, 1f, 0.85f);

        [Header("Shared · Tabs")]
        public TabColors tabColors = new TabColors();
        public ButtonStyle tabButton = new ButtonStyle();
        public ImageStyle tabActive = new ImageStyle();
        public ImageStyle tabDisabled = new ImageStyle();

        [Header("Shared · Sub-tabs")]
        public ButtonStyle subTabButton = new ButtonStyle();
        public ImageStyle subTabActive = new ImageStyle();

        [Header("Shared · Stack split (widget)")]
        [Tooltip("Slider track/background (e.g. wooden-pole sprite).")]
        public ImageStyle splitSliderTrack = new ImageStyle();
        [Tooltip("Draggable handle (e.g. coin / wood-disc circle).")]
        public ButtonStyle splitSliderHandle = new ButtonStyle();

        [Header("════ SURFACES · VARIANT A (stations and windows) ════")]
        [Tooltip("Window background: a dark translucent gradient with an amber border.")]
        public SurfaceStyle surfaceWindow = SurfaceStyle.MakeGradient(
            new Color32(0x2A, 0x17, 0x0B, 240), new Color32(0x12, 0x0A, 0x05, 245),
            new Color32(0xB9, 0x78, 0x24, 255), 1f);

        [Tooltip("Background of inner panels / cards.")]
        public SurfaceStyle surfaceCard = SurfaceStyle.MakeGradient(
            new Color32(0x35, 0x1D, 0x0C, 232), new Color32(0x24, 0x14, 0x07, 232),
            new Color32(0x5A, 0x35, 0x12, 255), 1f);

        [Tooltip("Variant A accent and text palette.")]
        public AccentColors accentColors = new AccentColors();

        [Tooltip("Gradient button with states (Start, etc.).")]
        public GradientButtonStyle gradientButton = new GradientButtonStyle();

        [Tooltip("Station progress bar colours.")]
        public ProgressBarColors progressBar = new ProgressBarColors();

        [Tooltip("Recipe row card colours (normal/hover/selected).")]
        public RecipeRowColors recipeRow = new RecipeRowColors();

        [Tooltip("Cell/slot state colours (process slots and inventory/storage cells).")]
        public SlotStateColors slotStates = new SlotStateColors();

        // ── Window-specific blocks (moved here from InventorySkin / CraftSkin) ─────
        // Now EVERYTHING lives in Core: windows read it directly, no dedicated skins needed.

        [Header("Inventory")]
        public InventoryColors inventoryColors = new InventoryColors();
        [Tooltip("Inventory window background (empty → surfaceWindow).")]
        public ImageStyle inventoryWindowBackground = new ImageStyle();
        [Tooltip("Weight bar background (empty → surfaceCard).")]
        public ImageStyle weightBarBackground = new ImageStyle();

        [Header("Auto-pickup")]
        public AutoPickupColors autoPickupColors = new AutoPickupColors();
        public ImageStyle autoPickupBackground = new ImageStyle();

        [Header("Storage")]
        public StorageColors storageColors = new StorageColors();
        [Tooltip("Storage window background (empty → surfaceWindow).")]
        public ImageStyle storageWindowBackground = new ImageStyle();

        [Header("Building")]
        [Tooltip("Build window background (empty → surfaceWindow).")]
        public ImageStyle buildWindowBackground = new ImageStyle();

        [Header("Settings")]
        [Tooltip("Dimming behind the settings window.")]
        public Color dimColor = new Color(0f, 0f, 0f, 0.6f);
        [Tooltip("Control button style (toggles, selection). Empty = plain colour fill.")]
        public ButtonStyle controlButton = new ButtonStyle();

        [Header("Craft")]
        [Tooltip("Craft window background (empty → surfaceWindow).")]
        public ImageStyle craftWindowBackground = new ImageStyle();
        [Tooltip("Recipe row background (empty → the recipeRow card).")]
        public ImageStyle craftRowBackground = new ImageStyle();

        /// <summary>Alias — spec skins exposed the chrome under this name.</summary>
        public WindowChrome chrome => windowChrome;

        // ── Fallback / global default ─────────────────────────────────────────
        // Child skins (InventorySkin / CraftSkin / …) resolve their palette as
        //     core != null ? core : CoreBaseSkin.Fallback
        // so LEAVING `core` EMPTY on a child skin now means "use the project's
        // global Core" instead of "use built-in defaults". Set it ONCE via
        // CoreBaseSkin.Default (or drop a CoreBaseSkin asset named "CoreBaseSkin"
        // into a Resources/ folder and it is picked up automatically) instead of
        // wiring the same asset into ten different skins by hand.

        static CoreBaseSkin _default;
        static bool _defaultLoaded;

        /// <summary>
        /// The project-wide Core skin. Assign once (e.g. from a bootstrap object or
        /// CoreSkinConfig); every child skin with an empty [core] inherits it.
        /// </summary>
        public static CoreBaseSkin Default
        {
            get
            {
                if (_default == null && !_defaultLoaded)
                {
                    _defaultLoaded = true;   // try Resources once, then stop
                    _default = Resources.Load<CoreBaseSkin>("CoreBaseSkin");
                }
                return _default;
            }
            set { _default = value; _defaultLoaded = true; }
        }

        static CoreBaseSkin _fallback;
        public static CoreBaseSkin Fallback
        {
            get
            {
                var d = Default;
                if (d != null) return d;   // global Core wins over built-in defaults
                return _fallback != null ? _fallback : (_fallback = CreateInstance<CoreBaseSkin>());
            }
        }

        // ── Runtime override (chosen in the Settings window) ───────────────────
        // Unlike Default/Fallback (which only fill in an EMPTY [core] field), this
        // WINS OVER an explicitly assigned skin. That is what "settings must beat
        // the inspector" means: pick a skin in Settings and every window follows,
        // no matter what is wired up in the scene.

        const string PrefKey = "BuilderSystem.CoreSkin";
        static CoreBaseSkin _override;

        /// <summary>Skin chosen at runtime (Settings). Null = follow the inspector.</summary>
        public static CoreBaseSkin Override
        {
            get => _override;
            set
            {
                _override = value;
                OnSkinChanged?.Invoke();
            }
        }

        /// <summary>Raised whenever the active skin changes, so open windows can rebuild.</summary>
        public static event System.Action OnSkinChanged;

        /// <summary>
        /// The single entry point every skin/window should use to get its palette:
        /// runtime Override → the assigned asset → the project-global Default.
        /// </summary>
        public static CoreBaseSkin Resolve(CoreBaseSkin assigned)
        {
            if (_override != null) return _override;
            if (assigned != null) return assigned;
            return Fallback;
        }

        /// <summary>Restores the skin chosen last session from [available] by name.</summary>
        public static void LoadSaved(CoreBaseSkin[] available)
        {
            if (available == null || available.Length == 0) return;
            string saved = PlayerPrefs.GetString(PrefKey, "");
            if (string.IsNullOrEmpty(saved)) return;
            foreach (var s in available)
                if (s != null && s.name == saved) { Override = s; return; }
        }

        /// <summary>Selects [skin] as the active one and remembers it across sessions.</summary>
        public static void Select(CoreBaseSkin skin)
        {
            Override = skin;
            if (skin != null) PlayerPrefs.SetString(PrefKey, skin.name);
            else PlayerPrefs.DeleteKey(PrefKey);
            PlayerPrefs.Save();
        }
    }
}