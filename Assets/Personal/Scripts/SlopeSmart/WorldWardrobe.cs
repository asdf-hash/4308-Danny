using TMPro;
using System.Collections.Generic;
using SkiSafe;
using UnityEngine;

namespace SlopeSmart
{
    /// <summary>
    /// Gear shown on real furniture in the room (wardrobe hooks + shelving), instead of the 2D wardrobe panel.
    /// Each item is a camera-facing card (its icon) standing on a shelf or hanging from a hook, at slot
    /// transforms placed by the Gear Up scene builder. Cards are dragged with the normal EventSystem
    /// (PhysicsRaycaster on the camera + a GearTile on every card).
    ///
    /// Slot naming (children of the slots root): "R{row}S{index} Stand" or "R{row}S{index} Hang", where row is
    /// GearItems.RowOf: 0 hats/eyewear, 1 hanging clothes, 2 hands/neck/feet, 3 boots, warmers, skis, poles.
    /// </summary>
    public class WorldWardrobe
    {
        class Slot { public Transform t; public bool hang; }

        class Card
        {
            public GameObject go;
            public SpriteRenderer sr;
            public GearTile tile;
            public Vector3 home;
            public Color baseColor;
            public bool rejected, hidden;
            public float flash;
            public float fly;          // 1 -> 0 while flying back to its spot
            public Vector3 flyFrom;
        }

        const float StandHeight = 0.34f, HangHeight = 0.5f;

        readonly List<Slot>[] rows = { new List<Slot>(), new List<Slot>(), new List<Slot>(), new List<Slot>() };
        readonly Card[] cards;
        readonly Transform root;

        public bool Valid { get; }

        public WorldWardrobe(Transform slotsRoot, SlopeUI ui)
        {
            if (slotsRoot == null) return;
            var all = new List<Transform>();
            foreach (Transform t in slotsRoot) all.Add(t);
            all.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            foreach (var t in all)
            {
                if (t.name.Length < 2 || t.name[0] != 'R') continue;
                int row = t.name[1] - '0';
                if (row < 0 || row > 3) continue;
                rows[row].Add(new Slot { t = t, hang = t.name.EndsWith("Hang") });
            }

            root = new GameObject("Gear Cards").transform;
            cards = new Card[GearItems.All.Length];
            for (int i = 0; i < cards.Length; i++) cards[i] = MakeCard(i, ui);
            Valid = true;
        }

        Card MakeCard(int idx, SlopeUI ui)
        {
            var item = GearItems.All[idx];
            var go = new GameObject("Card " + item.label);
            go.transform.SetParent(root, false);

            var art = new GameObject("Art", typeof(SpriteRenderer));
            art.transform.SetParent(go.transform, false);
            var sr = art.GetComponent<SpriteRenderer>();
            sr.sprite = item.icon != null ? item.icon : SlopeSprites.Round;
            if (item.worldShade != null) sr.sharedMaterial = item.worldShade;

            // size the art to a 1 x 1 unit box; the card's own scale sets the real height
            var b = sr.sprite.bounds.size;
            float s = 1f / Mathf.Max(0.001f, Mathf.Max(b.x, b.y));
            art.transform.localScale = new Vector3(s, s, 1f);

            var col = go.AddComponent<BoxCollider>();
            col.size = new Vector3(1f, 1f, 0.15f);

            // small name tag under the item
            // TextMesh Pro (Chinese via the CJK fallback); large enough to read on a phone
            var tm = SkiSafe.UiText.World(go.transform, item.Name, 0.125f, new Color(1f, 0.96f, 0.88f), new Vector2(0.5f, 1f));
            tm.gameObject.name = "Tag";
            // on the front edge of the shelf board: TMP respects depth (the old TextMesh drew through the board)
            tm.transform.localPosition = new Vector3(0, -0.52f, -1.3f);

            var tile = go.AddComponent<GearTile>();
            tile.index = idx;
            tile.Begin = ui.WorldBeginDrag;
            tile.Click = i => SkiSafe.Speech.ReadTapped(GearItems.All[i].Name);   // Read aloud = Everything
            tile.Drag = ui.WorldDrag;
            tile.End = ui.WorldEndDrag;

            return new Card { go = go, sr = sr, tile = tile };
        }

        /// <summary>Put every item on its category's slots; 'order' shuffles items within a row.</summary>
        public void Show(int[] order)
        {
            foreach (var c in cards) c.go.SetActive(false);   // items not in 'order' stay off the racks (Little tier pairs)
            var used = new int[4];
            var at = new Slot[cards.Length];
            foreach (int idx in order)
            {
                var c = cards[idx];
                var it = GearItems.All[idx];
                int row = GearItems.RowOf(it);
                var list = rows[row];
                c.go.SetActive(list.Count > 0);
                if (list.Count == 0) continue;
                at[idx] = list[Mathf.Min(used[row]++, list.Count - 1)];
                c.go.transform.localScale = Vector3.one * (at[idx].hang ? HangHeight : StandHeight);
            }
            PutBeside(at, "Neck Warmer", "Scarf");
            foreach (int idx in order)
            {
                var c = cards[idx];
                var it = GearItems.All[idx];
                var slot = at[idx];
                if (slot == null) continue;
                float h = slot.hang ? HangHeight : StandHeight;
                // stand on the shelf / hang below the hook
                c.home = slot.t.position + Vector3.up * (slot.hang ? -h * 0.5f : h * 0.5f + 0.01f);
                c.go.transform.position = c.home;
                var tag = c.go.transform.Find("Tag");
                if (tag != null) tag.GetComponent<TMP_Text>().text = it.Name;   // language may have changed
                c.baseColor = it.tint;
                c.sr.color = it.tint;
                c.rejected = c.hidden = false;
                c.flash = 0;
                c.tile.locked = false;
                SetVisible(c, true);
            }
        }

