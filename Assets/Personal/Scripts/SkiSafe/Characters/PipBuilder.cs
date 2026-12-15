using System;
using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// Builds Pip (the penguin mascot), with a <see cref="PipMascot"/> on the root: the rigged penguin model
    /// (Resources/SkiSafe/Pip, made by the editor's PipModelBuilder), or the old primitive Pip when that prefab is missing.
    /// Boot, Map and every lesson get Pip from here. Flippers are bones named "FlipperL"/"FlipperR" (pivot at the
    /// shoulder, rest rotation identity) for PipMascot and the idle wave; the model also has "Head" (tilts) and "FootL/R".
    /// </summary>
    public static class PipBuilder
    {
        /// <summary>Pip's height before the root scale (feet at 0): the old primitive Pip's, so placement is unchanged.</summary>
        public const float ModelHeight = 2.16f;
        public const float RootScale = 1.15f;
        public const string PrefabResource = "SkiSafe/Pip";
        /// <summary>The model's bind flippers stick out sideways: this lowers them to a relaxed stance.</summary>
        const float ModelRelaxedFlipper = -42f;

        /// <summary>Plain URP Lit material (fallback when the caller has no material factory).</summary>
        public static Material Flat(Color c, float smooth = 0.3f)
        {
            var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard") ?? Shader.Find("Sprites/Default");
            var m = new Material(sh) { color = c };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            return m;
        }

        /// <summary>Pip for any scene. <paramref name="mat"/> only colours the primitive fallback.</summary>
        public static Transform Build(Transform parent, Func<Color, Material> mat = null)
        {
            var prefab = Resources.Load<GameObject>(PrefabResource);
            if (prefab == null)
            {
                Log.Warn("pip", PrefabResource + " missing: primitive Pip");
                return BuildPrimitive(parent, mat);
            }
            var pip = UnityEngine.Object.Instantiate(prefab, parent, false).transform;
            pip.name = "Pip";
            pip.localScale = Vector3.one * RootScale;
            pip.gameObject.AddComponent<PipRig>().relaxedFlipper = ModelRelaxedFlipper;
            pip.gameObject.AddComponent<PipFaceCamera>();
            pip.gameObject.AddComponent<PipMascot>();
            return pip;
        }

        /// <summary>The old primitive Pip (fallback).</summary>
        public static Transform BuildPrimitive(Transform parent, Func<Color, Material> mat = null)
        {
            mat = mat ?? (c => Flat(c));
            var pip = new GameObject("Pip").transform;
            pip.SetParent(parent, false);
            Material black = mat(new Color(0.1f, 0.13f, 0.28f));
            Material white = mat(Color.white);
            Material orange = mat(new Color(1f, 0.6f, 0.15f));
            Material red = mat(new Color(0.9f, 0.18f, 0.22f));
            Material yellow = mat(new Color(1f, 0.8f, 0.1f));
            Material goggle = mat(new Color(0.2f, 0.65f, 0.95f));
            Material cheek = mat(new Color(1f, 0.65f, 0.7f));

            Prim(PrimitiveType.Sphere, "Body", pip, new Vector3(0, 0.78f, 0), new Vector3(1.0f, 1.3f, 0.85f), black);
            Prim(PrimitiveType.Sphere, "Belly", pip, new Vector3(0, 0.74f, 0.2f), new Vector3(0.78f, 1.05f, 0.5f), white);
            Prim(PrimitiveType.Sphere, "Head", pip, new Vector3(0, 1.62f, 0.02f), new Vector3(0.82f, 0.74f, 0.76f), black);
            Prim(PrimitiveType.Sphere, "Face", pip, new Vector3(0, 1.58f, 0.2f), new Vector3(0.58f, 0.46f, 0.36f), white);
            Prim(PrimitiveType.Sphere, "EyeL", pip, new Vector3(-0.15f, 1.64f, 0.36f), new Vector3(0.1f, 0.13f, 0.06f), black);
            Prim(PrimitiveType.Sphere, "EyeR", pip, new Vector3(0.15f, 1.64f, 0.36f), new Vector3(0.1f, 0.13f, 0.06f), black);
            Prim(PrimitiveType.Sphere, "CheekL", pip, new Vector3(-0.27f, 1.54f, 0.33f), new Vector3(0.1f, 0.07f, 0.04f), cheek);
            Prim(PrimitiveType.Sphere, "CheekR", pip, new Vector3(0.27f, 1.54f, 0.33f), new Vector3(0.1f, 0.07f, 0.04f), cheek);
            Prim(PrimitiveType.Sphere, "Beak", pip, new Vector3(0, 1.55f, 0.43f), new Vector3(0.2f, 0.11f, 0.2f), orange);
            Prim(PrimitiveType.Sphere, "Scarf", pip, new Vector3(0, 1.24f, 0.03f), new Vector3(0.82f, 0.2f, 0.72f), yellow);
            Prim(PrimitiveType.Sphere, "Hat", pip, new Vector3(0, 1.95f, -0.02f), new Vector3(0.88f, 0.42f, 0.82f), red);
            Prim(PrimitiveType.Cube, "Goggles", pip, new Vector3(0, 1.84f, 0.34f), new Vector3(0.58f, 0.2f, 0.12f), goggle);
            Prim(PrimitiveType.Sphere, "FootL", pip, new Vector3(-0.22f, 0.05f, 0.18f), new Vector3(0.32f, 0.1f, 0.46f), orange);
            Prim(PrimitiveType.Sphere, "FootR", pip, new Vector3(0.22f, 0.05f, 0.18f), new Vector3(0.32f, 0.1f, 0.46f), orange);

            var fl = new GameObject("FlipperL").transform;
            fl.SetParent(pip, false);
            fl.localPosition = new Vector3(-0.5f, 1.1f, 0);
            Prim(PrimitiveType.Sphere, "Wing", fl, new Vector3(-0.07f, -0.3f, 0), new Vector3(0.16f, 0.7f, 0.34f), black);
            var fr = new GameObject("FlipperR").transform;
            fr.SetParent(pip, false);
            fr.localPosition = new Vector3(0.5f, 1.1f, 0);
            Prim(PrimitiveType.Sphere, "Wing", fr, new Vector3(0.07f, -0.3f, 0), new Vector3(0.16f, 0.7f, 0.34f), black);

            pip.localScale = Vector3.one * RootScale;
            pip.gameObject.AddComponent<PipMascot>();
            return pip;
        }

        static void Prim(PrimitiveType t, string name, Transform parent, Vector3 pos, Vector3 scale, Material m)
        {
            var go = GameObject.CreatePrimitive(t);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.Destroy(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
