using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Picture tiles of the kid in each candidate pose, rendered once when a lesson loads (lesson 2's falls, lesson 3's
    /// pole holds): a hidden copy of the kid (skier_1, model poles removed, <see cref="SkierPoseRig"/>) stands on an
    /// empty spot out of the lesson cameras' view, is posed per tile id (<see cref="Shot"/>, plus an optional props
    /// hook, e.g. placeholder poles in the hands), and an extra camera, framed on the posed kid's and props' renderer
    /// bounds so every tile is centred alike, renders it into a small RenderTexture read back into a sprite. One tile
    /// per couple of frames; afterwards the copy, props and camera are switched off, so nothing renders per frame.
    /// Without a GPU (batchmode tests) it skips and the tiles fall back to text.
    /// </summary>
    public class PoseSnapshots : MonoBehaviour
    {
        public const int Size = 320;
        static readonly Color DefaultSky = new Color(0.62f, 0.8f, 0.96f);

        /// <summary>One tile: the kid's pose, where it stands, and the direction from the kid toward the camera (world).</summary>
        public struct Shot
        {
            public SkierPose pose;
            public Vector3 position;
            public Quaternion rotation;
            public Vector3 viewDir;
            /// <summary>Frame size × the subject's bounding radius (0 = the default 1.12; smaller = closer).</summary>
            public float margin;
            /// <summary>Optional: the world box to frame instead of everything under the snapshots object (e.g. the kid and its part of a big prop).</summary>
            public Func<Bounds> frame;
        }

        readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
        public bool Ready { get; private set; }
        public int Count => sprites.Count;
        /// <summary>The hidden kid copy (for props: hand bones, root).</summary>
        public Transform Kid { get; private set; }
        /// <summary>The copy's pose rig (bind measurements, e.g. <see cref="SkierPoseRig.HipsBind"/>); set before <c>setup</c> runs.</summary>
        public SkierPoseRig Rig => rig;

        string area;
        IList<string> ids;
        Func<string, Shot> shotFor;
        Action<string> beforeShot;
        SkierPoseRig rig;
        Camera cam;
        RenderTexture rt;

        /// <summary>
        /// Starts rendering <paramref name="tileIds"/>. <paramref name="setup"/> runs once on the posed copy (add props
        /// as children of the snapshots object so the framing includes them); <paramref name="beforeShot"/> runs after
        /// each pose is set (arrange the props for that tile).
        /// </summary>
        public static PoseSnapshots Create(string name, GameObject skierPrefab, float scale, IList<string> tileIds,
                                           Func<string, Shot> shotFor, Action<PoseSnapshots> setup = null,
                                           Action<string> beforeShot = null, Color? sky = null)
        {
            var go = new GameObject(name);
            var s = go.AddComponent<PoseSnapshots>();
            s.area = "shots." + name.ToLowerInvariant().Replace(' ', '_');
            s.ids = tileIds; s.shotFor = shotFor; s.beforeShot = beforeShot;
            s.Setup(skierPrefab, scale, setup, sky ?? DefaultSky);
            return s;
        }

        /// <summary>The tile picture for an option, or null (not rendered yet / no GPU).</summary>
        public Sprite Get(string id) => sprites.TryGetValue(id, out var s) ? s : null;

        void Setup(GameObject prefab, float scale, Action<PoseSnapshots> setup, Color sky)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null || prefab == null)
            {
                Log.Info(area, "no GPU or prefab: tiles use text");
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
            Kid = k.transform;
            rig = SkierPoseRig.Build(Kid);
            setup?.Invoke(this);

            rt = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGB32) { name = "Pose Snapshot", antiAliasing = 4 };
            var cgo = new GameObject("Snapshot Camera");
            cgo.transform.SetParent(transform, false);
            cam = cgo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = sky;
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
            foreach (var id in ids)
            {
                var shot = shotFor(id);
                Kid.SetPositionAndRotation(shot.position, shot.rotation);
                rig.Set(shot.pose);
                beforeShot?.Invoke(id);
                yield return null;   // the rig (and props following the hands) apply the pose in LateUpdate
                Frame(shot);         // centre the camera on the posed kid's actual bounds
                yield return null;   // the camera renders the framed shot
                yield return null;   // the render target holds it
                sprites[id] = Read(id);
            }
            foreach (Transform child in transform) if (cam == null || child != cam.transform) child.gameObject.SetActive(false);
            cam.enabled = false;
            cam.targetTexture = null;
            rt.Release();
            Ready = true;
            Log.Info(area, "rendered " + sprites.Count + " tiles (" + Size + " px) in " + (Time.realtimeSinceStartup - t0).ToString("F2") + " s");
        }

        /// <summary>
        /// Aims the camera at the centre of everything under the snapshots object (kid, skis, props) from the shot's
        /// direction, at the distance that fits it all in the frame with a margin.
        /// </summary>
        void Frame(Shot s)
        {
            bool any = false;
            Bounds b = default;
            if (s.frame != null) { b = s.frame(); any = true; }
            else
                foreach (var r in GetComponentsInChildren<Renderer>())
                {
                    if (!r.enabled) continue;
                    if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
                }
            if (!any) return;
            Vector3 dir = s.viewDir.sqrMagnitude > 1e-6f ? s.viewDir.normalized : Vector3.back;
            float radius = b.extents.magnitude;
            float half = cam.fieldOfView * 0.5f * Mathf.Deg2Rad;
            float dist = radius * (s.margin > 0f ? s.margin : 1.12f) / Mathf.Sin(half);
            Vector3 from = b.center + dir * dist;
            cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(b.center - from));
        }

        Sprite Read(string id)
        {
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { name = "Tile " + id, wrapMode = TextureWrapMode.Clamp };
            tex.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // dev check: SKISAFE_SNAPSHOT_DIR=<folder> writes every tile as a PNG (e.g. a graphics-enabled test run)
            string dump = Environment.GetEnvironmentVariable("SKISAFE_SNAPSHOT_DIR");
            if (!string.IsNullOrEmpty(dump)) System.IO.File.WriteAllBytes(System.IO.Path.Combine(dump, area + "." + id + ".png"), tex.EncodeToPNG());
#endif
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