        /// <summary>Moves <paramref name="item"/> to the slot next to <paramref name="other"/> on the same shelf; whatever stood there takes the old slot.</summary>
        void PutBeside(Slot[] at, string item, string other)
        {
            int a = System.Array.FindIndex(GearItems.All, g => g.label == item), b = System.Array.FindIndex(GearItems.All, g => g.label == other);
            if (a < 0 || b < 0 || at[a] == null || at[b] == null) return;
            var row = rows[GearItems.RowOf(GearItems.All[b])];
            int k = row.IndexOf(at[b]) ^ 1;   // slots come in pairs per shelf: 0|1, 2|3
            if (k >= row.Count) return;
            var target = row[k];
            int there = System.Array.IndexOf(at, target);
            if (there >= 0) at[there] = at[a];
            at[a] = target;
        }

        static void SetVisible(Card c, bool on)
        {
            foreach (var r in c.go.GetComponentsInChildren<Renderer>()) r.enabled = on;
            c.go.GetComponent<Collider>().enabled = on && !c.rejected;
        }

        /// <summary>Language changed: re-read every card's name tag.</summary>
        public void RefreshLabels()
        {
            if (!Valid) return;
            for (int i = 0; i < cards.Length; i++)
            {
                var tag = cards[i].go.transform.Find("Tag");
                if (tag != null) tag.GetComponent<TMP_Text>().text = GearItems.All[i].Name;
            }
        }

        /// <summary>The card of an item (for the instructor to point at), or null when it is not on a rack.</summary>
        public Transform CardOf(int idx) => Valid && cards[idx].go.activeSelf && !cards[idx].hidden ? cards[idx].go.transform : null;

        public void SetDragging(int idx, bool dragging)
        {
            var c = cards[idx];
            if (c.hidden) return;
            SetVisible(c, !dragging);
        }

        /// <summary>Released somewhere off the skier: the card flies from the release point back to its spot.</summary>
        public void FlyBack(int idx, Vector2 screen, Camera cam)
        {
            var c = cards[idx];
            if (c.hidden || cam == null) return;
            var ray = cam.ScreenPointToRay(screen);
            c.flyFrom = ray.GetPoint(Vector3.Distance(cam.transform.position, c.home));
            c.go.transform.position = c.flyFrom;
            c.fly = 1f;
        }

        public void MarkWorn(int idx)
        {
            var c = cards[idx];
            c.fly = 0f;
            c.hidden = true;
            c.tile.locked = true;
            SetVisible(c, false);
        }

        public void MarkRejected(int idx)
        {
            var c = cards[idx];
            c.rejected = true;
            c.tile.locked = true;
            c.flash = 0.7f;
            SetVisible(c, true);
            c.sr.color = Color.Lerp(c.baseColor, new Color(1f, 0.25f, 0.3f), 0.55f) * new Color(1, 1, 1, 0.75f);
        }

        public void Hide()
        {
            if (root != null) root.gameObject.SetActive(false);
        }

        public void Activate()
        {
            if (root != null) root.gameObject.SetActive(true);
        }

        /// <summary>Cards turn to face the camera (yaw only) and shake after a wrong drop.</summary>
        public void Tick(float dt, Camera cam)
        {
            if (!Valid || cam == null || !root.gameObject.activeSelf) return;
            Vector3 cp = cam.transform.position;
            foreach (var c in cards)
            {
                if (!c.go.activeSelf) continue;
                Vector3 d = c.home - cp; d.y = 0;
                float yaw = d.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(d).eulerAngles.y : 0f;
                float wobble = 0f;
                if (c.flash > 0)
                {
                    c.flash -= dt;
                    wobble = Mathf.Sin(c.flash * 50f) * 10f * Mathf.Clamp01(c.flash / 0.7f);
                }
                c.go.transform.rotation = Quaternion.Euler(0, yaw, wobble);
                if (c.fly > 0f)
                {
                    c.fly = Mathf.Max(0f, c.fly - dt / 0.35f);
                    float e = 1f - c.fly; e = e * e * (3f - 2f * e);
                    c.go.transform.position = Vector3.Lerp(c.flyFrom, c.home, e) + Vector3.up * Mathf.Sin(e * Mathf.PI) * 0.2f;
                }
            }
        }
    }
}
