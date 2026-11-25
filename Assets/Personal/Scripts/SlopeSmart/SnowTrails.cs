using System.Collections.Generic;
using UnityEngine;

namespace SlopeSmart
{
    /// <summary>
    /// Deformable snow: owns the trail map (ping-pong render textures that follow the camera focus),
    /// stamps ski grooves under every tracked skier, and builds the snow ground mesh that the
    /// "SlopeSmart/Snow Trails" shader displaces (tessellated where supported).
    /// </summary>
    public class SnowTrails
    {
        // Painted area around the focus point (metres). Grooves only exist inside it.
        const float AreaWidth = 40f;      // x: -20..20, wider than the run so trees/fences are covered
        const float AreaBehind = 24f;     // z behind focus
        const float AreaAhead = 40f;      // z ahead of focus
        const int TexW = 512, TexH = 1024;
        const int MaxStamps = 16;

        readonly Material updateMat;
        readonly Material snowMat;
        RenderTexture rtA, rtB;
        Vector2 origin;                   // world xz of the map's (0,0) corner
        bool hasOrigin;

        readonly Dictionary<int, Vector2> lastPos = new Dictionary<int, Vector2>();
        readonly Vector4[] seg = new Vector4[MaxStamps];
        readonly Vector4[] shape = new Vector4[MaxStamps];
        int stampCount;

        public Transform Ground { get; private set; }
        public bool Valid { get; private set; }

        static readonly int IdTrailMap = Shader.PropertyToID("_SnowTrailMap");
        static readonly int IdTrailRect = Shader.PropertyToID("_SnowTrailRect");
        static readonly int IdTrailTexel = Shader.PropertyToID("_SnowTrailTexel");
        static readonly int IdRect = Shader.PropertyToID("_Rect");
        static readonly int IdShift = Shader.PropertyToID("_Shift");
        static readonly int IdKeep = Shader.PropertyToID("_Keep");
        static readonly int IdCount = Shader.PropertyToID("_StampCount");
        static readonly int IdSeg = Shader.PropertyToID("_StampSeg");
        static readonly int IdShape = Shader.PropertyToID("_StampShape");

        public SnowTrails(Shader snowShader, Shader updateShader, Transform parent)
        {
            if (snowShader == null || updateShader == null || !snowShader.isSupported || !updateShader.isSupported)
                return;

            var fmt = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RHalf)
                ? RenderTextureFormat.RHalf : RenderTextureFormat.ARGB32;
            rtA = MakeRT(fmt);
            rtB = MakeRT(fmt);

            updateMat = new Material(updateShader) { hideFlags = HideFlags.DontSave };
            snowMat = new Material(snowShader) { hideFlags = HideFlags.DontSave };

            var go = new GameObject("Snow (deformable)", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = BuildGroundMesh();
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = snowMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = true;
            Ground = go.transform;

            Shader.SetGlobalVector(IdTrailRect, new Vector4(0, 0, AreaWidth, AreaBehind + AreaAhead));
            Shader.SetGlobalVector(IdTrailTexel, new Vector4(1f / TexW, 1f / TexH, TexW, TexH));
            Shader.SetGlobalTexture(IdTrailMap, rtA);
            Valid = true;
            Clear();
        }

        static RenderTexture MakeRT(RenderTextureFormat fmt)
        {
            var rt = new RenderTexture(TexW, TexH, 0, fmt)
            {
                name = "SnowTrailMap",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                useMipMap = false,
                hideFlags = HideFlags.DontSave
            };
            rt.Create();
            return rt;
        }

