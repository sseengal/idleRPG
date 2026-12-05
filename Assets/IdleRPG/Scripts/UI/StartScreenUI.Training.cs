using System.Collections.Generic;
using IdleRPG.Core;
using IdleRPG.Data;
using IdleRPG.Economy;
using IdleRPG.Progression;
using IdleRPG.Utils;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IdleRPG.UI
{
    /// <summary>
    /// TRAINING tab: one Gold chain per hero (3 columns) plus the party track paid with Perk Tokens (4th column).
    /// The party track is gated by the LOWEST hero's chain depth. Opening a node shows a card beside it; the card
    /// says why a node cannot be bought yet (gate, currency) or removes the button when there is nothing to buy.
    /// </summary>
    public sealed partial class StartScreenUI
    {
        private const int NodesPerLevel = 6;
        private const float LevelGap = 112f;   // breathing room between levels, where the level bar sits

        /// <summary>One level of scroll: closer to the end than this keeps the jump button hidden.</summary>
        private float ScrollButtonThreshold => NodesPerLevel * treeRowH + LevelGap;

        // ---- Node furniture (canvas units at the 1080 reference) ----
        // A square icon inside a TRUE diamond can be at most HALF the diamond's width: its corner sits on the
        // diagonal. The diamond itself is measured from the page width (MeasureColumns), so both follow it.
        private const float NodeRowGap = UiSpace.Space64 + UiSpace.Space32;   // vertical air: room for the pipe to read
        private const float PipeWidth = 32f;        // the link between two nodes
        private const float BadgeSize = 48f;        // the green plus
        private const float RimThickness = 0.06f;   // the gold rim, as a fraction of the diamond's half-width

        private float nodeIconSize = 120f;          // half the diamond: the largest square that stays inside

        // ---- Pinned column header ----
        private const float HeaderPortraitBox = 120f;   // the drawn HEIGHT every picture shares
        private const float HeaderCellWidth = 230f;
        private const float HeaderPartyCellWidth = 252f;

        /// <summary>The header cell: one breathing inset, the picture, one gap, the name line, one inset.</summary>
        private static float HeaderCellHeight =>
            2f * UiSpace.Space16 + HeaderPortraitBox + UiSpace.Space4 + UiType.LineHeight(UiType.Role.Small);

        private int treeHeroRows;
        private int treeLevelCount;
        private int treeNodeLayer;
        private float treeHeaderFraction = TreeHeaderFraction;
        private GameObject scrollDownButton;

        // ONE green plus per column, moved to that column's next node (see BuildColumnBadges).
        private Image[] columnBadges;

        private Image treeFill;
        private int popupColumn;

        private void ShowTraining()
        {
            EnsureManager();

            if (!treeBuilt)
            {
                BuildTrainingTree();
            }

            if (trainingPanel != null)
            {
                trainingPanel.SetActive(true);
            }

            RefreshTree();
            ScrollTreeToBottom();

            // The safe-area fitter and the layout group can resize the page one frame AFTER this call, which makes
            // the ScrollRect clamp its content. Re-apply once, on the next frame, so the tree really opens at its end.
            StartCoroutine(ScrollToBottomNextFrame());
        }

        private System.Collections.IEnumerator ScrollToBottomNextFrame()
        {
            yield return null;

            if (trainingPanel != null && trainingPanel.activeInHierarchy)
            {
                ScrollTreeToBottom();
            }
        }

        private void HideTraining()
        {
            ClosePopup();

            if (trainingPanel != null && trainingPanel.activeSelf)
            {
                trainingPanel.SetActive(false);
            }
        }

        private void BuildTrainingTree()
        {
            treeBuilt = true;
            EnsureManager();

            GameObject panel = new GameObject("TrainingPanel", typeof(RectTransform), typeof(Image));
            RectTransform pr = panel.GetComponent<RectTransform>();
            PageBand(pr);
            // The page draws NOTHING (owner, 2026-12-02): the strip, the diamonds and the wash sit on the lobby
            // page itself, like the battle page's chrome. The image stays, trace-coloured, so a stray tap on the
            // page never falls through to the lobby centre underneath it.
            Image panelImage = panel.GetComponent<Image>();
            panelImage.color = UiTheme.VeilTrace;
            trainingPanel = panel;

            // The header band is ONE cell plus its air, in canvas units - so the gap between the tiles and the
            // first row stays the same on every screen instead of being a fraction that grows on a tall phone.
            Canvas.ForceUpdateCanvases();
            float panelHeight = pr.rect.height;
            MeasureColumns(pr.rect.width);
            treeHeaderFraction = panelHeight > HeaderCellHeight
                ? Mathf.Clamp01(1f - HeaderCellHeight / panelHeight)
                : TreeHeaderFraction;

            BuildColumnHeaders(panel.transform);

            GameObject scrollGO = new GameObject("Scroll", typeof(RectTransform), typeof(Image), typeof(ScrollRect));
            RectTransform sr = scrollGO.GetComponent<RectTransform>();
            sr.SetParent(panel.transform, false);
            sr.anchorMin = new Vector2(0f, 0f);
            sr.anchorMax = new Vector2(1f, treeHeaderFraction);
            sr.offsetMin = Vector2.zero;
            sr.offsetMax = Vector2.zero;
            // The scroll area draws no face of its own: the tree sits on the page, and a lighter strip behind it
            // read as a second panel. The image stays (invisible) because a scroll needs a graphic to drag on.
            scrollGO.GetComponent<Image>().color = UiTheme.VeilTrace;
            treeScroll = scrollGO.GetComponent<ScrollRect>();
            treeScroll.horizontal = false;
            treeScroll.vertical = true;
            treeScroll.movementType = ScrollRect.MovementType.Clamped;
            treeScroll.scrollSensitivity = 40f;

            GameObject viewport = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
            RectTransform vr = viewport.GetComponent<RectTransform>();
            vr.SetParent(scrollGO.transform, false);
            vr.anchorMin = Vector2.zero;
            vr.anchorMax = Vector2.one;
            vr.offsetMin = Vector2.zero;
            vr.offsetMax = Vector2.zero;
            viewport.GetComponent<Image>().color = Color.clear;
            treeScroll.viewport = vr;

            TrainingTreeDef tree = manager != null && manager.Training != null ? manager.Training.Tree : null;

            int heroRows = 0;
            List<TrainingNode> partyNodes = new List<TrainingNode>();

            if (tree != null)
            {
                IReadOnlyList<TrainingNode> nodes = tree.Nodes;

                for (int i = 0; i < nodes.Count; i++)
                {
                    TrainingNode node = nodes[i];

                    if (node == null)
                    {
                        continue;
                    }

                    if (node.Branch == TrainingBranch.Left)
                    {
                        if (node.Order + 1 > heroRows)
                        {
                            heroRows = node.Order + 1;
                        }
                    }
                    else if (node.IsPartyNode)
                    {
                        partyNodes.Add(node);
                    }
                }
            }

            treeHeroRows = Mathf.Max(1, heroRows);
            treeLevelCount = Mathf.Max(1, Mathf.CeilToInt(treeHeroRows / (float)NodesPerLevel));
            treeContentHeight = treeTopPad * 2f + treeHeroRows * treeRowH + treeLevelCount * LevelGap;

            GameObject content = new GameObject("Content", typeof(RectTransform));
            treeContent = content.GetComponent<RectTransform>();
            treeContent.SetParent(viewport.transform, false);
            treeContent.anchorMin = new Vector2(0f, 1f);
            treeContent.anchorMax = new Vector2(1f, 1f);
            treeContent.pivot = new Vector2(0.5f, 1f);
            treeContent.anchoredPosition = Vector2.zero;
            treeContent.sizeDelta = new Vector2(0f, treeContentHeight);
            treeScroll.content = treeContent;

            int heroColumns = Mathf.Min(3, columnX.Length - 1);
            treeColumns.Clear();

            for (int i = 0; i < heroColumns; i++)
            {
                HeroData hero = HeroForColumn(i);
                treeColumns.Add(new TreeColumn
                {
                    HeroId = hero != null ? hero.HeroID : string.Empty,
                    FrontierOrder = 0
                });
            }

            treeColumns.Add(new TreeColumn { HeroId = string.Empty, FrontierOrder = 0 });   // party

            // One continuous fill: it rises row by row with the weakest hero, and stops at the next party gate
            // that has not been bought yet. Drawn behind the connectors, nodes and level bars.
            GameObject fillGO = new GameObject("LevelFill", typeof(RectTransform), typeof(Image));
            RectTransform fillRect = fillGO.GetComponent<RectTransform>();
            fillRect.SetParent(treeContent, false);
            fillRect.anchorMin = new Vector2(0f, 0f);
            fillRect.anchorMax = new Vector2(1f, 0f);
            fillRect.pivot = new Vector2(0.5f, 0f);
            fillRect.offsetMin = Vector2.zero;
            fillRect.offsetMax = Vector2.zero;
            fillRect.sizeDelta = new Vector2(0f, 0f);
            fillRect.anchoredPosition = Vector2.zero;
            treeFill = fillGO.GetComponent<Image>();
            treeFill.color = UiTheme.GoldGlow;
            treeFill.raycastTarget = false;

            treeNodeLayer = treeContent.childCount;   // the fill sits behind everything added below

            // Tap anywhere off a node to dismiss the card. It sits behind the nodes, so tapping a node still
            // switches the card, and drags still bubble to the ScrollRect, so scrolling keeps working.
            GameObject catcher = new GameObject("DismissCatcher", typeof(RectTransform), typeof(Image), typeof(Button));
            RectTransform cap = catcher.GetComponent<RectTransform>();
            cap.SetParent(treeContent, false);
            cap.anchorMin = Vector2.zero;
            cap.anchorMax = Vector2.one;
            cap.offsetMin = Vector2.zero;
            cap.offsetMax = Vector2.zero;
            Image catcherImage = catcher.GetComponent<Image>();
            catcherImage.color = Color.clear;
            Button catcherButton = catcher.GetComponent<Button>();
            catcherButton.targetGraphic = catcherImage;
            catcherButton.transition = Selectable.Transition.None;
            catcherButton.onClick.AddListener(ClosePopup);
            catcher.transform.SetSiblingIndex(treeNodeLayer);

            if (tree != null)
            {
                IReadOnlyList<TrainingNode> nodes = tree.Nodes;

                for (int c = 0; c < heroColumns; c++)
                {
                    string heroId = treeColumns[c].HeroId;

                    if (heroId.Length == 0)
                    {
                        continue;
                    }

                    for (int i = 0; i < nodes.Count; i++)
                    {
                        TrainingNode node = nodes[i];

                        if (node == null || node.Branch != TrainingBranch.Left || node.HeroID != heroId)
                        {
                            continue;
                        }

                        float centerY = NodeYFromTop(node.Order);
                        float connector = node.Order < treeHeroRows - 1 ? ConnectorLength(node.Order, node.Order + 1) : 0f;
                        MakeNode(node, columnX[c], centerY, c, connector);
                    }
                }

                int partyColumn = treeColumns.Count - 1;

                for (int i = 0; i < partyNodes.Count; i++)
                {
                    int gate = Mathf.Clamp(partyNodes[i].RequiresLeftNodes, 0, Mathf.Max(0, treeHeroRows - 1));
                    int nextGate = i + 1 < partyNodes.Count
                        ? Mathf.Clamp(partyNodes[i + 1].RequiresLeftNodes, 0, Mathf.Max(0, treeHeroRows - 1))
                        : gate;

                    float partyY = NodeYFromTop(gate);
                    float partyConnector = i + 1 < partyNodes.Count ? ConnectorLength(gate, nextGate) : 0f;
                    MakeNode(partyNodes[i], columnX[partyColumn], partyY, partyColumn, partyConnector);
                }
            }

            // Level bars: a thin gold strip with dark ink, centred in each level gap and drawn in front.
            for (int level = 0; level < treeLevelCount; level++)
            {
                float barFromBottom = treeTopPad + (level + 1) * NodesPerLevel * treeRowH + level * LevelGap + LevelGap * 0.5f;
                CreateLevelBar(treeContent, treeContentHeight - barFromBottom, level + 1);
            }

            BuildColumnBadges();

            // The jump button sits INSIDE the page, clear of the nav bar underneath.
            scrollDownButton = IconBtn(panel.transform, "ScrollDown", new Vector2(0.845f, 0.02f),
                new Vector2(0.985f, 0.12f), ArrowSprite(), ScrollTreeToBottom);

            if (treeScroll != null)
            {
                treeScroll.onValueChanged.AddListener(_ => RefreshScrollButton());
            }

            BuildPopup(treeContent);
            trainingPanel.SetActive(false);
        }

        /// <summary>
        /// Sizes the four columns from the page: a fixed side pad, a fixed gap, and the diamond that fits what is
        /// left. This is what keeps the outer diamonds inside the page on every safe area - the old hard-coded
        /// centres were tuned for a full 1080 canvas and spilled off the edge once the page gained its margins.
        ///
        /// ELI5: measure the shelf, divide it into four slots, and let a diamond fill each slot minus the air
        /// between them. They can never clip again.
        /// </summary>
        private void MeasureColumns(float pageWidth)
        {
            const float sidePad = UiSpace.Space16;
            const float gap = UiSpace.Space16;
            int columns = columnX.Length;

            float available = pageWidth - 2f * sidePad - (columns - 1) * gap;
            nodeSize = Mathf.Clamp(available / columns, 96f, MaxNodeSize);
            nodeIconSize = nodeSize * 0.5f;

            for (int i = 0; i < columns; i++)
            {
                columnX[i] = sidePad + nodeSize * 0.5f + i * (nodeSize + gap);
            }

            treeTopPad = nodeSize * 0.5f;
            treeRowH = nodeSize + NodeRowGap;
        }

        /// <summary>Distance from the content top to the centre of the node at <paramref name="order"/>.</summary>
        private float NodeYFromTop(int order)
        {
            int level = Mathf.Clamp(order / NodesPerLevel, 0, Mathf.Max(0, treeLevelCount - 1));
            float fromBottom = treeTopPad + order * treeRowH + level * LevelGap + treeRowH * 0.5f;
            return treeContentHeight - fromBottom;
        }

        /// <summary>Centre-to-centre distance between two nodes, including the gaps of the levels between them.</summary>
        private float ConnectorLength(int lowerOrder, int upperOrder)
        {
            int gaps = Mathf.Abs(upperOrder / NodesPerLevel - lowerOrder / NodesPerLevel);
            return (upperOrder - lowerOrder) * treeRowH + gaps * LevelGap;
        }

        /// <summary>The chain position of a node: its order for a hero, its gate for the party.</summary>
        private static int OrderOf(TrainingNode node)
        {
            return node.Branch == TrainingBranch.Right ? node.RequiresLeftNodes : node.Order;
        }

        private void ScrollTreeToBottom()
        {
            if (treeScroll == null || treeContent == null)
            {
                return;
            }

            Canvas.ForceUpdateCanvases();

            // Use the ScrollRect's own coordinate (0 = bottom) instead of writing the content's position: a layout
            // pass that lands after this call (the safe-area fitter, a page resize) would otherwise snap the tree
            // back to the top.
            treeScroll.StopMovement();
            treeScroll.verticalNormalizedPosition = 0f;
            RefreshScrollButton();
        }

        // ------------------------------------------------------------------
        // Pinned column headers: who owns which track
        // ------------------------------------------------------------------
        private void BuildColumnHeaders(Transform parent)
        {
            // No shared strip any more: each branch wears its OWN tile, the same plate the header's currencies use.
            GameObject band = new GameObject("TreeHeader", typeof(RectTransform));
            RectTransform sr = band.GetComponent<RectTransform>();
            sr.SetParent(parent, false);
            sr.anchorMin = new Vector2(0f, treeHeaderFraction);
            sr.anchorMax = new Vector2(1f, 1f);
            sr.offsetMin = Vector2.zero;
            sr.offsetMax = Vector2.zero;

            int heroColumns = Mathf.Min(3, columnX.Length - 1);

            for (int i = 0; i < heroColumns; i++)
            {
                BuildHeroHeader(band.transform, i, HeroForColumn(i));
            }

            BuildPartyHeader(band.transform, columnX.Length - 1);
        }

        private void BuildHeroHeader(Transform parent, int column, HeroData hero)
        {
            Transform cell = BuildHeaderCell(parent, "HeroColumn" + column, column, HeaderCellWidth);
            BuildHeaderPicture(cell, UiParts.HeroPoster(hero), HeaderCellWidth);   // the real idle frame
            BuildHeaderName(cell, hero != null ? hero.HeroName : "Empty");
        }

        private void BuildPartyHeader(Transform parent, int column)
        {
            // Same tile and same picture rule as the heroes: the three-hero painting the bottom Party tab wears.
            Transform cell = BuildHeaderCell(parent, "PartyColumn", column, HeaderPartyCellWidth);
            BuildHeaderPicture(cell, tabPartyIcon, HeaderPartyCellWidth);
            BuildHeaderName(cell, "Party");
        }

        /// <summary>
        /// One branch cell: NO plate - the picture and the name sit straight on the page. The image stays as a
        /// trace-coloured tap area, so the whole cell still jumps its column to the frontier.
        /// </summary>
        private Transform BuildHeaderCell(Transform parent, string name, int column, float width)
        {
            GameObject cell = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            RectTransform cr = cell.GetComponent<RectTransform>();
            cr.SetParent(parent, false);
            cr.anchorMin = new Vector2(0f, 0.5f);
            cr.anchorMax = new Vector2(0f, 0.5f);
            cr.pivot = new Vector2(0.5f, 0.5f);
            cr.sizeDelta = new Vector2(width, HeaderCellHeight);
            cr.anchoredPosition = new Vector2(columnX[column], 0f);

            Image hit = cell.GetComponent<Image>();
            hit.color = UiTheme.VeilTrace;   // no plate: the picture and the name sit on the page itself
            hit.raycastTarget = true;

            Button button = cell.GetComponent<Button>();
            button.targetGraphic = hit;
            button.transition = Selectable.Transition.None;
            int captured = column;
            button.onClick.AddListener(() => ScrollToColumn(captured));

            Coffee.UIEffects.UIEffect effect = cell.AddComponent<Coffee.UIEffects.UIEffect>();
            UiPlateButton plate = cell.AddComponent<UiPlateButton>();
            plate.Bind(cr, hit, null, effect, button, UiTheme.VeilTrace, UiTheme.VeilTrace);

            return cell.transform;
        }

        /// <summary>The branch picture: one shared drawn HEIGHT, width from its own aspect, inset by one space.</summary>
        private static void BuildHeaderPicture(Transform cell, Sprite art, float cellWidth)
        {
            GameObject portraitGO = new GameObject("Portrait", typeof(RectTransform), typeof(Image));
            RectTransform prt = portraitGO.GetComponent<RectTransform>();
            prt.SetParent(cell, false);
            prt.anchorMin = new Vector2(0.5f, 1f);
            prt.anchorMax = new Vector2(0.5f, 1f);
            prt.pivot = new Vector2(0.5f, 1f);
            prt.anchoredPosition = new Vector2(0f, -UiSpace.Space16);
            prt.sizeDelta = PosterSize(art, cellWidth - 2f * UiSpace.Space16);

            Image portrait = portraitGO.GetComponent<Image>();
            portrait.sprite = art;
            portrait.preserveAspect = true;
            portrait.raycastTarget = false;
            portrait.color = art != null ? Color.white : UiTheme.InkGhost;
        }

        /// <summary>The name line, pinned to the tile's bottom inset, so it sits right under the picture.</summary>
        private static void BuildHeaderName(Transform cell, string label)
        {
            TextMeshProUGUI text = Text(cell, "Name", Vector2.zero, Vector2.one, label,
                UiType.Role.Small, Color.white);
            text.textWrappingMode = TextWrappingModes.NoWrap;
            UiType.ApplyAuto(text, UiType.Role.Small);

            RectTransform rt = text.rectTransform;
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.offsetMin = new Vector2(UiSpace.Space4, UiSpace.Space16);
            rt.offsetMax = new Vector2(-UiSpace.Space4, UiSpace.Space16 + UiType.LineHeight(UiType.Role.Small));
        }

        /// <summary>
        /// The drawn size of a header picture. The HEIGHT is shared by every column, so three heroes and the
        /// party badge line up; the width follows each picture's own aspect and is capped by the cell.
        ///
        /// ELI5: all faces are the same height. A wide picture just gets wider, it is never squashed.
        /// </summary>
        private static Vector2 PosterSize(Sprite art, float maxWidth)
        {
            float height = HeaderPortraitBox;
            float width = height;

            if (art != null && art.rect.height > 0f)
            {
                float aspect = art.rect.width / art.rect.height;
                width = height * aspect;

                if (width > maxWidth)
                {
                    width = maxWidth;
                    height = width / aspect;
                }
            }

            return new Vector2(width, height);
        }

        private HeroData HeroForColumn(int column)
        {
            if (manager == null || manager.Party == null || column < 0 || column >= manager.Party.Heroes.Count)
            {
                return null;
            }

            return manager.Party.Heroes[column];
        }

        private string HeroName(string heroId)
        {
            if (manager != null && manager.Party != null)
            {
                for (int i = 0; i < manager.Party.Heroes.Count; i++)
                {
                    HeroData hero = manager.Party.Heroes[i];

                    if (hero != null && hero.HeroID == heroId)
                    {
                        return hero.HeroName;
                    }
                }
            }

            return "a hero";
        }

        // ------------------------------------------------------------------
        // One node: soft diamond + icon + pipe
        // ------------------------------------------------------------------
        private void MakeNode(TrainingNode node, float xPx, float centerY, int column, float connectorLength)
        {
            Image pipe = null;

            if (connectorLength > 0f)
            {
                // ONE image, two states: a dark silhouette (the road ahead) that turns gold once this node is
                // owned. One object, not three - the page holds more than a thousand of them.
                GameObject conGO = new GameObject("Con", typeof(RectTransform), typeof(Image));
                RectTransform cr = conGO.GetComponent<RectTransform>();
                cr.SetParent(treeContent, false);
                cr.anchorMin = new Vector2(0f, 1f);
                cr.anchorMax = new Vector2(0f, 1f);
                cr.pivot = new Vector2(0.5f, 0.5f);
                cr.sizeDelta = new Vector2(PipeWidth, connectorLength);
                cr.anchoredPosition = new Vector2(xPx, -(centerY - connectorLength * 0.5f));
                cr.SetSiblingIndex(treeNodeLayer);   // behind the nodes, above the fill

                pipe = conGO.GetComponent<Image>();
                pipe.color = UiTheme.SurfaceChip;
                pipe.raycastTarget = false;
            }

            GameObject nodeGO = new GameObject("Node_" + node.NodeID, typeof(RectTransform));
            RectTransform nr = nodeGO.GetComponent<RectTransform>();
            nr.SetParent(treeContent, false);
            nr.anchorMin = new Vector2(0f, 1f);
            nr.anchorMax = new Vector2(0f, 1f);
            nr.pivot = new Vector2(0.5f, 0.5f);
            nr.sizeDelta = new Vector2(nodeSize, nodeSize);
            nr.anchoredPosition = new Vector2(xPx, -centerY);

            // The whole node takes the tap. The pad is a trace-coloured image (invisible to the eye, still a
            // raycast target), so the touch square stays the full node whatever shape the diamond has.
            GameObject hitGO = new GameObject("Hit", typeof(RectTransform), typeof(Image));
            RectTransform hr = hitGO.GetComponent<RectTransform>();
            hr.SetParent(nodeGO.transform, false);
            UiRuntime.Stretch(hr);
            Image hit = hitGO.GetComponent<Image>();
            hit.color = UiTheme.VeilTrace;

            // The slot and its rim: the fill is always the same dark as an unowned pipe, and a gold outline is
            // shown on top once the node is purchased, so "owned" reads without changing the slot's colour.
            GameObject diaGO = new GameObject("Diamond", typeof(RectTransform), typeof(Image));
            RectTransform dr = diaGO.GetComponent<RectTransform>();
            dr.SetParent(nodeGO.transform, false);
            UiRuntime.Stretch(dr);
            Image diamond = diaGO.GetComponent<Image>();
            diamond.sprite = DiamondSprite();
            diamond.color = UiTheme.SurfaceChip;   // the SAME colour as an unowned pipe: slot and road, one material
            diamond.raycastTarget = false;

            // Real art when the icon set has one for this effect; the letter is built ONLY as the fallback, so a
            // full tree does not carry 1,357 unused text meshes.
            Sprite nodeArt = trainingIcons != null ? trainingIcons.IconFor(node.Effect) : null;
            Image art = null;
            TextMeshProUGUI letter = null;

            if (nodeArt != null)
            {
                GameObject artGO = new GameObject("Art", typeof(RectTransform), typeof(Image));
                RectTransform artRect = artGO.GetComponent<RectTransform>();
                artRect.SetParent(nodeGO.transform, false);
                artRect.anchorMin = new Vector2(0.5f, 0.5f);
                artRect.anchorMax = new Vector2(0.5f, 0.5f);
                artRect.pivot = new Vector2(0.5f, 0.5f);
                artRect.sizeDelta = new Vector2(nodeIconSize, nodeIconSize);
                artRect.anchoredPosition = Vector2.zero;

                art = artGO.GetComponent<Image>();
                art.sprite = nodeArt;
                art.preserveAspect = true;
                art.raycastTarget = false;
            }
            else
            {
                letter = Text(nodeGO.transform, "Icon", Vector2.zero, Vector2.one, IconLetter(node.Effect),
                    UiType.Role.Section, Color.white);
                letter.raycastTarget = false;
            }

            // The gold rim, drawn last so its edge is never covered. Hidden until the node is owned.
            GameObject rimGO = new GameObject("Rim", typeof(RectTransform), typeof(Image));
            RectTransform rimRect = rimGO.GetComponent<RectTransform>();
            rimRect.SetParent(nodeGO.transform, false);
            UiRuntime.Stretch(rimRect);
            Image rim = rimGO.GetComponent<Image>();
            rim.sprite = DiamondRimSprite();
            rim.color = UiTheme.AccentBright;
            rim.raycastTarget = false;
            rim.enabled = false;

            Button button = nodeGO.AddComponent<Button>();
            button.targetGraphic = hit;
            button.transition = Selectable.Transition.None;

            // The tree is the one place that opts OUT of the shared press: 1,357 nodes would each carry a component
            // that ticks every frame, for a squeeze nobody asked for.
            nodeGO.AddComponent<UiPressSkip>();

            TrainingNode captured = node;
            int capturedColumn = column;
            button.onClick.AddListener(() => OnNodeTap(captured, capturedColumn));

            // No per-node UiPlateButton / UIEffect on purpose: 1,357 of each ticked every frame and only two of
            // their effects were ever visible. The green plus lives once per column (BuildColumnBadges).
            treeViews.Add(new TreeView
            {
                Node = node,
                Icon = art,
                Rim = rim,
                Pipe = pipe,
                Letter = letter,
                Rect = nr,
                Column = column
            });
        }

        // ------------------------------------------------------------------
        // The green plus
        //
        // ONE per column, moved to that column's next node. Every node used to carry its own copy, so 1,357
        // nodes held 1,357 images of which at most four were ever visible.
        // ------------------------------------------------------------------
        private void BuildColumnBadges()
        {
            int columns = treeColumns.Count;
            columnBadges = new Image[columns];

            Sprite plusArt = UiSkin.Current.plusIcon;
            Sprite badgeArt = plusArt != null ? plusArt : CircleSprite();
            Color badgeTint = plusArt != null ? Color.white : UiTheme.GreenBadge;

            for (int i = 0; i < columns; i++)
            {
                Image badge = UiRuntime.CreateIcon("NextBadge" + i, treeContent);
                badge.sprite = badgeArt;
                badge.color = badgeTint;
                RectTransform badgeRect = badge.rectTransform;
                badgeRect.anchorMin = new Vector2(0f, 1f);
                badgeRect.anchorMax = new Vector2(0f, 1f);
                badgeRect.pivot = new Vector2(0.5f, 0.5f);
                badgeRect.sizeDelta = new Vector2(BadgeSize, BadgeSize);
                badge.gameObject.SetActive(false);
                columnBadges[i] = badge;
            }
        }

        /// <summary>Moves each column's plus onto that column's next node. Refresh-driven - no per-frame polling.</summary>
        private void RefreshColumnBadges(TrainingNode[] nextByColumn, Vector2[] nextPosition)
        {
            if (columnBadges == null || nextByColumn == null || nextPosition == null)
            {
                return;
            }

            int count = Mathf.Min(columnBadges.Length, nextByColumn.Length);

            for (int i = 0; i < count; i++)
            {
                if (columnBadges[i] == null)
                {
                    continue;
                }

                bool hasNext = nextByColumn[i] != null;
                columnBadges[i].gameObject.SetActive(hasNext);

                if (hasNext)
                {
                    float offset = nodeSize * 0.3f;   // the diamond's lower-right edge, at 45 degrees
                    columnBadges[i].rectTransform.anchoredPosition =
                        new Vector2(nextPosition[i].x + offset, nextPosition[i].y - offset);
                }
            }
        }

        // ------------------------------------------------------------------
        // Colours, bands, frontier rows
        // ------------------------------------------------------------------
        private void RefreshTree()
        {
            EnsureManager();

            if (manager == null || manager.Training == null)
            {
                return;
            }

            TrainingService training = manager.Training;
            TrainingNode[] nextByColumn = new TrainingNode[treeColumns.Count];
            Vector2[] nextPosition = new Vector2[treeColumns.Count];

            for (int i = 0; i < treeViews.Count; i++)
            {
                TreeView view = treeViews[i];

                if (training.CanUnlock(view.Node))
                {
                    int c = Mathf.Clamp(view.Column, 0, treeColumns.Count - 1);

                    if (nextByColumn[c] == null)
                    {
                        nextByColumn[c] = view.Node;
                        nextPosition[c] = view.Rect.anchoredPosition;
                    }
                }
            }

            for (int i = 0; i < treeViews.Count; i++)
            {
                TreeView view = treeViews[i];
                bool unlocked = training.IsUnlocked(view.Node);
                int c = Mathf.Clamp(view.Column, 0, treeColumns.Count - 1);
                bool isNext = !unlocked && nextByColumn[c] == view.Node;

                // ONE rule: available (owned or next) is full colour, everything else is the one off-ink. The dark
                // diamond behind it never changes, so the ICON carries the state.
                Color iconTint = unlocked || isNext ? Color.white : UiTheme.InkOff;

                if (view.Icon != null)
                {
                    view.Icon.color = iconTint;
                }

                if (view.Letter != null)
                {
                    view.Letter.color = iconTint;   // fallback glyph, used only while there is no art
                }

                if (view.Pipe != null)
                {
                    // The pipe above this node is the road ahead (dark) until this node is owned, then gold. The
                    // same dark also fills the slot behind the icon, so slot and road read as one material.
                    view.Pipe.color = unlocked ? UiTheme.AccentBright : UiTheme.SurfaceChip;
                }

                if (view.Rim != null)
                {
                    view.Rim.enabled = unlocked;   // a purchased node wears the gold outline
                }
            }

            RefreshColumnBadges(nextByColumn, nextPosition);

            RefreshColumns(training);

            if (treePopup != null && treePopup.activeSelf)
            {
                UpdatePopup();
            }
        }

        private void RefreshColumns(TrainingService training)
        {
            // Frontier row per column (money does not matter here - only the gate); used by the portrait jump.
            int[] frontierOrders = new int[treeColumns.Count];

            for (int i = 0; i < frontierOrders.Length; i++)
            {
                frontierOrders[i] = -1;
            }

            for (int i = 0; i < treeViews.Count; i++)
            {
                TreeView view = treeViews[i];

                if (training.IsUnlocked(view.Node) || view.Node.IsDeferred)
                {
                    continue;
                }

                int c = Mathf.Clamp(view.Column, 0, treeColumns.Count - 1);
                int order = OrderOf(view.Node);

                if (frontierOrders[c] < 0 || order < frontierOrders[c])
                {
                    frontierOrders[c] = order;
                }
            }

            for (int i = 0; i < treeColumns.Count; i++)
            {
                TreeColumn column = treeColumns[i];
                column.FrontierOrder = frontierOrders[i] >= 0 ? frontierOrders[i] : 0;
                treeColumns[i] = column;
            }

            // The fill rises one ROW at a time: as far as the weakest hero has climbed, but never past a party
            // node that is still unbought (that node is the party track's hand on the bar).
            int lowest = training.LowestLeftCount;
            int gateLimit = treeHeroRows;

            if (manager.Training != null && manager.Training.Tree != null)
            {
                IReadOnlyList<TrainingNode> nodes = manager.Training.Tree.Nodes;

                for (int i = 0; i < nodes.Count; i++)
                {
                    TrainingNode node = nodes[i];

                    if (node == null || node.Branch != TrainingBranch.Right || !node.IsPartyNode || node.IsDeferred)
                    {
                        continue;
                    }

                    if (!training.IsUnlocked(node))
                    {
                        gateLimit = Mathf.Clamp(node.RequiresLeftNodes, 0, treeHeroRows);
                        break;
                    }
                }
            }

            int fillRows = Mathf.Clamp(Mathf.Min(lowest, gateLimit), 0, treeHeroRows);
            float fillHeight = fillRows <= 0
                ? 0f
                : treeTopPad + fillRows * treeRowH + (fillRows / NodesPerLevel) * LevelGap;

            if (treeFill != null)
            {
                treeFill.rectTransform.sizeDelta = new Vector2(0f, fillHeight);
            }
        }

        private void ScrollToColumn(int column)
        {
            if (treeScroll == null || treeContent == null || column < 0 || column >= treeColumns.Count)
            {
                return;
            }

            Canvas.ForceUpdateCanvases();

            float viewH = treeScroll.viewport != null ? treeScroll.viewport.rect.height : 0f;
            float limit = Mathf.Max(0f, treeContentHeight - viewH);
            float center = NodeYFromTop(treeColumns[column].FrontierOrder);
            float target = Mathf.Clamp(center - viewH * 0.5f, 0f, limit);

            // Same reason as ScrollTreeToBottom: drive the ScrollRect, not the content's position.
            treeScroll.StopMovement();
            treeScroll.verticalNormalizedPosition = limit > 0f ? 1f - target / limit : 0f;
            RefreshScrollButton();
        }

        // ------------------------------------------------------------------
        // Node card beside the node (not a modal)
        // ------------------------------------------------------------------
        private void BuildPopup(Transform parent)
        {
            GameObject card = new GameObject("TreePopup", typeof(RectTransform), typeof(Image));
            RectTransform cr = card.GetComponent<RectTransform>();
            cr.SetParent(parent, false);
            cr.anchorMin = new Vector2(0f, 1f);
            cr.anchorMax = new Vector2(0f, 1f);
            cr.pivot = new Vector2(0f, 0.5f);
            cr.sizeDelta = new Vector2(560f, 300f);
            card.GetComponent<Image>().color = UiTheme.SurfaceRaised;
            card.GetComponent<Image>().sprite = UiRuntime.PlateSprite;
            card.GetComponent<Image>().type = Image.Type.Sliced;
            treePopup = card;

            popupTitle = Text(card.transform, "Title", new Vector2(0.05f, 0.76f), new Vector2(0.95f, 0.97f),
                string.Empty, UiType.Role.Section, UiTheme.Text);
            popupBody = Text(card.transform, "Body", new Vector2(0.05f, 0.52f), new Vector2(0.95f, 0.75f),
                string.Empty, UiType.Role.Sentence, UiTheme.InkMedium);
            popupBuy = Btn(card.transform, "Buy", new Vector2(0.12f, 0.04f), new Vector2(0.88f, 0.52f), "Buy",
                UiTheme.Orange, UiType.Role.Section, BuyPopup);

            // The skin's real currency art (a drawn circle and star stay only as the fallback).
            Sprite goldArt = UiSkin.Current.goldIcon;
            Sprite tokenArt = UiSkin.Current.tokenIcon;

            popupCoin = MakeCardIcon(popupBuy.transform, goldArt != null ? goldArt : CircleSprite(),
                goldArt != null ? Color.white : UiTheme.GoldDeep);
            popupStar = MakeCardIcon(popupBuy.transform, tokenArt != null ? tokenArt : StarSprite(),
                tokenArt != null ? Color.white : UiTheme.Purple);
            popupStar.gameObject.SetActive(false);

            treePopup.SetActive(false);
        }

        private static Image MakeCardIcon(Transform parent, Sprite sprite, Color color)
        {
            GameObject go = new GameObject("CostIcon", typeof(RectTransform), typeof(Image));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = new Vector2(1f, 0.5f);
            rt.anchorMax = new Vector2(1f, 0.5f);
            rt.pivot = new Vector2(1f, 0.5f);
            rt.sizeDelta = new Vector2(40f, 40f);
            rt.anchoredPosition = new Vector2(-22f, 0f);

            Image image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.preserveAspect = true;   // real currency art is taller than wide
            image.raycastTarget = false;
            return image;
        }

        private void OnNodeTap(TrainingNode node, int column)
        {
            if (treePopup == null || manager == null || manager.Training == null)
            {
                return;
            }

            if (popupNode == node && treePopup.activeSelf)
            {
                ClosePopup();
                return;
            }

            popupNode = node;
            popupColumn = column;

            RectTransform card = treePopup.GetComponent<RectTransform>();
            RectTransform nodeRect = null;

            for (int i = 0; i < treeViews.Count; i++)
            {
                if (treeViews[i].Node == node)
                {
                    nodeRect = treeViews[i].Rect;
                    break;
                }
            }

            if (nodeRect != null)
            {
                // The card sits BESIDE its node, centred on the same row: right of the two left columns, left of
                // the two right ones. It never flips, so it cannot appear to jump around while you scroll.
                bool toRight = column <= 1;
                Vector2 p = nodeRect.anchoredPosition;
                float gap = nodeSize * 0.5f + UiSpace.Space16;

                card.pivot = new Vector2(toRight ? 0f : 1f, 0.5f);
                card.anchoredPosition = new Vector2(p.x + (toRight ? gap : -gap), p.y);
            }

            treePopup.transform.SetAsLastSibling();
            treePopup.SetActive(true);
            UpdatePopup();
            ClampPopupToView();
        }

        /// <summary>
        /// Keeps the open card inside the scroll view without detaching it from its node: the card is centred on
        /// the node and only the overflow moves. Runs after <see cref="UpdatePopup"/>, so the height it clamps is
        /// the real one (with or without the buy button).
        /// </summary>
        private void ClampPopupToView()
        {
            if (treePopup == null || treeContent == null || treeScroll == null || treeScroll.viewport == null)
            {
                return;
            }

            RectTransform card = treePopup.GetComponent<RectTransform>();
            Canvas.ForceUpdateCanvases();

            Rect viewport = treeScroll.viewport.rect;
            float cardWidth = card.rect.width;
            float cardHeight = card.rect.height;
            float scroll = treeContent.anchoredPosition.y;   // content top above the view top
            float margin = UiSpace.Space8;
            Vector2 position = card.anchoredPosition;

            // Vertical: the visible band, measured from the content's top, is [scroll, scroll + viewport height].
            if (viewport.height > cardHeight + 2f * margin)
            {
                float highest = -(scroll + margin + cardHeight * 0.5f);
                float lowest = -(scroll + viewport.height - margin - cardHeight * 0.5f);
                position.y = Mathf.Clamp(position.y, lowest, highest);
            }
            else
            {
                position.y = -(scroll + viewport.height * 0.5f);
            }

            // Horizontal: keep the card's own left edge inside the page.
            float left = card.pivot.x <= 0f ? position.x : position.x - cardWidth;
            left = Mathf.Clamp(left, margin, Mathf.Max(margin, viewport.width - margin - cardWidth));
            position.x = card.pivot.x <= 0f ? left : left + cardWidth;

            card.anchoredPosition = position;
        }

        private void UpdatePopup()
        {
            if (popupNode == null || manager == null || manager.Training == null || treePopup == null)
            {
                return;
            }

            TrainingService training = manager.Training;
            bool owned = training.IsUnlocked(popupNode);
            bool deferred = popupNode.IsDeferred;
            bool gateMet = training.IsGateMet(popupNode);
            bool affordable = training.CanAffordNode(popupNode);
            bool showButton = !owned && !deferred;

            if (popupTitle != null)
            {
                popupTitle.SetText(OwnerLabel(popupColumn) + " \u00b7 " + FriendlyName(popupNode.Effect));
            }

            string body;

            if (owned)
            {
                body = EffectLine(popupNode);
            }
            else if (deferred)
            {
                body = "Coming soon.";
            }
            else if (!gateMet)
            {
                body = popupNode.Branch == TrainingBranch.Right
                    ? GateMessage(popupNode)
                    : LinearGateMessage(popupNode);
            }
            else if (!affordable)
            {
                body = ShortfallMessage(popupNode);
            }
            else
            {
                body = EffectLine(popupNode);
            }

            if (popupBody != null)
            {
                popupBody.SetText(body);
            }

            if (popupBuy != null)
            {
                popupBuy.gameObject.SetActive(showButton);
                popupBuy.SetInteractable(showButton && gateMet && affordable);

                TextMeshProUGUI label = popupBuy.GetComponentInChildren<TextMeshProUGUI>(true);

                if (label != null)
                {
                    label.SetText("Buy " + NumberFormatter.Format(popupNode.Cost));
                }
            }

            bool goldCost = popupNode.CostCurrency == CurrencyType.Gold;

            if (popupCoin != null)
            {
                popupCoin.gameObject.SetActive(showButton && goldCost);
            }

            if (popupStar != null)
            {
                popupStar.gameObject.SetActive(showButton && !goldCost);
            }

            // Short card when there is nothing to buy - no dead space where the button used to be.
            if (treePopup != null)
            {
                treePopup.GetComponent<RectTransform>().sizeDelta = new Vector2(560f, showButton ? 300f : 180f);

                if (popupTitle != null)
                {
                    popupTitle.rectTransform.anchorMin = new Vector2(0.05f, showButton ? 0.76f : 0.58f);
                    popupTitle.rectTransform.anchorMax = new Vector2(0.95f, showButton ? 0.97f : 0.94f);
                }

                if (popupBody != null)
                {
                    popupBody.rectTransform.anchorMin = new Vector2(0.05f, showButton ? 0.52f : 0.10f);
                    popupBody.rectTransform.anchorMax = new Vector2(0.95f, showButton ? 0.75f : 0.54f);
                }
            }
        }

        private void BuyPopup()
        {
            if (popupNode == null || manager == null || manager.Training == null)
            {
                return;
            }

            if (manager.Training.TryUnlock(popupNode))
            {
                RefreshTree();
                ClosePopup();
            }
            else
            {
                UpdatePopup();
            }
        }

        private void ClosePopup()
        {
            if (treePopup != null && treePopup.activeSelf)
            {
                treePopup.SetActive(false);
            }
        }

        // ------------------------------------------------------------------
        // Wording
        // ------------------------------------------------------------------
        private string OwnerLabel(int column)
        {
            HeroData hero = HeroForColumn(column);
            return hero != null ? hero.HeroName : "Party";
        }

        private static string IconLetter(TrainingEffect effect)
        {
            switch (effect)
            {
                case TrainingEffect.AttackFlat: return "A";
                case TrainingEffect.ArmorFlat: return "D";
                case TrainingEffect.HpFlat: return "H";
                case TrainingEffect.CampHealPercent: return "C";
                case TrainingEffect.UnlockFirstAbility: return "F";
                case TrainingEffect.BattleGoldPercent: return "$";
                case TrainingEffect.FinishGoldPercent: return "$";
                default: return "?";
            }
        }

        private static string FriendlyName(TrainingEffect effect)
        {
            switch (effect)
            {
                case TrainingEffect.AttackFlat: return "Attack";
                case TrainingEffect.ArmorFlat: return "Armor";
                case TrainingEffect.HpFlat: return "Health";
                case TrainingEffect.CampHealPercent: return "Camp healing";
                case TrainingEffect.BattleGoldPercent: return "Battle gold";
                case TrainingEffect.FinishGoldPercent: return "Finish gold";
                case TrainingEffect.UnlockFirstAbility: return "Active skill";
                case TrainingEffect.CampExperience: return "Camp XP";
                case TrainingEffect.LevelUpHealPercent: return "Level-up heal";
                case TrainingEffect.SurviveDeathShield: return "Survive once";
                default: return "Training";
            }
        }

        private static string EffectLine(TrainingNode node)
        {
            string amount = node.Amount.ToString("0.##");

            switch (node.Effect)
            {
                case TrainingEffect.AttackFlat: return "Attack +" + amount;
                case TrainingEffect.ArmorFlat: return "Armor +" + amount;
                case TrainingEffect.HpFlat: return "Max health +" + amount;
                case TrainingEffect.CampHealPercent: return "Camp healing +" + amount;
                case TrainingEffect.BattleGoldPercent: return "Battle gold +" + (node.Amount * 100d).ToString("0.##") + "%";
                case TrainingEffect.FinishGoldPercent: return "Finish gold +" + (node.Amount * 100d).ToString("0.##") + "%";
                case TrainingEffect.UnlockFirstAbility: return "Unlocks the first ability";
                default: return node.Description;
            }
        }

        /// <summary>Why the party node is shut, named after the hero who is holding it back.</summary>
        private string GateMessage(TrainingNode node)
        {
            int required = node.RequiresLeftNodes;

            if (manager.Training.TryGetLaggard(out string laggardId, out int lowest))
            {
                return "All three heroes need " + required + " training nodes - " + HeroName(laggardId) + " has " + lowest + ".";
            }

            return "All three heroes need " + required + " training nodes.";
        }

        /// <summary>A hero chain is linear: name the node directly below this one.</summary>
        private string LinearGateMessage(TrainingNode node)
        {
            IReadOnlyList<TrainingNode> nodes = manager.Training.Tree.Nodes;

            for (int i = 0; i < nodes.Count; i++)
            {
                TrainingNode other = nodes[i];

                if (other != null && other.Branch == TrainingBranch.Left &&
                    other.HeroID == node.HeroID && other.Order == node.Order - 1)
                {
                    return "Unlock " + other.Title + " first.";
                }
            }

            return "Unlock the node below first.";
        }

        /// <summary>Why the Buy is dead: what the node costs against what the purse holds.</summary>
        private string ShortfallMessage(TrainingNode node)
        {
            bool gold = node.CostCurrency == CurrencyType.Gold;
            double held = gold ? manager.Economy.Gold : manager.Economy.PrestigeTokens;
            string unit = gold ? "gold" : "tokens";

            return "Need " + NumberFormatter.Format(node.Cost) + " " + unit + " - you have " + NumberFormatter.Format(held) + ".";
        }

        // ------------------------------------------------------------------
        // Cost icons (drawn in code - no runtime sprite loading)
        // ------------------------------------------------------------------
        private static Sprite coinSprite;
        private static Sprite starSprite;
        private static Sprite arrowDownSprite;
        private static Sprite diamondSprite;
        private static Sprite diamondRimSprite;

        /// <summary>
        /// The diamond every icon sits on: four STRAIGHT edges (|u| + |v| = 1), filled, drawn once and cached.
        ///
        /// The sharp shape also sets the icon's ceiling - a square inside a diamond can be at most HALF the
        /// diamond's width, because its corner lands on the diagonal. The node and the icon are sized together so
        /// the picture always fits inside.
        /// </summary>
        private static Sprite DiamondSprite()
        {
            if (diamondSprite == null)
            {
                diamondSprite = BuildDiamond("UiDiamond", filled: true);
            }

            return diamondSprite;
        }

        /// <summary>The same diamond as an outline: the gold rim a purchased node wears.</summary>
        private static Sprite DiamondRimSprite()
        {
            if (diamondRimSprite == null)
            {
                diamondRimSprite = BuildDiamond("UiDiamondRim", filled: false);
            }

            return diamondRimSprite;
        }

        /// <summary>One cached texture for both shapes, so the rim always sits exactly on the fill's edge.</summary>
        private static Sprite BuildDiamond(string name, bool filled)
        {
            const int size = 128;
            float centre = (size - 1) * 0.5f;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = Mathf.Abs((x - centre) / centre);
                    float v = Mathf.Abs((y - centre) / centre);
                    float edge = 1f - (u + v);          // 1 at the centre, 0 on the edge

                    // One texel is 2/size in this scale; the factor keeps the feather one texel wide.
                    float alpha = Mathf.Clamp01(edge * (size * 0.5f));

                    if (!filled)
                    {
                        alpha -= Mathf.Clamp01((edge - RimThickness) * (size * 0.5f));
                    }

                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(alpha)));
                }
            }

            texture.Apply();
            Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f));
            sprite.name = name;
            return sprite;
        }

        private static Sprite CircleSprite()
        {
            if (coinSprite != null)
            {
                return coinSprite;
            }

            const int size = 64;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float radius = size * 0.5f;
            Color clear = Color.clear;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - radius;
                    float dy = y + 0.5f - radius;
                    float distance = Mathf.Sqrt(dx * dx + dy * dy);
                    texture.SetPixel(x, y, distance <= radius - 0.5f ? Color.white : clear);
                }
            }

            texture.Apply();
            coinSprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f));
            return coinSprite;
        }

        private static Sprite StarSprite()
        {
            if (starSprite != null)
            {
                return starSprite;
            }

            const int size = 64;
            float centre = size * 0.5f;
            Vector2[] points = new Vector2[10];

            for (int i = 0; i < points.Length; i++)
            {
                float angle = -Mathf.PI * 0.5f + i * Mathf.PI / 5f;
                float radius = i % 2 == 0 ? size * 0.48f : size * 0.20f;
                points[i] = new Vector2(centre + Mathf.Cos(angle) * radius, centre + Mathf.Sin(angle) * radius);
            }

            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color clear = Color.clear;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool inside = false;

                    for (int i = 0, j = points.Length - 1; i < points.Length; j = i++)
                    {
                        if (points[i].y > y != points[j].y > y &&
                            x < (points[j].x - points[i].x) * (y - points[i].y) / (points[j].y - points[i].y) + points[i].x)
                        {
                            inside = !inside;
                        }
                    }

                    texture.SetPixel(x, y, inside ? Color.white : clear);
                }
            }

            texture.Apply();
            starSprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f));
            return starSprite;
        }
        /// <summary>A drawn triangle (the font has no arrow glyph, so a text arrow renders as a box).</summary>
        /// <summary>The jump-to-bottom arrow, drawn once and cached (the font has no arrow glyph).</summary>
        private static Sprite ArrowSprite()
        {
            if (arrowDownSprite != null)
            {
                return arrowDownSprite;
            }

            const int size = 64;
            float baseY = size * 0.80f;
            float apexY = size * 0.16f;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color clear = Color.clear;

            for (int y = 0; y < size; y++)
            {
                float t = Mathf.InverseLerp(baseY, apexY, y);
                float half = Mathf.Lerp(size * 0.34f, 0f, t);

                for (int x = 0; x < size; x++)
                {
                    bool inside = t >= 0f && t <= 1f && half >= 0.75f && Mathf.Abs(x + 0.5f - size * 0.5f) <= half;
                    texture.SetPixel(x, y, inside ? Color.white : clear);
                }
            }

            texture.Apply();
            arrowDownSprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f));
            arrowDownSprite.name = "UiArrowDown";
            return arrowDownSprite;
        }

        /// <summary>A square icon button (no label): used for the jump-to-bottom arrow.</summary>
        private static GameObject IconBtn(Transform parent, string name, Vector2 aMin, Vector2 aMax, Sprite icon,
            UnityEngine.Events.UnityAction onClick)
        {
            Image bg = Panel(parent, name, aMin, aMax, UiTheme.RowLight, UiRuntime.PlateSprite);
            Button button = bg.gameObject.AddComponent<Button>();
            button.targetGraphic = bg;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(onClick);

            Coffee.UIEffects.UIEffect btnEffect = bg.gameObject.AddComponent<Coffee.UIEffects.UIEffect>();
            UiPlateButton btnPlate = bg.gameObject.AddComponent<UiPlateButton>();
            btnPlate.Bind(bg.rectTransform, bg, null, btnEffect, button, UiTheme.RowLight, UiTheme.RowLight);

            GameObject iconGO = new GameObject("Arrow", typeof(RectTransform), typeof(Image));
            RectTransform rt = iconGO.GetComponent<RectTransform>();
            rt.SetParent(bg.transform, false);
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(52f, 52f);

            Image image = iconGO.GetComponent<Image>();
            image.sprite = icon;
            image.color = UiTheme.Text;
            image.raycastTarget = false;

            return bg.gameObject;
        }

        /// <summary>Thin gold bar with blue text, centred in the gap between two levels and drawn in front.</summary>
        private void CreateLevelBar(Transform parent, float centerY, int levelNumber)
        {
            GameObject barGO = new GameObject("LevelBar", typeof(RectTransform), typeof(Image));
            RectTransform br = barGO.GetComponent<RectTransform>();
            br.SetParent(parent, false);
            br.anchorMin = new Vector2(0f, 1f);
            br.anchorMax = new Vector2(1f, 1f);
            br.pivot = new Vector2(0.5f, 0.5f);
            br.sizeDelta = new Vector2(-24f, 56f);
            br.anchoredPosition = new Vector2(0f, -centerY);

            Image bar = barGO.GetComponent<Image>();
            bar.color = UiTheme.Gold;
            bar.raycastTarget = false;

            TextMeshProUGUI label = Text(barGO.transform, "Label", Vector2.zero, Vector2.one,
                "LEVEL " + levelNumber, UiType.Role.Small, UiTheme.InkOnGold);
            label.raycastTarget = false;
        }

        /// <summary>The jump-to-bottom button appears only after the player scrolls away from the end.</summary>
        private void RefreshScrollButton()
        {
            if (scrollDownButton == null || treeContent == null)
            {
                return;
            }

            float viewH = treeScroll != null && treeScroll.viewport != null ? treeScroll.viewport.rect.height : 0f;
            float limit = Mathf.Max(0f, treeContentHeight - viewH);
            float remaining = limit - treeContent.anchoredPosition.y;

            scrollDownButton.SetActive(remaining > ScrollButtonThreshold);
        }

    }
}
