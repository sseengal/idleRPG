using Coffee.UIEffects;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IdleRPG.UI
{
    /// <summary>
    /// One hero's ability cell, built in code so the layout has ONE owner.
    ///
    /// ELI5: one wide button per hero. On the left is the hero himself, as tall as the button. On the right are the
    /// hero's name, the equipped ability's name, the hero's health numbers and the hero's health bar. The bar slides
    /// to its new length instead of jumping. The picture fills with colour as the move comes back, so a resting move
    /// reads grey and a ready one is bright. The button wears the SAME blue plate as every other button in the game.
    ///
    /// Why it builds itself instead of using a prefab: the prefab's bands were placed by hand and could not be
    /// reviewed, so a badge added in code landed on top of the text. Now the scene builder AND the running game call
    /// this one method, so a rebuild and play mode cannot disagree. Gaps come from <see cref="UiSpace"/> and every
    /// colour from <see cref="UiTheme"/>, so the guard checks stay green.
    /// </summary>
    public sealed class AbilityCellView : MonoBehaviour
    {
        /// <summary>The picture's source size. All 11 move icons are 34x34 pixels.</summary>
        private const float ArtPixels = 34f;

        /// <summary>
        /// Zoom applied to that art. A whole number, so no pixel column ends up half a pixel wide. Five is the
        /// largest zoom whose picture still leaves room for two lines of words beside it: 34 x 5 = 170.
        /// </summary>
        private const float IconZoom = 5f;

        /// <summary>The picture size in canvas units: 34 x 5 = 170. It IS the cell's height, minus one inset.</summary>
        public const float IconSize = ArtPixels * IconZoom;

        /// <summary>
        /// The ability bar: one Micro line of health numbers sits INSIDE it, so it keeps a taller body than the
        /// arena's thin bars.
        /// </summary>
        private const float BarHeight = UiSpace.HealthBarNumbers;

        /// <summary>
        /// The card's inset. The picture and the words both start this far inside the plate, so neither touches the
        /// plate's 9-slice border.
        /// </summary>
        private const float CellInset = UiSpace.Space8;

        /// <summary>The words' left edge: the inset, the picture, then one gap - so the gap is the same all round.</summary>
        private const float ColumnLeft = CellInset + IconSize + CellInset;

        /// <summary>One line of the hero's name. Whose button this is: the identity line.</summary>
        private static readonly float HeroNameHeight = UiType.LineHeight(UiType.Role.Small);

        /// <summary>One line of the equipped ability's name: what the press does.</summary>
        private static readonly float AbilityNameHeight = UiType.LineHeight(UiType.Role.Micro);

        /// <summary>The hero name and the ability name read as one block, so they sit closer than the health block.</summary>
        private const float AbilityNameGap = UiSpace.Space4;

        /// <summary>
        /// Poster canon: every hero poster is 26 art pixels tall with 3 px of air above the head and at least 2 px of
        /// ground under the feet. The words stage is the VISIBLE hero band, never the button's content edge.
        /// </summary>
        private const float PosterHeadroomPixels = 3f;
        private const float PosterGroundPixels = 2f;

        [SerializeField] private Button castButton;
        [SerializeField] private UiPlateButton plate;

        /// <summary>The words column: names at the top, health bar at the bottom, both justified to the portrait.</summary>
        [SerializeField] private RectTransform wordsColumn;

        /// <summary>The hero's own name - identity, not state, so it does not dim with the countdown.</summary>
        [SerializeField] private TextMeshProUGUI heroName;

        /// <summary>The equipped ability's name - what the press does.</summary>
        [SerializeField] private TextMeshProUGUI abilityName;

        /// <summary>The grey base copy of the picture. Its UIEffect drains it to luminance at build time.</summary>
        [SerializeField] private Image abilityIcon;

        /// <summary>The full-colour copy of the same art, cropped by <see cref="abilityIconWipe"/>.</summary>
        [SerializeField] private Image abilityIconColour;

        /// <summary>The curtain over the colour copy: its width IS the countdown, opening from the left edge.</summary>
        [SerializeField] private RectTransform abilityIconWipe;

        /// <summary>This hero's health: the same widget the arena units wear, so one hero never reads two ways.</summary>
        [SerializeField] private HpBarView hpBar;

        /// <summary>Builds the runtime row the ability panel drives for this cell.</summary>
        public AbilityPanelUI.Row ToRow(int heroIndex)
        {
            return new AbilityPanelUI.Row
            {
                heroIndex = heroIndex,
                plate = plate,
                abilityIcon = abilityIcon,
                abilityIconColour = abilityIconColour,
                abilityIconWipe = abilityIconWipe,
                wordsColumn = wordsColumn,
                heroName = heroName,
                abilityName = abilityName,
                hpBar = hpBar,
                castButton = castButton,

                // The picture starts with its colour showing, so the first frame shows a ready hero instead of a
                // half-drawn curtain rising out of nowhere.
                shownFill = 1f
            };
        }

        /// <summary>
        /// Builds one cell under <paramref name="parent"/>. The whole cell is the button, so a tap anywhere casts.
        /// </summary>
        public static AbilityCellView Build(Transform parent, int index)
        {
            // The cell is a NEUTRAL button: the same face the lobby's secondary buttons wear. Its art carries the
            // colour, so it is drawn untinted; an empty skin falls back to the old tintable plate.
            Image face = UiParts.Panel(parent, "Hero" + index, Vector2.zero, Vector2.one, PanelKind.Card,
                raycast: true, tint: Color.white);
            face.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            Sprite faceArt = null;
            Color faceInk = UiTheme.Text;
            UiSkin skin = UiSkin.Current;

            // Blue is the battle page's own face. Neutral stays as the fallback so an older skin still draws.
            if (skin.blueButtonSprite != null)
            {
                faceArt = skin.blueButtonSprite;
                faceInk = skin.neutralButtonInk;
            }
            else if (skin.TryResolveButtonFace(ButtonFace.Neutral, out Sprite resolvedFace, out Color resolvedInk))
            {
                faceArt = resolvedFace;
                faceInk = resolvedInk;
            }

            if (faceArt != null)
            {
                face.sprite = faceArt;
                face.type = Image.Type.Sliced;
                face.pixelsPerUnitMultiplier = skin.buttonBorderScale;
                face.color = Color.white;
            }
            else
            {
                face.color = UiTheme.ButtonBlue;
            }

            Button button = face.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            button.transition = Selectable.Transition.None;

            UIEffect effect = face.gameObject.AddComponent<UIEffect>();
            UiPlateButton plateView = face.gameObject.AddComponent<UiPlateButton>();
            plateView.Bind(face.rectTransform, face, null, effect, button,
                faceArt != null ? Color.white : UiTheme.ButtonBlue,
                faceArt != null ? Color.white : UiTheme.SelectedBlue,
                slimBorder: faceArt == null,
                ink: faceArt != null ? faceInk : (Color?)null);

            AbilityCellView cell = face.gameObject.AddComponent<AbilityCellView>();
            cell.castButton = button;
            cell.plate = plateView;

            // The picture is TWO copies of the same art, stacked on one holder:
            //   Art    - the grey copy. One UIEffect drains it to luminance AT BUILD, then is never touched.
            //   Wipe   - a RectMask2D curtain whose width is the countdown.
            //     Colour - the full-colour copy, cropped by that curtain.
            //
            // Why a mask and not Image.fillAmount: fillAmount only crops U/Vs along the shape the picture was cut
            // with. A mask crops by geometry, so the colour copy keeps its true size and is REVEALED from the left
            // instead of being squashed as the move comes back. The base keeps the old .color dim rule, so the only
            // new cue is the colour arriving.
            //
            // The picture is a square as tall as the card's content area, pinned to the LEFT inset and centred
            // vertically. Nothing sits above or below it any more: the art owns the full height, and the words own
            // the strip to its right.
            RectTransform iconHolder = UiRuntime.CreateNode("Icon", face.transform).GetComponent<RectTransform>();
            iconHolder.anchorMin = new Vector2(0f, 0.5f);
            iconHolder.anchorMax = new Vector2(0f, 0.5f);
            iconHolder.pivot = new Vector2(0f, 0.5f);
            iconHolder.sizeDelta = new Vector2(IconSize, IconSize);
            iconHolder.anchoredPosition = new Vector2(CellInset, 0f);

            cell.abilityIcon = UiRuntime.CreateIcon("Art", iconHolder);
            UiRuntime.Stretch(cell.abilityIcon.rectTransform);
            cell.abilityIcon.enabled = false;

            // Set once. Changing toneFilter rebuilds the mesh, so doing it per frame would rebuild the strip every
            // frame; the resting look costs nothing after this line.
            UIEffect grey = cell.abilityIcon.gameObject.AddComponent<UIEffect>();
            grey.toneFilter = ToneFilter.Grayscale;
            grey.toneIntensity = 1f;

            cell.abilityIconWipe = UiRuntime.CreateNode("Wipe", iconHolder).GetComponent<RectTransform>();
            cell.abilityIconWipe.gameObject.AddComponent<RectMask2D>();
            PlaceWipe(cell.abilityIconWipe);

            cell.abilityIconColour = UiRuntime.CreateIcon("Colour", cell.abilityIconWipe);
            PlaceColour(cell.abilityIconColour.rectTransform);
            cell.abilityIconColour.enabled = false;

            // The words column: everything to the right of the picture, inset the same amount from the card's edge.
            // It is a plain node with no picture of its own, so the panel can hide the words and leave the plate.
            RectTransform column = UiRuntime.CreateNode("Words", face.transform).GetComponent<RectTransform>();

            // The column is the VISIBLE hero band, centred on the portrait rect: names at the head line, bar at the
            // ground line. It starts at the slot size; the panel re-sizes it to the drawn portrait.
            column.anchorMin = new Vector2(0f, 0.5f);
            column.anchorMax = new Vector2(1f, 0.5f);
            column.offsetMin = new Vector2(ColumnLeft, -IconSize * 0.5f);
            column.offsetMax = new Vector2(-(CellInset + UiSpace.Space16), IconSize * 0.5f);
            cell.wordsColumn = column;
            SetWordsStage(column, IconSize, 26f);

            // Whose button this is. Hero name and ability name are ONE group at the top.
            cell.heroName = UiRuntime.CreateText(column, "HeroName", string.Empty, UiType.Role.Small,
                TextAlignmentOptions.MidlineLeft, UiTheme.Text);
            PlaceTop(cell.heroName.rectTransform, 0f, HeroNameHeight);

            // What the press does: the equipped ability's own name, one quiet line under the owner.
            cell.abilityName = UiRuntime.CreateText(column, "AbilityName", string.Empty, UiType.Role.Micro,
                TextAlignmentOptions.MidlineLeft, UiTheme.InkMedium);
            cell.abilityName.textWrappingMode = TextWrappingModes.NoWrap;
            cell.abilityName.overflowMode = TextOverflowModes.Masking;
            PlaceTop(cell.abilityName.rectTransform, HeroNameHeight + AbilityNameGap, AbilityNameHeight);

            // The hero's health: the SAME widget the arena units wear (HpBarView). The numbers sit INSIDE the bar,
            // centred, so the bar itself says the value without a second line.
            GameObject barObject = UiRuntime.CreateNode("HpBar", column);
            RectTransform barRect = barObject.GetComponent<RectTransform>();
            PlaceBottom(barRect, BarHeight);

            // Near-black track: the empty part of a bar must still look like a bar on any backdrop, and the bright
            // fill must have an edge to stop against.
            Image track = UiRuntime.CreatePanel(barObject.transform, null, UiTheme.PlateShade);
            track.gameObject.name = "Track";
            track.raycastTarget = false;
            UiRuntime.Stretch(track.rectTransform);

            // The pale tail that chases a lost chunk, so the size of a hit is readable at a glance.
            Image ghost = UiRuntime.CreatePanel(barObject.transform, null, UiTheme.HpGhost);
            ghost.gameObject.name = "Ghost";
            ghost.raycastTarget = false;
            UiRuntime.Stretch(ghost.rectTransform);

            Image fill = UiRuntime.CreatePanel(barObject.transform, null, UiTheme.HpHealthy);
            fill.gameObject.name = "Fill";
            fill.raycastTarget = false;
            UiRuntime.Stretch(fill.rectTransform);

            // Drawn last, so the numbers sit on the fill, not under it.
            TextMeshProUGUI value = UiRuntime.CreateText(barObject.transform, "Value", string.Empty,
                UiType.Role.Micro, TextAlignmentOptions.Center, UiTheme.Text);
            value.textWrappingMode = TextWrappingModes.NoWrap;
            value.overflowMode = TextOverflowModes.Masking;
            UiRuntime.Stretch(value.rectTransform, UiSpace.Space4, UiSpace.Space0, UiSpace.Space4, UiSpace.Space0);

            cell.hpBar = barObject.AddComponent<HpBarView>();
            cell.hpBar.ConfigureRuntime(fill, ghost, value);

            return cell;
        }

        /// <summary>Anchors a child to the TOP of the words column at a fixed height.</summary>
        private static void PlaceTop(RectTransform rect, float topOffset, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.sizeDelta = new Vector2(0f, height);
            rect.anchoredPosition = new Vector2(0f, -topOffset);
        }

        /// <summary>Anchors a child to the BOTTOM of the words column at a fixed height.</summary>
        private static void PlaceBottom(RectTransform rect, float height)
        {
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.sizeDelta = new Vector2(0f, height);
            rect.anchoredPosition = Vector2.zero;
        }

        /// <summary>
        /// Sets the words column to the visible hero band: the drawn portrait minus the poster canon's headroom and
        /// ground. Names then sit on the head line and the bar on the ground line, so the words never reach the
        /// button's edge. Art height 0 means "no poster canon" and uses the full drawn height.
        /// </summary>
        public static void SetWordsStage(RectTransform column, float drawnHeight, float artHeight)
        {
            if (column == null)
            {
                return;
            }

            float headroom = artHeight > 0f ? drawnHeight * (PosterHeadroomPixels / artHeight) : 0f;
            float ground = artHeight > 0f ? drawnHeight * (PosterGroundPixels / artHeight) : 0f;
            float stage = Mathf.Max(1f, drawnHeight - headroom - ground);

            // The stage is centred on the visible band, not on the sprite rect (the headroom and ground differ).
            float centre = (ground - headroom) * 0.5f;
            column.offsetMin = new Vector2(column.offsetMin.x, centre - stage * 0.5f);
            column.offsetMax = new Vector2(column.offsetMax.x, centre + stage * 0.5f);
        }

        /// <summary>
        /// The curtain covers the whole picture to begin with, so a cell whose data has not arrived shows its art
        /// whole rather than half-drawn. The panel moves only its right edge, from the left.
        /// </summary>
        private static void PlaceWipe(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0f, 0.5f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        /// <summary>
        /// The colour copy is CENTRED on the same box as the grey copy, so the two always sit on the same pixels.
        /// Its rect never moves; only the curtain's right edge does, so the colour is cropped (never squashed) as
        /// the wait runs out. Pinning it to the curtain's left edge used to shift narrow portraits ~16 units and
        /// let the grey copy peek out as a dark double.
        /// </summary>
        private static void PlaceColour(RectTransform rect)
        {
            rect.anchorMin = new Vector2(0f, 0.5f);
            rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(IconSize, IconSize);
            rect.anchoredPosition = new Vector2(IconSize * 0.5f, 0f);
        }
    }
}
