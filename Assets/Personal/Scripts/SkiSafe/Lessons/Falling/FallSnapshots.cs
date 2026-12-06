using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Renders the picture tiles of lesson 2 once, when the lesson loads: a hidden copy of the kid (skier_1, no
    /// poles, <see cref="SkierPoseRig"/>) stands on an empty part of the practice slope (far right, out of the
    /// lesson camera's view), is posed per <see cref="FallShot"/>, and an extra camera renders it into a small
    /// RenderTexture, read back into a sprite (one per tile id). One option per frame; afterwards the copy and the
    /// camera are switched off, so nothing renders per frame. Without a GPU (batchmode tests)
    /// it skips and the tiles fall back to text.
    /// </summary>
    public class FallSnapshots : MonoBehaviour
    {
        const string Area = "falling.shots";
        public const int Size = 320;
        /// <summary>Base point of the shots on the slope: empty snow, beyond the trees on the right.</summary>
        public static readonly Vector2 Base = new Vector2(32f, 10f);
        static readonly Color Sky = new Color(0.62f, 0.8f, 0.96f);

        readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
        public bool Ready { get; private set; }
        public int Count => sprites.Count;

        Transform kid;
        SkierPoseRig rig;
        Camera cam;
        RenderTexture rt;

        public static FallSnapshots Create(GameObject skierPrefab, float scale, Func<Color, Material> mat)
        {
            var go = new GameObject("Fall Snapshots");
            var s = go.AddComponent<FallSnapshots>();
            s.Setup(skierPrefab, scale, mat);
            return s;
        }

        /// <summary>The tile picture for an option, or null (not rendered yet / no GPU).</summary>
        public Sprite Get(string id) => sprites.TryGetValue(id, out var s) ? s : null;

        void Setup(GameObject prefab, float scale, Func<Color, Material> mat)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null || prefab == null)
            {
                Log.Info(Area, "no GPU or prefab: tiles use text");
                Ready = true;
                return;
            }
            var k = Instantiate(prefab, transform);
            k.name = "Snapshot Kid";
            foreach (var c in k.GetComponentsInChildren<Collider>()) Destroy(c);
            k.transform.localScale = Vector3.one * scale;
            var anim = k.GetComponentInChildren<Animator>();
            if (anim != null) anim.enabled = false;
            SkiPoles.Remove(k.transform);
            kid = k.transform;
            rig = SkierPoseRig.Build(kid);

            rt = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGB32) { name = "Fall Snapshot", antiAliasing = 4 };
            var cgo = new GameObject("Snapshot Camera");
            cgo.transform.SetParent(transform, false);
            cam = cgo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Sky;
            cam.fieldOfView = 34f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 120f;
            cam.targetTexture = rt;
            cam.depth = -10;
            StartCoroutine(RenderAll());
        }

        IEnumerator RenderAll()
        {
            float t0 = Time.realtimeSinceStartup;
            foreach (var id in FallRules.TileIds)
            {
                var shot = FallShot.For(id);
                Pose(shot);
                yield return null;   // the rig applies the pose in LateUpdate
                Frame(shot);         // centre the camera on the posed kid's actual bounds
                yield return null;   // the camera renders the framed shot
                yield return null;   // the render target holds it
                sprites[id] = Read(id);
            }
            kid.gameObject.SetActive(false);
            cam.enabled = false;
            cam.targetTexture = null;
            rt.Release();
            Ready = true;
            Log.Info(Area, "rendered " + sprites.Count + " tiles (" + Size + " px) in " + (Time.realtimeSinceStartup - t0).ToString("F2") + " s");
        }

        void Pose(FallShot s)
        {
            Vector3 basePos = SlopeGeo.On(Base.x, Base.y);
            Vector3 p = SlopeGeo.On(Base.x + s.offset.x, Base.y + s.offset.z);
            kid.SetPositionAndRotation(p, SlopeGeo.Stand(s.yaw));
            rig.Set(s.pose);
            // looking up the hill from below and a little to the right (like the lesson camera)
            Vector3 look = basePos + Vector3.up * 0.42f;
            Vector3 from = look + new Vector3(0.9f, 1.15f, -3.3f) * s.distance;
            cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(look - from));
        }

        /// <summary>
        /// Aims the camera at the centre of the posed kid's renderers (skis included) from the shot's usual direction,
        /// at the distance that fits the whole kid in the frame with a margin, so every tile is centred the same way.
        /// </summary>
        void Frame(FallShot s)
        {
            var rs = kid.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return;
            Bounds b = rs[0].bounds;
            foreach (var r in rs) if (r.enabled) b.Encapsulate(r.bounds);
            Vector3 dir = new Vector3(0.9f, 1.15f, -3.3f).normalized;
            float radius = b.extents.magnitude;
            float half = cam.fieldOfView * 0.5f * Mathf.Deg2Rad;
            float dist = radius * 1.12f / Mathf.Sin(half);
            Vector3 from = b.center + dir * dist;
            cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(b.center - from));
        }

        Sprite Read(string id)
        {
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { name = "Fall tile " + id, wrapMode = TextureWrapMode.Clamp };
            tex.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
            tex.Apply(false, true);   // no longer readable: frees the CPU copy
            RenderTexture.active = prev;
            var s = Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), 100f);
            s.name = tex.name;
            return s;
        }

        void OnDestroy()
        {
            if (rt != null) rt.Release();
        }
    }
}
