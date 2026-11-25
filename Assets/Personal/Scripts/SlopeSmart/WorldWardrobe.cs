using System.Collections.Generic;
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
        readonly Font font;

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

            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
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
            var tag = new GameObject("Tag", typeof(TextMesh));
            tag.transform.SetParent(go.transform, false);
            tag.transform.localPosition = new Vector3(0, -0.56f, -0.01f);
            var tm = tag.GetComponent<TextMesh>();
            tm.font = font;
            tm.text = item.label;
            tm.fontSize = 64;
            tm.characterSize = 0.018f;
            tm.anchor = TextAnchor.UpperCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontStyle = FontStyle.Bold;
            tm.color = new Color(1f, 0.96f, 0.88f);
            tag.GetComponent<MeshRenderer>().sharedMaterial = font.material;

            var tile = go.AddComponent<GearTile>();
            tile.index = idx;
            tile.Begin = ui.WorldBeginDrag;
            tile.Drag = ui.WorldDrag;
            tile.End = ui.WorldEndDrag;

            return new Card { go = go, sr = sr, tile = tile };
        }

        /// <summary>Put every item on its category's slots; 'order' shuffles items within a row.</summary>
        public void Show(int[] order)
        {
            var used = new int[4];
            foreach (int idx in order)
            {
                var c = cards[idx];
                var it = GearItems.All[idx];
                int row = GearItems.RowOf(it);
                var list = rows[row];
                c.go.SetActive(list.Count > 0);
                if (list.Count == 0) continue;
                var slot = list[Mathf.Min(used[row]++, list.Count - 1)];
                float h = slot.hang ? HangHeight : StandHeight;
                c.go.transform.localScale = Vector3.one * h;
                // stand on the shelf / hang below the hook
                c.home = slot.t.position + Vector3.up * (slot.hang ? -h * 0.5f : h * 0.5f + 0.01f);
                c.go.transform.position = c.home;
                c.baseColor = it.tint;
                c.sr.color = it.tint;
                c.rejected = c.hidden = false;
                c.flash = 0;
                c.tile.locked = false;
                SetVisible(c, true);
            }
        }

        static void SetVisible(Card c, bool on)
        {
            foreach (var r in c.go.GetComponentsInChildren<Renderer>()) r.enabled = on;
            c.go.GetComponent<Collider>().enabled = on && !c.rejected;
        }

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

        /// <summary>Item taken off the skier: back on its shelf/hook.</summary>
        public void Unworn(int idx)
        {
            var c = cards[idx];
            c.hidden = false;
            c.tile.locked = false;
            c.go.transform.position = c.home;
            SetVisible(c, true);
        }

        /// <summary>Is the screen point over the furniture holding the gear (slots plus a margin)?</summary>
        public bool ContainsScreenPoint(Camera cam, Vector2 screen)
        {
            if (!Valid || cam == null) return false;
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
            foreach (var row in rows)
            foreach (var s in row)
            foreach (var o in new[] { new Vector3(-0.35f, -0.35f, 0), new Vector3(0.35f, 0.55f, 0), new Vector3(0, -0.6f, 0), new Vector3(0, 0.6f, 0) })
            {
                var sp = cam.WorldToScreenPoint(s.t.position + cam.transform.right * o.x + Vector3.up * o.y);
                if (sp.z < 0) continue;
                min = Vector2.Min(min, sp); max = Vector2.Max(max, sp);
            }
            return min.x <= max.x && screen.x >= min.x && screen.x <= max.x && screen.y >= min.y && screen.y <= max.y;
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
