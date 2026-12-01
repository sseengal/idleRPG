using System;
using IdleRPG.Core;
using IdleRPG.Data;
using IdleRPG.Progression;
using IdleRPG.Utils;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IdleRPG.UI
{
    /// <summary>
    /// The two tabs that share the battle-log strip: the live feed and the party STATS sheet.
    ///
    /// ELI5: one box at the bottom of the fight, two pages in it. STATS is the default page and shows what the
    /// whole party hits for; LOG is the feed that was there before. The tabs are small words in the top-right
    /// corner, not big buttons - the fight stays the loudest thing on the screen.
    ///
    /// It owns no game state. Every number is read from <see cref="StatResolver"/> when the page is shown and
    /// again whenever the resolver says a stat changed, so the sheet can never drift from combat.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BattleLogTabsUI : MonoBehaviour
    {
        [Header("Wiring")]
        [Tooltip("The feed view on the same object. Found automatically when left empty.")]
        [SerializeField] private CombatLogUI log;

        [Header("Layout")]
        [Tooltip("Hide the battle log: no tab row, no feed; the stats sheet fills the strip. The feed keeps its history.")]
        [SerializeField] private bool showBattleLog = false;

        [Tooltip("The stat-card plate: the same currency container art the header wears. Set by the scene builder.")]
        [SerializeField] private Sprite cardPlate;

        [Header("Icons")]
        [SerializeField] private Sprite attackIcon;
        [SerializeField] private Sprite defenseIcon;
        [SerializeField] private Sprite dpsIcon;
        [SerializeField] private Sprite attackSpeedIcon;
        [SerializeField] private Sprite critIcon;
        [SerializeField] private Sprite critDamageIcon;

        /// <summary>Visible tab row: one Small line plus one inset above and below.</summary>
        private static float TabRowHeight => UiType.LineHeight(UiType.Role.Small) + 2f * UiSpace.Space4;

        /// <summary>Space the tabs take from the top of the strip (row plus one gap).</summary>
        private static float ContentTop => TabRowHeight + UiSpace.Space8;

        /// <summary>A finger-sized tap square. The visible word stays small; the hit area does not have to.</summary>
        private static float TabHitSize => UiTouch.MinTarget;

        private static readonly Color idleTabInk = UiTheme.InkMedium;
        private static readonly Color activeTabInk = UiTheme.Text;
        private static readonly Color underlineInk = UiTheme.GoldRing;
        private static readonly Color boonInk = UiTheme.GreenSoft;

        /// <summary>
        /// One stat card's icon box. It is exactly the caption + gap + value stack, so the picture and the words are
        /// one height and every card reads the same.
        /// </summary>
        private static readonly float CardIconSize =
            UiType.LineHeight(UiType.Role.Micro) + UiSpace.Space4 + UiType.LineHeight(UiType.Role.Section);

        private GameManager manager;
        private bool subscribed;
        private bool showingStats = true;

        private GameObject statsPanel;
        private TextMeshProUGUI logTabLabel;
        private TextMeshProUGUI statsTabLabel;
        private Image logUnderline;
        private Image statsUnderline;

        // The six readouts, filled once and only re-texted afterwards.
        private TextMeshProUGUI attackValue;
        private TextMeshProUGUI defenseValue;
        private TextMeshProUGUI dpsValue;
        private TextMeshProUGUI attackSpeedValue;
        private TextMeshProUGUI critValue;
        private TextMeshProUGUI critDamageValue;
        private TextMeshProUGUI attackBoon;
        private TextMeshProUGUI attackSpeedBoon;

        private void Awake()
        {
            if (log == null)
            {
                log = GetComponent<CombatLogUI>();
            }

            BuildUi();
            ShowTab(stats: true);
        }

        private void Start()
        {
            Bind();
            Refresh();
        }

        private void OnEnable()
        {
            Subscribe();
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        // ------------------------------------------------------------------
        // Building
        // ------------------------------------------------------------------
        private void BuildUi()
        {
            RectTransform root = (RectTransform)transform;

            ClearBackdrop();

            // Leave the tab row above the page. Only the feed's rect changes; its view and padding stay as built.
            ScrollRect scroll = log != null ? log.Scroll : null;

            if (scroll != null)
            {
                RectTransform scrollRect = (RectTransform)scroll.transform;
                Vector2 max = scrollRect.offsetMax;
                max.y = -ContentTop;
                scrollRect.offsetMax = max;
            }

            statsPanel = BuildStatsPanel(root);

            // The log is hidden unless the owner asks for it: no tab row, so nothing can switch away from STATS.
            if (showBattleLog)
            {
                BuildTabRow(root);
            }
        }

        /// <summary>
        /// The log and the stats have NO background (owner): the strip is transparent and the old two-step drop
        /// shadow is gone. The invisible Image stays, because it is the surface the feed's drags land on.
        /// </summary>
        private void ClearBackdrop()
        {
            Image face = GetComponent<Image>();

            if (face != null)
            {
                face.sprite = null;
                face.color = Color.clear;
            }

            foreach (Shadow shadow in GetComponents<Shadow>())
            {
                Destroy(shadow);
            }
        }

        private GameObject BuildStatsPanel(RectTransform root)
        {
            GameObject panel = UiRuntime.CreateNode("PartyStats", root);

            // Side insets only: the strip already holds the gaps above and below the cards, so the sheet adds none.
            UiRuntime.Stretch((RectTransform)panel.transform,
                UiSpace.Space8, UiSpace.Space0, UiSpace.Space8, showBattleLog ? ContentTop : UiSpace.Space0);

            RectTransform left = Column(panel.transform, "LeftColumn", 0, 2);
            RectTransform right = Column(panel.transform, "RightColumn", 1, 2);

            Card(left, 0, attackIcon, "ATK", out attackValue, out attackBoon);
            Card(left, 1, defenseIcon, "DEF", out defenseValue, out _);
            Card(left, 2, dpsIcon, "DPS", out dpsValue, out _);

            Card(right, 0, attackSpeedIcon, "ATK/SEC", out attackSpeedValue, out attackSpeedBoon);
            Card(right, 1, critIcon, "CRIT", out critValue, out _);
            Card(right, 2, critDamageIcon, "CRIT DMG", out critDamageValue, out _);

            return panel;
        }

        /// <summary>One of the two columns: half width each, with one gap between them.</summary>
        private static RectTransform Column(Transform parent, string name, int halfIndex, int halves)
        {
            GameObject column = UiRuntime.CreateNode(name, parent);
            RectTransform rect = (RectTransform)column.transform;
            float min = (float)halfIndex / halves;
            float max = (float)(halfIndex + 1) / halves;

            rect.anchorMin = new Vector2(min, 0f);
            rect.anchorMax = new Vector2(max, 1f);
            rect.offsetMin = new Vector2(halfIndex == 0 ? 0f : UiSpace.Space8, 0f);
            rect.offsetMax = new Vector2(halfIndex == 0 ? -UiSpace.Space8 : 0f, 0f);
            return rect;
        }

        /// <summary>
        /// One stat card: a currency plate with an 80-unit picture on the left and the caption over the value on the
        /// right. Cards are thirds of their column, one 16-unit gap between neighbours.
        /// </summary>
        private void Card(RectTransform column, int index, Sprite icon, string caption,
            out TextMeshProUGUI value, out TextMeshProUGUI boon)
        {
            GameObject cardObject = UiRuntime.CreateNode(caption + "Card", column);
            RectTransform card = (RectTransform)cardObject.transform;

            float top = 1f - index / 3f;
            float bottom = 1f - (index + 1f) / 3f;
            card.anchorMin = new Vector2(0f, bottom);
            card.anchorMax = new Vector2(1f, top);
            card.offsetMin = new Vector2(0f, UiSpace.Space8);
            card.offsetMax = new Vector2(0f, -UiSpace.Space8);

            if (cardPlate != null)
            {
                Image plate = UiRuntime.CreatePanel(card, cardPlate, Color.white);
                plate.gameObject.name = "Plate";
                plate.type = Image.Type.Sliced;
                plate.pixelsPerUnitMultiplier = 0.5f;
                UiRuntime.Stretch(plate.rectTransform);
            }

            // The card's padding: 16 at each side, 8 above and below. The picture and the words both sit inside it.
            GameObject contentObject = UiRuntime.CreateNode("Content", card);
            RectTransform content = (RectTransform)contentObject.transform;
            UiRuntime.Stretch(content, UiSpace.Space16, UiSpace.Space8, UiSpace.Space16, UiSpace.Space8);

            Image iconImage = UiRuntime.CreateIcon("Icon", content);
            iconImage.sprite = icon;
            iconImage.color = Color.white;
            RectTransform iconRect = iconImage.rectTransform;
            iconRect.anchorMin = new Vector2(0f, 0.5f);
            iconRect.anchorMax = new Vector2(0f, 0.5f);
            iconRect.pivot = new Vector2(0f, 0.5f);
            iconRect.sizeDelta = new Vector2(CardIconSize, CardIconSize);
            iconRect.anchoredPosition = Vector2.zero;

            // Picture, one gap, then the words. The caption-over-value stack is exactly as tall as the picture.
            float textLeft = CardIconSize + UiSpace.Space16;
            float captionHeight = UiType.LineHeight(UiType.Role.Micro);
            float valueHeight = UiType.LineHeight(UiType.Role.Section);
            float stackTop = CardIconSize * 0.5f;
            float captionBottom = stackTop - captionHeight;

            TextMeshProUGUI captionLabel = UiRuntime.CreateText(content, "Caption", caption,
                UiType.Role.Micro, TextAlignmentOptions.MidlineLeft, idleTabInk);
            UiType.ApplyAuto(captionLabel, UiType.Role.Micro);
            Place(captionLabel.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(textLeft, captionBottom), new Vector2(0f, stackTop));

            // The value line is a horizontal row: the white number first, the green bonus right beside it. A layout
            // group keeps the bonus glued to the number whatever the number's width is.
            GameObject valueRowObject = UiRuntime.CreateNode("ValueRow", content);
            RectTransform valueRow = (RectTransform)valueRowObject.transform;
            float valueTop = captionBottom - UiSpace.Space4;
            Place(valueRow, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(textLeft, valueTop - valueHeight), new Vector2(0f, valueTop));

            HorizontalLayoutGroup valueLayout = valueRowObject.AddComponent<HorizontalLayoutGroup>();
            valueLayout.spacing = UiSpace.Space8;
            valueLayout.childAlignment = TextAnchor.MiddleLeft;
            valueLayout.childControlWidth = true;
            valueLayout.childControlHeight = true;
            valueLayout.childForceExpandWidth = false;
            valueLayout.childForceExpandHeight = false;
            valueLayout.childScaleWidth = false;
            valueLayout.childScaleHeight = false;

            value = UiRuntime.CreateText(valueRow, "Value", "-",
                UiType.Role.Section, TextAlignmentOptions.MidlineLeft, activeTabInk);
            value.textWrappingMode = TextWrappingModes.NoWrap;
            value.overflowMode = TextOverflowModes.Masking;
            LayoutElement valueElement = value.gameObject.AddComponent<LayoutElement>();
            valueElement.preferredHeight = valueHeight;

            boon = UiRuntime.CreateText(valueRow, "Boon", string.Empty,
                UiType.Role.Section, TextAlignmentOptions.MidlineLeft, boonInk);
            boon.textWrappingMode = TextWrappingModes.NoWrap;
            LayoutElement boonElement = boon.gameObject.AddComponent<LayoutElement>();
            boonElement.preferredHeight = valueHeight;
            boon.gameObject.SetActive(false);
        }

        private void BuildTabRow(RectTransform root)
        {
            GameObject row = UiRuntime.CreateNode("LogTabs", root);
            UiRuntime.Stretch((RectTransform)row.transform);

            // Rightmost tab is STATS (the default page), LOG sits to its left. Reading order stays LOG | STATS.
            statsTabLabel = Tab(row.transform, "StatTab", "STATS", 0, out statsUnderline, () => ShowTab(true));
            logTabLabel = Tab(row.transform, "LogTab", "LOG", 1, out logUnderline, () => ShowTab(false));
        }

        /// <summary>
        /// One tab: an invisible finger square with a small word at its top. The square is finger-sized so a
        /// phone can hit it; the word is one Small line, so the tabs stay quieter than the ability buttons.
        /// </summary>
        private TextMeshProUGUI Tab(Transform parent, string name, string caption, int index,
            out Image underline, UnityEngine.Events.UnityAction onClick)
        {
            Image hit = UiRuntime.CreatePanel(parent, null, Color.clear, raycast: true);
            hit.gameObject.name = name;

            RectTransform hitRect = hit.rectTransform;
            hitRect.anchorMin = new Vector2(1f, 1f);
            hitRect.anchorMax = new Vector2(1f, 1f);
            hitRect.pivot = new Vector2(1f, 1f);
            hitRect.sizeDelta = new Vector2(TabHitSize, TabHitSize);
            hitRect.anchoredPosition = new Vector2(-(UiSpace.Space8 + index * TabHitSize), 0f);

            Button button = hit.gameObject.AddComponent<Button>();
            button.targetGraphic = hit;
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(onClick);

            GameObject labelBox = UiRuntime.CreateNode("LabelBox", hit.transform);
            Place((RectTransform)labelBox.transform, new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, -TabRowHeight), Vector2.zero);

            TextMeshProUGUI label = UiRuntime.CreateText(labelBox.transform, "Label", caption,
                UiType.Role.Small, TextAlignmentOptions.Midline, idleTabInk);
            UiType.ApplyAuto(label, UiType.Role.Small);
            UiRuntime.Stretch(label.rectTransform, UiSpace.Space8, UiSpace.Space0, UiSpace.Space8, UiSpace.Space0);

            underline = UiRuntime.CreatePanel(labelBox.transform, null, underlineInk, raycast: false);
            underline.gameObject.name = "Underline";
            Place(underline.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(UiSpace.Space32, 0f), new Vector2(-UiSpace.Space32, 3f));
            underline.gameObject.SetActive(false);

            return label;
        }

        /// <summary>Anchors a rect to a normalised region with pixel insets. Kept local so the maths is in one place.</summary>
        private static void Place(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
        }

        // ------------------------------------------------------------------
        // Tabs
        // ------------------------------------------------------------------
        private void ShowTab(bool stats)
        {
            showingStats = stats;

            ScrollRect scroll = log != null ? log.Scroll : null;

            if (scroll != null)
            {
                scroll.gameObject.SetActive(!stats);
            }

            if (statsPanel != null)
            {
                statsPanel.SetActive(stats);
            }

            if (logTabLabel != null)
            {
                logTabLabel.color = stats ? idleTabInk : activeTabInk;
            }

            if (statsTabLabel != null)
            {
                statsTabLabel.color = stats ? activeTabInk : idleTabInk;
            }

            if (logUnderline != null)
            {
                logUnderline.gameObject.SetActive(!stats);
            }

            if (statsUnderline != null)
            {
                statsUnderline.gameObject.SetActive(stats);
                statsUnderline.color = underlineInk;
            }

            if (stats)
            {
                Bind();
                Refresh();
            }
            else
            {
                log?.PinToBottom();
            }
        }

        // ------------------------------------------------------------------
        // Data
        // ------------------------------------------------------------------
        private void Bind()
        {
            if (manager == null)
            {
                manager = HudController.Instance != null ? HudController.Instance.GameManager : null;
            }

            Subscribe();
        }

        private void Subscribe()
        {
            if (subscribed || manager == null || manager.Resolver == null)
            {
                return;
            }

            manager.Resolver.StatsChanged += OnStatsChanged;
            subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!subscribed || manager == null || manager.Resolver == null)
            {
                subscribed = false;
                return;
            }

            manager.Resolver.StatsChanged -= OnStatsChanged;
            subscribed = false;
        }

        private void OnStatsChanged()
        {
            if (showingStats)
            {
                Refresh();
            }
        }

        private void Refresh()
        {
            if (!showingStats)
            {
                return;
            }

            if (manager == null || manager.Party == null || manager.Resolver == null)
            {
                ShowEmpty();
                return;
            }

            StatResolver resolver = manager.Resolver;
            PartyConfig party = manager.Party;
            PerkLoadout boons = manager.Boons;

            int heroes = 0;
            double attack = 0d;
            double defense = 0d;
            double dps = 0d;
            double swingsPerSecond = 0d;
            double crit = 0d;
            double critDamage = 0d;
            double attackBoonTotal = 0d;
            double speedBoonTotal = 0d;

            for (int i = 0; i < party.Heroes.Count; i++)
            {
                HeroData hero = party.GetHero(i);

                if (hero == null)
                {
                    continue;
                }

                heroes++;

                double heroAttack = resolver.GetAttack(hero, i);
                double heroDefense = resolver.GetDefense(hero, i);
                double heroCrit = resolver.GetCritChance(hero, i);
                double heroCritDamage = resolver.GetCritDamage(hero, i);
                double interval = resolver.GetAttackInterval(hero, i);

                attack += heroAttack;
                defense += heroDefense;
                crit += heroCrit;
                critDamage += heroCritDamage;

                double safeInterval = interval > 0.05d ? interval : 0.05d;
                double critFactor = 1d + heroCrit * Math.Max(0d, heroCritDamage - 1d);

                dps += heroAttack / safeInterval * critFactor;
                swingsPerSecond += 1d / safeInterval;

                if (boons != null)
                {
                    attackBoonTotal += Math.Max(0d, boons.TotalFor(PerkEffectSpec.Op.AttackPercent, hero.HeroID));
                    speedBoonTotal += Math.Max(0d, boons.TotalFor(PerkEffectSpec.Op.AttackSpeedPercent, hero.HeroID));
                }
            }

            if (heroes == 0)
            {
                ShowEmpty();
                return;
            }

            double divisor = heroes;

            SetValue(attackValue, NumberFormatter.Format(attack));
            SetValue(defenseValue, NumberFormatter.Format(defense / divisor));
            SetValue(dpsValue, NumberFormatter.Format(dps));
            SetValue(attackSpeedValue, swingsPerSecond.ToString("0.00"));
            SetValue(critValue, (crit / divisor * 100d).ToString("0.0") + "%");
            SetValue(critDamageValue, "x" + (critDamage / divisor).ToString("0.00"));

            SetBoon(attackBoon, attackBoonTotal / divisor);
            SetBoon(attackSpeedBoon, speedBoonTotal / divisor);
        }

        private void ShowEmpty()
        {
            SetValue(attackValue, "-");
            SetValue(defenseValue, "-");
            SetValue(dpsValue, "-");
            SetValue(attackSpeedValue, "-");
            SetValue(critValue, "-");
            SetValue(critDamageValue, "-");

            if (attackBoon != null)
            {
                attackBoon.gameObject.SetActive(false);
            }

            if (attackSpeedBoon != null)
            {
                attackSpeedBoon.gameObject.SetActive(false);
            }
        }

        private static void SetValue(TextMeshProUGUI label, string text)
        {
            if (label != null)
            {
                label.SetText(text);
            }
        }

        /// <summary>
        /// Shows the green bonus in the value line (the layout group places it right after the number) or hides it
        /// when the party has no bonus. The label is one theme ink, never a colour tag.
        /// </summary>
        private static void SetBoon(TextMeshProUGUI label, double fraction)
        {
            if (label == null)
            {
                return;
            }

            bool show = fraction > 0.0005d;

            if (label.gameObject.activeSelf != show)
            {
                label.gameObject.SetActive(show);
            }

            if (show)
            {
                label.SetText("+" + (fraction * 100d).ToString("0.#") + "%");
            }
        }
    }
}