        /// <summary>
        /// Ground grid: fine cells near the trail area, growing coarser with distance so one mesh
        /// covers everything the camera sees. Local space; positioned under the focus each frame.
        /// </summary>
        static Mesh BuildGroundMesh()
        {
            var xs = new List<float>();
            // fine 0.8 m inside ±20, then growing steps out to ±120
            for (float x = -20f; x <= 20.001f; x += 0.8f) xs.Add(x);
            for (float x = 22f, s = 2f; x < 120f; s *= 1.25f, x += s) { xs.Add(x); xs.Insert(0, -x); }
            var zs = new List<float>();
            for (float z = -AreaBehind - 6f; z <= AreaAhead + 0.001f; z += 0.8f) zs.Add(z);
            for (float z = AreaAhead + 2f, s = 2f; z < 420f; s *= 1.18f, z += s) zs.Add(z);

            int nx = xs.Count, nz = zs.Count;
            var verts = new Vector3[nx * nz];
            var normals = new Vector3[nx * nz];
            for (int j = 0; j < nz; j++)
            for (int i = 0; i < nx; i++)
            {
                verts[j * nx + i] = new Vector3(xs[i], 0, zs[j]);
                normals[j * nx + i] = Vector3.up;
            }
            var tris = new int[(nx - 1) * (nz - 1) * 6];
            int t = 0;
            for (int j = 0; j < nz - 1; j++)
            for (int i = 0; i < nx - 1; i++)
            {
                int a = j * nx + i, b = a + 1, c = a + nx, d = c + 1;
                tris[t++] = a; tris[t++] = c; tris[t++] = b;
                tris[t++] = b; tris[t++] = c; tris[t++] = d;
            }
            var mesh = new Mesh { name = "SnowGround", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.vertices = verts;
            mesh.normals = normals;
            mesh.triangles = tris;
            mesh.bounds = new Bounds(new Vector3(0, 0, 200f), new Vector3(260f, 2f, 460f));
            return mesh;
        }

        public void Clear()
        {
            if (!Valid) return;
            var prev = RenderTexture.active;
            foreach (var rt in new[] { rtA, rtB })
            {
                RenderTexture.active = rt;
                GL.Clear(false, true, Color.clear);
            }
            RenderTexture.active = prev;
            lastPos.Clear();
            hasOrigin = false;
        }

        /// <summary>Queue grooves for a skier. Call once per frame per skier, before Tick.</summary>
        public void Stamp(int id, Vector3 worldPos, float scale, float headingDeg)
        {
            if (!Valid || stampCount >= MaxStamps) return;
            var p = new Vector2(worldPos.x, worldPos.z);
            if (!lastPos.TryGetValue(id, out var prev) || (p - prev).sqrMagnitude > 25f) prev = p; // teleport: no streak
            lastPos[id] = p;
            seg[stampCount] = new Vector4(prev.x, prev.y, p.x, p.y);
            shape[stampCount] = new Vector4(0.13f * scale, 0.075f * scale, 1f, headingDeg * Mathf.Deg2Rad);
            stampCount++;
        }

        public void Forget(int id) => lastPos.Remove(id);

        /// <summary>Scroll the map to follow focusZ, apply queued stamps, move the ground mesh.</summary>
        public void Tick(float focusZ, float dt)
        {
            if (!Valid) return;

            float cellZ = AreaBehind + AreaAhead;
            float texelZ = cellZ / TexH;
            // snap the area to whole texels so scrolling never resamples (no blur)
            var newOrigin = new Vector2(-AreaWidth * 0.5f, Mathf.Floor((focusZ - AreaBehind) / texelZ) * texelZ);
            Vector2 shift = Vector2.zero;
            if (hasOrigin) shift = new Vector2((newOrigin.x - origin.x) / AreaWidth, (newOrigin.y - origin.y) / cellZ);
            origin = newOrigin;
            hasOrigin = true;

            var rect = new Vector4(origin.x, origin.y, AreaWidth, cellZ);
            updateMat.SetVector(IdRect, rect);
            updateMat.SetVector(IdShift, shift);
            updateMat.SetFloat(IdKeep, Mathf.Exp(-dt / 40f)); // tracks soften over ~40 s
            updateMat.SetInteger(IdCount, stampCount);
            updateMat.SetVectorArray(IdSeg, seg);
            updateMat.SetVectorArray(IdShape, shape);
            Graphics.Blit(rtA, rtB, updateMat);
            (rtA, rtB) = (rtB, rtA);
            stampCount = 0;

            Shader.SetGlobalTexture(IdTrailMap, rtA);
            Shader.SetGlobalVector(IdTrailRect, rect);

            // the mesh follows the focus in 0.8 m steps so its vertices don't swim over the grooves
            float snapped = Mathf.Floor(focusZ / 0.8f) * 0.8f;
            Ground.position = new Vector3(0, 0, snapped);
        }

        public void Release()
        {
            if (rtA != null) rtA.Release();
            if (rtB != null) rtB.Release();
            if (updateMat != null) Object.Destroy(updateMat);
            if (snowMat != null) Object.Destroy(snowMat);
        }
    }
}
