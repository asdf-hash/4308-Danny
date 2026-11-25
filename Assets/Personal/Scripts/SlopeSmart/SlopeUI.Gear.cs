using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SlopeSmart
{
    /// <summary>"Gear Up!" wardrobe screen: drag items from the wardrobe onto the skier.</summary>
    public partial class SlopeUI
    {
        public Action<int> OnGearDrop;
        public Action OnGearDone;
        /// <summary>World-wardrobe mode: tells the room a card started (true) or stopped (false) being dragged.</summary>
        public Action<int, bool> OnDragState;
        /// <summary>World-wardrobe mode: is this screen point over the skier? (replaces the 2D drop zone)</summary>
        public Func<Vector2, bool> DropTest;
        bool worldMode;
        /// <summary>Screen position where the last dragged item was released.</summary>
        public Vector2 LastDropScreen { get; private set; }

        class TileView
        {
            public RectTransform rt;
            public Image bg;
            public Text label;
            public Image art;
            public GearTile drag;
            public float flash;
            public bool rejected, worn;
        }

        static readonly Color TileBase = new Color(1f, 1f, 1f, 0.12f);   // soft glow behind each item
        static readonly Color TileDrag = new Color(1f, 1f, 1f, 0.40f);
        static readonly Color TileBad = new Color(1f, 0.25f, 0.3f, 0.45f);

        // ── wardrobe design (canvas units, top-left origin, y down) ──
        const float WardW = 600f, WardH = 1020f;
        static readonly float[] ColX = { 91.5f, 230.5f, 369.5f, 508.5f };
        // per row: icon centre y, icon size, name-tag y
        static readonly float[] RowIconY = { -150f, -420f, -620f, -830f };
        static readonly float[] RowIcon = { 118f, 140f, 118f, 118f };
        static readonly float[] RowTagY = { -240f, -505f, -705f, -915f };

        /// <summary>Which wardrobe row an item lives on: 0 hats/eyewear shelf, 1 hanging rail, 2 hands/neck/feet shelf, 3 bottom (boots, skis...).</summary>
        static int RowOf(GearItem it)
        {
            switch (it.label)
            {
                case "Helmet": case "Goggles": case "Wool Hat": case "Sunglasses": return 0;
                case "Jacket": case "Snow Pants": case "Jeans": case "Scarf": return 1;
                case "Ski Gloves": case "Knit Mittens": case "Neck Warmer": case "Ski Socks": return 2;
                default: return 3;
            }
        }

        GameObject dressRoot;
        RectTransform dropZone, ghost;
        Image dropGlow;
        Text wornText, gearToastText, doneLabel;
        Image gearToastBg;
        float gearToastTimer;
        TileView[] tiles;
        readonly List<GameObject> chips = new List<GameObject>();
        readonly List<int> chipItems = new List<int>();   // item index for each chip, in order
        /// <summary>A worn item was dragged back onto the wardrobe (take it off).</summary>
        public Action<int> OnGearReturn;
        /// <summary>World mode: is this screen point over the room's wardrobe? (2D mode uses the wardrobe panel)</summary>
        public Func<Vector2, bool> ReturnTest;
        bool dragging;
        RectTransform wardrobeCard, doneRt;

        /// <summary>Screen x (0..1) where the skier should stand: centre of the free area left of the wardrobe.</summary>
        public float DressSkierFrac { get; private set; } = 0.28f;

        // ───────────── icons ─────────────

        /// <summary>Builds an icon from its shapes. 'size' is the on-screen square size in canvas units.</summary>
        RectTransform BuildIcon(Transform parent, GearItem item, float size, Vector2 pos, Vector2 anchor)
        {
            var root = Anchored(parent, "Icon", anchor, new Vector2(0.5f, 0.5f), pos, new Vector2(100, 100));
            root.localScale = Vector3.one * (size / 100f);
            if (item.icon != null)
            {
                var art = Stretch(root, "Art", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                var im = Img(art, item.icon, item.tint);
                if (item.shade != null) im.material = item.shade;
                im.preserveAspect = true;
                return root;
            }
            foreach (var s in item.shapes)
            {
                var rt = Anchored(root, "S", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(s.x, s.y), new Vector2(s.w, s.h));
                rt.localRotation = Quaternion.Euler(0, 0, s.rot);
                Img(rt, s.circle ? SlopeSprites.Circle : SlopeSprites.Round, s.color, !s.circle);
            }
            return root;
        }

        // ───────────── construction ─────────────

        void BuildGear()
        {
            dressRoot = Stretch(safe, "GearUp", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).gameObject;
            var root = (RectTransform)dressRoot.transform;

            // area where a dropped item counts as "put on the skier"
            dropZone = Stretch(root, "DropZone", new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 200), new Vector2(500, -260));
            dropGlow = Img(dropZone, SlopeSprites.Round, new Color(1, 1, 1, 0f), true);

            var title = Anchored(root, "Title", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -24), new Vector2(760, 110));
            Txt(title, "Gear Up!", 100, Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, true, Blue);
            Txt(root, "Drag the right gear onto me!", 40, Ink, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                new Vector2(-440, -190), new Vector2(440, -130), true, Color.white);

            var pill = Anchored(root, "WornPill", new Vector2(1, 1), new Vector2(1, 1), new Vector2(-30, -30), new Vector2(250, 80));
            Img(pill, SlopeSprites.Round, new Color(1, 1, 1, 0.85f), true);
            wornText = FillText(pill, "Worn: 0", 42, Ink, TextAnchor.MiddleCenter);

            var toast = Anchored(root, "GearToast", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -215), new Vector2(940, 120));
            gearToastBg = Img(toast, SlopeSprites.Round, Green, true);
            gearToastText = FillText(toast, "", 44, Color.white, TextAnchor.MiddleCenter);
            gearToastText.rectTransform.offsetMin = new Vector2(24, 8);
            gearToastText.rectTransform.offsetMax = new Vector2(-24, -8);
            toast.gameObject.SetActive(false);

            // wardrobe (open, wooden): categorised rows on shelves and a hanging rail
            var card = Anchored(root, "Wardrobe", new Vector2(1, 0), new Vector2(1, 0), new Vector2(-20, 190), new Vector2(WardW, WardH));
            wardrobeCard = card;
            BuildWardrobeBody(card);

            int n = GearItems.All.Length;
            tiles = new TileView[n];
            for (int i = 0; i < n; i++)
            {
                var item = GearItems.All[i];
                int row = RowOf(item);
                float size = RowIcon[row];
                var rt = Anchored(card, "Item_" + item.label, new Vector2(0, 1), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size + 14f, size + 14f));
                var bg = Img(rt, SlopeSprites.Circle, TileBase, false, true);
                var iconRt = BuildIcon(rt, item, size, Vector2.zero, new Vector2(0.5f, 0.5f));
                // name tag hangs below the item, clear of the icon
                var tag = Anchored(rt, "Tag", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, RowTagY[row] - RowIconY[row]), new Vector2(128, 36));
                Img(tag, SlopeSprites.Round, new Color32(0xf6, 0xea, 0xd2, 255), true);
                var label = FillText(tag, item.label, 24, Ink, TextAnchor.MiddleCenter);
                label.resizeTextMinSize = 14;
                label.rectTransform.offsetMin = new Vector2(6, 2);
                label.rectTransform.offsetMax = new Vector2(-6, -2);
                var gt = rt.gameObject.AddComponent<GearTile>();
                gt.index = i;
                gt.Begin = BeginTileDrag;
                gt.Drag = DragTile;
                gt.End = EndTileDrag;
                tiles[i] = new TileView { rt = rt, bg = bg, label = label, drag = gt, art = iconRt.Find("Art")?.GetComponent<Image>() };
            }

            var done = Button(root, "Done", "DONE", Green, new Vector2(1, 0), new Vector2(1, 0),
                new Vector2(-20, 40), new Vector2(520, 124), () => OnGearDone?.Invoke());
            doneRt = (RectTransform)done.transform;
            doneLabel = done.GetComponentInChildren<Text>();
        }

        void BuildWardrobeBody(RectTransform card)
        {
            Color frame = new Color32(0x5b, 0x3a, 0x22, 255);
            Color crown = new Color32(0x70, 0x47, 0x2a, 255);
            Color back = new Color32(0xc9, 0x9a, 0x66, 255);
            Color board = new Color32(0xb4, 0x84, 0x52, 255);
            Color plank = new Color32(0x8b, 0x5a, 0x2b, 255);
            Color plankTop = new Color32(0xa8, 0x72, 0x3e, 255);
            Color metal = new Color32(0xb8, 0xbe, 0xc8, 255);

            RectTransform Box(string name, float x, float y, float w, float h, Color c, bool round = false)
            {
                var r = Anchored(card, name, new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, y), new Vector2(w, h));
                Img(r, round ? SlopeSprites.Round : null, c, round);
                return r;
            }

            Box("Frame", 0, 0, WardW, WardH - 30f, frame, true);
            Box("Back", 22, -70, WardW - 44, 890, back);
            for (int i = 1; i < 4; i++) Box("Board", 22 + i * 139f - 1f, -70, 3, 890, board);           // back panel boards
            Box("Crown", -10, 8, WardW + 20, 72, crown, true);
            var plaque = Box("Plaque", WardW * 0.5f - 130f, -14, 260, 44, plank, true);
            FillText(plaque, "WARDROBE", 28, new Color32(0xf6, 0xea, 0xd2, 255), TextAnchor.MiddleCenter);

            // shelves under rows 0, 1 (rail row) and 2
            foreach (float y in new[] { -272f, -530f, -732f })
            {
                Box("Shelf", 22, y, WardW - 44, 18, plank);
                Box("ShelfEdge", 22, y, WardW - 44, 5, plankTop);
            }

            // hanging rail with a hanger above each column
            Box("RailBracketL", 30, -294, 14, 26, metal, true);
            Box("RailBracketR", WardW - 44, -294, 14, 26, metal, true);
            Box("Rail", 36, -304, WardW - 72, 9, metal, true);
            foreach (float cx in ColX)
            {
                Box("Hook", cx - 2, -296, 4, 22, metal);
                var l = Box("HangerL", cx - 2, -320, 56, 5, metal);
                l.pivot = new Vector2(1f, 0.5f); l.anchoredPosition = new Vector2(cx, -320); l.localRotation = Quaternion.Euler(0, 0, -28f);
                var r = Box("HangerR", cx + 2, -320, 56, 5, metal);
                r.pivot = new Vector2(0f, 0.5f); r.anchoredPosition = new Vector2(cx, -320); r.localRotation = Quaternion.Euler(0, 0, 28f);
            }

            // plinth and feet
            Box("Plinth", 10, -960, WardW - 20, 34, crown, true);
            Box("FootL", 40, -990, 50, 24, frame, true);
            Box("FootR", WardW - 90, -990, 50, 24, frame, true);
        }

        // ───────────── dragging ─────────────

        void BeginTileDrag(int idx, PointerEventData e)
        {
            dragging = true;
            var go = new GameObject("DragGhost", typeof(RectTransform));
            ghost = (RectTransform)go.transform;
            ghost.SetParent(safe, false);
            ghost.SetAsLastSibling();
            ghost.sizeDelta = new Vector2(100, 100);
            ghost.pivot = new Vector2(0.5f, 0.5f);
            var item = GearItems.All[idx];
            var icon = BuildIcon(ghost, item, 170f, Vector2.zero, new Vector2(0.5f, 0.5f));
            icon.anchorMin = icon.anchorMax = new Vector2(0.5f, 0.5f);
            MoveGhost(e);
            tiles[idx].bg.color = TileDrag;
        }

        void DragTile(int idx, PointerEventData e) => MoveGhost(e);

        // drag entry points for gear cards standing in the 3D room
        public void WorldBeginDrag(int idx, PointerEventData e) { BeginTileDrag(idx, e); OnDragState?.Invoke(idx, true); }
        public void WorldDrag(int idx, PointerEventData e) => DragTile(idx, e);
        public void WorldEndDrag(int idx, PointerEventData e) => EndTileDrag(idx, e);

        void MoveGhost(PointerEventData e)
        {
            if (ghost == null) return;
            // mouse: item sits right under the cursor; touch (pointerId >= 0): lift a little so the finger doesn't hide it
            float lift = e.pointerId >= 0 ? 60f : 0f;
            ghost.position = e.position + new Vector2(0, lift * (canvas != null ? canvas.scaleFactor : 1f));
        }

        void EndTileDrag(int idx, PointerEventData e)
        {
            bool inside = false;
            LastDropScreen = ghost != null ? (Vector2)ghost.position : e.position;
            if (ghost != null)
                inside = DropTest != null
                    ? DropTest((Vector2)ghost.position)
                    : RectTransformUtility.RectangleContainsScreenPoint(dropZone, (Vector2)ghost.position, null);
            if (ghost != null) UnityEngine.Object.Destroy(ghost.gameObject);
            ghost = null;
            dragging = false;
            if (!tiles[idx].worn && !tiles[idx].rejected) tiles[idx].bg.color = TileBase;
            OnDragState?.Invoke(idx, false);
            if (inside) OnGearDrop?.Invoke(idx);
        }

        // ───────────── public API (gear) ─────────────

        public void ShowDress(int[] order, bool worldWardrobe = false)
        {
            HideAll();
            dressRoot.SetActive(true);
            worldMode = worldWardrobe;
            wardrobeCard.gameObject.SetActive(!worldMode);
            dropZone.gameObject.SetActive(!worldMode);
            foreach (var c in chips) UnityEngine.Object.Destroy(c);
            chips.Clear();
            chipItems.Clear();
            dragging = false;
            if (ghost != null) UnityEngine.Object.Destroy(ghost.gameObject);
            ghost = null;

            // Wardrobe sits on the right, scaled to fit; the skier gets the space to its left.
            Canvas.ForceUpdateCanvases();
            float sf = canvas != null && canvas.scaleFactor > 0 ? canvas.scaleFactor : 1f;
            float cw = Screen.safeArea.width / sf, ch = Screen.safeArea.height / sf;
            float scale = Mathf.Min(1f, (ch - 190f - 240f) / WardH, cw * 0.62f / WardW);
            wardrobeCard.localScale = Vector3.one * scale;
            float wardW = WardW * scale;
            doneRt.sizeDelta = new Vector2(Mathf.Clamp(wardW, 360f, 520f), 124);
            float freeW = Mathf.Max(260f, cw - wardW - 40f);
            dropZone.offsetMax = new Vector2(freeW, dropZone.offsetMax.y);
            DressSkierFrac = Mathf.Clamp(freeW * 0.6f / cw, 0.18f, 0.42f);

            // items go to their category row; 'order' shuffles them within the row
            var used = new int[4];
            foreach (int idx in order)
            {
                var tv = tiles[idx];
                var it = GearItems.All[idx];
                int row = RowOf(it);
                int col = Mathf.Min(used[row]++, ColX.Length - 1);
                tv.rt.anchoredPosition = new Vector2(ColX[col], RowIconY[row]);
                tv.rt.gameObject.SetActive(true);
                tv.bg.color = TileBase;
                tv.label.color = Ink;
                if (tv.art != null) tv.art.color = it.tint;
                tv.drag.locked = false;
                tv.rejected = tv.worn = false;
                tv.flash = 0;
            }
            SetWornCount(0);
            SetDoneLabel("DONE");
            gearToastBg.gameObject.SetActive(false);
            gearToastTimer = 0;
        }

        public void MarkWorn(int idx)
        {
            var tv = tiles[idx];
            tv.worn = true;
            tv.drag.locked = true;
            tv.rt.gameObject.SetActive(false);

            // chip for the worn item; drag it back onto the wardrobe to take the item off
            var chip = Anchored(dressRoot.transform, "Chip", Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, worldMode ? new Vector2(86, 86) : new Vector2(92, 92));
            Img(chip, SlopeSprites.Circle, new Color(1, 1, 1, 0.92f), false, true);
            BuildIcon(chip, GearItems.All[idx], 64f, Vector2.zero, new Vector2(0.5f, 0.5f));
            var gt = chip.gameObject.AddComponent<GearTile>();
            gt.index = idx;
            gt.Begin = ChipBeginDrag;
            gt.Drag = DragTile;
            gt.End = ChipEndDrag;
            chips.Add(chip.gameObject);
            chipItems.Add(idx);
            LayoutChips();
        }

        void LayoutChips()
        {
            for (int n = 0; n < chips.Count; n++)
            {
                var rt = (RectTransform)chips[n].transform;
                if (worldMode)
                {
                    // a row along the bottom-left (the room fills the rest of the screen)
                    rt.anchorMin = rt.anchorMax = new Vector2(0f, 0f);
                    rt.anchoredPosition = new Vector2(66 + n * 96, 66);
                }
                else
                {
                    // 2-column strip along the left edge, beside the skier
                    rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
                    rt.anchoredPosition = new Vector2(58 + (n % 2) * 100, -330 - (n / 2) * 104);
                }
            }
        }

        int dragChip = -1;

        void ChipBeginDrag(int idx, PointerEventData e)
        {
            dragging = true;
            dragChip = chipItems.IndexOf(idx);
            if (dragChip >= 0) chips[dragChip].SetActive(false);
            var go = new GameObject("DragGhost", typeof(RectTransform));
            ghost = (RectTransform)go.transform;
            ghost.SetParent(safe, false);
            ghost.SetAsLastSibling();
            ghost.sizeDelta = new Vector2(100, 100);
            var icon = BuildIcon(ghost, GearItems.All[idx], 170f, Vector2.zero, new Vector2(0.5f, 0.5f));
            icon.anchorMin = icon.anchorMax = new Vector2(0.5f, 0.5f);
            MoveGhost(e);
        }

        void ChipEndDrag(int idx, PointerEventData e)
        {
            Vector2 at = ghost != null ? (Vector2)ghost.position : e.position;
            if (ghost != null) UnityEngine.Object.Destroy(ghost.gameObject);
            ghost = null;
            dragging = false;
            bool back = ReturnTest != null
                ? ReturnTest(at)
                : (wardrobeCard.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(wardrobeCard, at, null));
            int k = chipItems.IndexOf(idx);
            if (back) OnGearReturn?.Invoke(idx);
            else if (k >= 0) chips[k].SetActive(true);   // dropped elsewhere: stays on
            dragChip = -1;
        }

        /// <summary>Item came off the skier: remove its chip and put it back in the wardrobe panel.</summary>
        public void UnmarkWorn(int idx)
        {
            int k = chipItems.IndexOf(idx);
            if (k >= 0)
            {
                UnityEngine.Object.Destroy(chips[k]);
                chips.RemoveAt(k);
                chipItems.RemoveAt(k);
                LayoutChips();
            }
            var tv = tiles[idx];
            tv.worn = false;
            tv.drag.locked = false;
            tv.bg.color = TileBase;
            tv.rt.gameObject.SetActive(true);
        }

        public void MarkRejected(int idx)
        {
            var tv = tiles[idx];
            tv.rejected = true;
            tv.drag.locked = true;
            tv.flash = 0.7f;
            tv.bg.color = TileBad;
            tv.label.color = new Color(0.65f, 0.15f, 0.2f, 1f);
        }

        public void SetWornCount(int n) { wornText.text = "Worn: " + n; }
        public void SetDoneLabel(string s) { doneLabel.text = s; }

        public void GearToast(string msg, bool good, float seconds = 2.6f)
        {
            gearToastText.text = msg;
            gearToastBg.color = good ? Green : Red;
            gearToastBg.gameObject.SetActive(true);
            gearToastTimer = seconds;
        }

        void TickGear(float dt)
        {
            if (!dressRoot.activeSelf) return;
            var g = dropGlow.color;
            g.a = Mathf.MoveTowards(g.a, dragging ? 0.28f : 0f, dt * 2f);
            dropGlow.color = g;

            if (gearToastTimer > 0)
            {
                gearToastTimer -= dt;
                if (gearToastTimer <= 0) gearToastBg.gameObject.SetActive(false);
            }
            foreach (var tv in tiles)
            {
                if (tv.flash > 0)
                {
                    tv.flash -= dt;
                    float s = Mathf.Sin(tv.flash * 50f) * 8f * Mathf.Clamp01(tv.flash / 0.7f);
                    tv.rt.localRotation = Quaternion.Euler(0, 0, s);
                    if (tv.flash <= 0) tv.rt.localRotation = Quaternion.identity;
                }
            }
        }
    }
}
