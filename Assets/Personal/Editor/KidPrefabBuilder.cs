using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using SlopeSmart;
using SkiSafe;
using SkiSafe.EditorTools;
using UnityEngine;

namespace SkiSafe.EditorTools
{
    /// <summary>
    /// Builds the game's characters from the own models in Models/Kid into Resources/SkiSafe/Kids: a root (what lessons
    /// scale and pose) with the model under it, toon materials tinted over the greyscale clothes, the pack's skis skinned
    /// to the feet (same size and mesh name as before, so the ski code and checks still apply), soft knees for the kids
    /// (the pose rig's rest) and <see cref="KidLife"/> (face, clips). Menu: Ski Safe > Rebuild Characters.
    /// </summary>
    [InitializeOnLoad]
    public static class KidPrefabBuilder
    {
        public const string Version = "kids-game-19";
        const string VersionKey = "SkiSafe.KidPrefabBuilder.Version";
        const string Out = "Assets/Personal/Resources/SkiSafe/Kids/";
        const string Gen = "Assets/Personal/Generated/Kids/";
        const string OldSkier = "Assets/Imported/Ski - Props for Winter Runner/models/prefab/skier_1.prefab";

        /// <summary>Kid model units → game units: the boy stands 1.71 at scale 1, like the skier the lessons were laid out for.</summary>
        public const float KidScale = 1.14f;
        /// <summary>Instructor model units → game units, before <see cref="Instructor.AdultScale"/>.</summary>
        public const float InstructorScale = 0.816f;
        const float SoleLift = 0.02f;   // the boots stand on the skis' top, like the old model's
        const float KneeDrop = 0.025f;  // kids rest with soft knees

        static KidPrefabBuilder()
        {
            EditorApplication.delayCall += () =>
            {
                if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (EditorPrefs.GetString(VersionKey, "") != Version || !File.Exists(Out + "Kid Boy.prefab")) Build();
            };
        }

        static Color C(string hex) { ColorUtility.TryParseHtmlString(hex, out var c); return c; }

        static Dictionary<string, Color> Tints(string who)
        {
            var t = new Dictionary<string, Color>();
            void Jacket(string hex) { foreach (var n in new[] { "Jacket", "Jacket Dark", "Jacket Cuff", "Jacket Band" }) t[n] = C(hex); }
            void Boots(string hex) { t["Boots"] = C(hex); t["Boots Dark"] = C(hex); }
            if (who == "Kid Boy") { Jacket("#2F86E8"); t["Pants"] = C("#34466B"); t["Gloves"] = C("#2C3444"); Boots("#8C96A8"); }
            else if (who == "Kid Girl") { Jacket("#E9558F"); t["Pants"] = C("#5C478F"); t["Gloves"] = C("#3A2F55"); Boots("#A79BC4"); t["Hair Tie"] = C("#FFC93D"); }
            else { Jacket("#DB3A33"); t["Pants"] = C("#2C303C"); t["Gloves"] = C("#22252D"); Boots("#7E8696"); t["Helmet"] = C("#E8ECF2"); }
            return t;
        }

        [MenuItem("Ski Safe/Rebuild Characters")]
        public static void Build()
        {
            ToonMeshPostprocessor.ReimportOnce();
            Directory.CreateDirectory(Out);
            Directory.CreateDirectory(Gen);
            AssetDatabase.Refresh();
            var old = AssetDatabase.LoadAssetAtPath<GameObject>(OldSkier);
            if (old == null) { Debug.LogError("[SkiSafe] kids: " + OldSkier + " not found"); return; }
            One("Kid Boy", "kid", KidScale, KneeDrop, old);
            One("Kid Girl", "kid_girl", KidScale, KneeDrop, old);
            One("Instructor", "instructor", InstructorScale, 0.018f, old);   // his knees rest a hair behind straight
            AssetDatabase.SaveAssets();
            EditorPrefs.SetString(VersionKey, Version);
            Debug.Log("[SkiSafe] kids: ok: characters built");
        }

        /// <summary>
        /// A copy of an imported clip with its paths under "Armature": an @ file holds the armature alone, which Unity
        /// makes the clip's root, so as imported it would turn the whole model flat and move no bone.
        /// </summary>
        static AnimationClip UnderArmature(AnimationClip from, string who)
        {
            string dir = "Assets/Personal/Generated/Kids/" + who + " Clips";
            Directory.CreateDirectory(dir);
            AssetDatabase.Refresh();
            var to = new AnimationClip { name = from.name, frameRate = from.frameRate };
            foreach (var b in AnimationUtility.GetCurveBindings(from))
            {
                if (b.propertyName.StartsWith("m_LocalScale")) continue;   // nothing animates scale, and it would undo the smaller head
                var moved = b;
                moved.path = b.path.Length == 0 ? "Armature" : "Armature/" + b.path;
                AnimationUtility.SetEditorCurve(to, moved, AnimationUtility.GetEditorCurve(from, b));
            }
            to.EnsureQuaternionContinuity();
            AnimationUtility.SetAnimationClipSettings(to, AnimationUtility.GetAnimationClipSettings(from));
            string path = dir + "/" + from.name + ".anim";
            AssetDatabase.CreateAsset(to, path);
            return to;
        }

        /// <summary>The model's head is big for the game: the kids wear it a bit smaller.</summary>
        const float KidHead = 0.86f;
        static readonly Color HelmetColour = C("#FFDF5C"), GoggleColour = C("#38B6FF");

        /// <summary>The helmet and goggles every lesson after Gear Up wears (Gear Up takes them off and dresses the kid).</summary>
        static void Gear(GameObject root, string who, Transform head, KidLife life)
        {
            var helmetModel = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Imported/Models/helmet.obj");
            var shading = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Imported/Models/helmet shading.png");
            var gogglesModel = AssetDatabase.LoadAssetAtPath<GameObject>(GearModelImporter.Dir + "/goggles.fbx");
            var paint = AssetDatabase.LoadAssetAtPath<Texture2D>(GearModelImporter.Dir + "/goggles_paint.png");
            if (helmetModel == null || gogglesModel == null) { Debug.LogError("[SkiSafe] kids: helmet.obj / goggles.fbx not found"); return; }
            if (!KidGear.PartBounds(root.transform, "Head", out var headB) || !KidGear.PartBounds(root.transform, "Face Neutral", out var faceB))
            { Debug.LogError("[SkiSafe] kids: " + who + " has no Head / Face Neutral"); return; }

            var helmet = Object.Instantiate(helmetModel, root.transform).transform;
            helmet.name = "Worn Helmet";
            KidGear.FitHelmet(helmet, headB, root.transform);
            var helmetMat = GearMaterial(who + " Worn Helmet");
            helmetMat.SetColor("_BaseColor", HelmetColour);
            helmetMat.SetTexture("_BaseMap", shading);
            foreach (var r in helmet.GetComponentsInChildren<Renderer>()) r.sharedMaterials = r.sharedMaterials.Select(_ => helmetMat).ToArray();
            var shell = KidGear.LocalBounds(helmet, root.transform);
            helmet.SetParent(head, true);

            var goggles = Object.Instantiate(gogglesModel, root.transform).transform;
            goggles.name = "Worn Goggles";
            KidGear.FitGoggles(goggles, headB, faceB, root.transform);
            var painted = new GearPaint(new Material(ToonMaterials.Toon(false)), paint);
            painted.SetTint(GoggleColour);
            var goggleMat = GearMaterial(who + " Worn Goggles");
            var tex = painted.Mat.GetTexture("_BaseMap") as Texture2D;
            if (tex != null)
            {
                string at = Gen + who + " Worn Goggles.asset";
                AssetDatabase.CreateAsset(tex, at);
                goggleMat.SetTexture("_BaseMap", tex);
            }
            goggleMat.SetColor("_BaseColor", Color.white);
            foreach (var r in goggles.GetComponentsInChildren<Renderer>(true)) r.sharedMaterial = goggleMat;
            var bare = goggles.Find("Strap Bare");
            if (bare != null) bare.gameObject.SetActive(false);
            goggles.SetParent(head, true);
            life.worn = new[] { helmet.gameObject, goggles.gameObject };
            SmoothOutline(helmet, who + " Worn Helmet");
            SmoothOutline(goggles, who + " Worn Goggles");

            var hair = root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(r => r.name == "Hair" || r.name == "Hair Cap").ToArray();
            life.hair = hair;
            life.looseHair = hair.Select(r => r.sharedMesh).ToArray();
            foreach (var smr in hair)
            {
                var tucked = KidGear.Tuck(smr, shell, root.transform);
                AssetDatabase.CreateAsset(tucked, Gen + who + " " + smr.name + " tucked.asset");
                smr.sharedMesh = tucked;
            }
        }

        /// <summary>Own copies of the gear's meshes with the outline's smooth normals baked in.</summary>
        static void SmoothOutline(Transform gear, string name)
        {
            int n = 0;
            foreach (var mf in gear.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = Object.Instantiate(mf.sharedMesh);
                ToonMeshPostprocessor.SmoothTangents(mesh);
                string path = Gen + name + " " + n++ + " mesh.asset";
                AssetDatabase.DeleteAsset(path);
                AssetDatabase.CreateAsset(mesh, path);
                mf.sharedMesh = mesh;
            }
        }

        static Material GearMaterial(string name)
        {
            string path = Gen + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(ToonMaterials.Toon(true)); AssetDatabase.CreateAsset(mat, path); }
            mat.shader = ToonMaterials.Toon(true);
            mat.SetFloat("_SmoothTangent", 1f);   // the meshes carry smooth normals there: hard edges tear the outline
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void One(string name, string model, float scale, float drop, GameObject oldSkier)
        {
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(KidModelImport.Folder + model + ".fbx");
            if (fbx == null) { Debug.LogError("[SkiSafe] kids: " + model + ".fbx not found"); return; }
            var root = new GameObject(name);
            var m = Object.Instantiate(fbx, root.transform);
            m.name = "Model";
            m.transform.localPosition = new Vector3(0, SoleLift, 0);
            m.transform.localScale = m.transform.localScale * scale;
            if (!m.TryGetComponent(out Animator anim)) anim = m.AddComponent<Animator>();
            anim.runtimeAnimatorController = null;
            anim.applyRootMotion = false;

            var head = InstructorArmIK.FindDeep(m.transform, "head");
            if (scale == KidScale) head.localScale *= KidHead;
            Materials(root, name);
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("Face ")) t.gameObject.SetActive(t.name == "Face Neutral");
            foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true)) smr.updateWhenOffscreen = true;
            if (drop > 0f) SoftKnees(root.transform, drop * scale);
            Skis(root, name);

            var life = root.AddComponent<KidLife>();
            if (scale == KidScale) Gear(root, name, head, life);
            var clips = new List<AnimationClip>();
            foreach (var path in Directory.GetFiles(KidModelImport.Folder, model + "@*.fbx"))
                clips.AddRange(AssetDatabase.LoadAllAssetsAtPath(path.Replace('\\', '/')).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__"))
                    .Select(c => UnderArmature(c, name)));
            life.clips = clips.ToArray();

            PrefabUtility.SaveAsPrefabAsset(root, Out + name + ".prefab");
            Object.DestroyImmediate(root);
            Debug.Log("[SkiSafe] kids: " + name + " built, clips " + string.Join(",", clips.Select(c => c.name)));
        }

        static void Materials(GameObject root, string who)
        {
            var tints = Tints(who);
            var shader = ToonMaterials.Toon(true);
            var made = new Dictionary<string, Material>();
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var src = mats[i];
                    if (src == null) continue;
                    if (!made.TryGetValue(src.name, out var mat))
                    {
                        string path = Gen + who + " " + src.name + ".mat";
                        mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                        if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, path); }
                        mat.shader = shader;
                        Color baseColor = src.HasProperty("_Color") ? src.color : Color.white;
                        if (src.name == "Face")
                        {
                            baseColor = Color.white;
                            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(KidModelImport.Folder + "kid_face.png"));
                        }
                        else if (src.name == "Mouth")
                        {
                            baseColor = Color.white;
                            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(KidModelImport.Folder + "instructor_mouth.png"));
                        }
                        // the clothes are pure greys: the tint takes the grey's lightness relative to the main cloth
                        else if (tints.TryGetValue(src.name, out var tint))
                        {
                            float k = Mathf.Clamp(baseColor.grayscale / (src.name.StartsWith("Jacket") ? 0.62f : Mathf.Max(0.05f, baseColor.grayscale)), 0.6f, 1.25f);
                            baseColor = new Color(tint.r * k, tint.g * k, tint.b * k, 1);
                        }
                        mat.SetColor("_BaseColor", baseColor);
                        mat.SetColor("_EmissionColor", Color.black);
                        mat.SetFloat("_Gradient", 0.35f); mat.SetFloat("_GradientHeight", 2.2f);
                        mat.SetFloat("_SmoothTangent", 1f);
                        EditorUtility.SetDirty(mat);
                        made[src.name] = mat;
                    }
                    mats[i] = mat;
                }
                r.sharedMaterials = mats;
            }
        }

        /// <summary>Lowers the hips a little with the ankles staying put, so the knees rest bent forward.</summary>
        static void SoftKnees(Transform root, float drop)
        {
            Transform F(string n) => InstructorArmIK.FindDeep(root, n);
            var hips = F("Bone.002");
            var legs = new[] { "L", "R" }.Select(s => (a: F("leg." + s), b: F("shin." + s), c: F("shin." + s + "_end"))).ToArray();
            var ankles = legs.Select(l => l.c.position).ToArray();
            hips.position += Vector3.down * drop;
            for (int i = 0; i < 2; i++)
                TwoBoneIK.Solve(legs[i].a, legs[i].b, legs[i].c, ankles[i],
                    Vector3.Lerp(legs[i].a.position, ankles[i], 0.5f) + root.forward);
        }

        /// <summary>The old model's skis (without its poles) skinned to the new feet: a "skis_1" SkinnedMeshRenderer.</summary>
        /// <summary>
        /// Both worn skis (Tools/gear/make_worn_skis.py) as one skinned mesh: each plank under its boot's middle with
        /// the bindings moved to that boot's toe and heel, hung on the static ik bones (the boots hang under them).
        /// </summary>
        static void Skis(GameObject root, string who)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(GearModelImporter.Dir + "/worn_ski.fbx");
            if (model == null || !KidGear.PartBounds(root.transform, "Boots", out var boots))
            { Debug.LogError("[SkiSafe] kids: worn_ski.fbx or " + who + "'s Boots missing"); return; }
            float middle = (boots.max.x + Mathf.Max(0f, BootInner(root))) * 0.5f;
            var colour = who == "Kid Boy" ? "#FF7A2F" : who == "Kid Girl" ? "#2FC6C0" : "#2A3B8F";
            string[] parts = { "Plank", "Stripe", "Toe", "Heel" };
            var mats = new[] { SkiMaterial(who + " Ski", colour), SkiMaterial(who + " Ski Stripe", "#F4F6FA"),
                               SkiMaterial(who + " Ski Binding", "#262A33") };
            int[] matOf = { 0, 1, 2, 2 };
            var verts = new List<Vector3>(); var normals = new List<Vector3>(); var weights = new List<BoneWeight>();
            var tris = new[] { new List<int>(), new List<int>(), new List<int>() };
            var copy = Object.Instantiate(model);
            for (int side = 0; side < 2; side++)
                for (int k = 0; k < parts.Length; k++)
                {
                    var t = copy.name.StartsWith(parts[k]) ? copy.transform : copy.transform.Find(parts[k]);
                    var mesh = t.GetComponent<MeshFilter>().sharedMesh;
                    var at = new Vector3(side == 0 ? -middle : middle, 0f, 0f);
                    if (parts[k] == "Toe") at.z = boots.max.z - ModelToeZ;
                    if (parts[k] == "Heel") at.z = boots.min.z - ModelHeelZ;
                    int first = verts.Count;
                    foreach (var v in mesh.vertices) verts.Add(t.localToWorldMatrix.MultiplyPoint3x4(v) + at);
                    foreach (var n in mesh.normals) normals.Add(t.localToWorldMatrix.MultiplyVector(n).normalized);
                    for (int i = 0; i < mesh.vertexCount; i++) weights.Add(new BoneWeight { boneIndex0 = side, weight0 = 1 });
                    foreach (int i in mesh.triangles) tris[matOf[k]].Add(first + i);
                }
            Object.DestroyImmediate(copy);

            var ski = new Mesh { name = who + " Skis" };
            ski.SetVertices(verts); ski.SetNormals(normals); ski.boneWeights = weights.ToArray();
            ski.subMeshCount = tris.Length;
            for (int s = 0; s < tris.Length; s++) ski.SetTriangles(tris[s], s);
            var carriers = new[] { InstructorArmIK.FindDeep(root.transform, "ik.L"), InstructorArmIK.FindDeep(root.transform, "ik.R") };
            ski.bindposes = new[] { carriers[0].worldToLocalMatrix, carriers[1].worldToLocalMatrix };
            ToonMeshPostprocessor.SmoothTangents(ski);
            ski.RecalculateBounds();

            string path = Gen + who + " Skis.asset";
            AssetDatabase.DeleteAsset(path);   // overwriting a mesh in place left the old vertices in it
            AssetDatabase.CreateAsset(ski, path);

            var go = new GameObject("skis_1");
            go.transform.SetParent(root.transform, false);
            var smr = go.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = ski;
            smr.bones = carriers;
            smr.rootBone = carriers[0];
            smr.sharedMaterials = mats;
            smr.updateWhenOffscreen = true;
        }

        /// <summary>The boot ends worn_ski.fbx was modelled for.</summary>
        const float ModelToeZ = 0.216f, ModelHeelZ = -0.188f;

        /// <summary>x of the right boot's inner edge (the boots' bounds give only the outer ones).</summary>
        static float BootInner(GameObject root)
        {
            float inner = float.MaxValue;
            var baked = new Mesh();
            foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr.name != "Boots") continue;
                smr.BakeMesh(baked, true);
                foreach (var v in baked.vertices)
                {
                    float x = root.transform.InverseTransformPoint(smr.transform.TransformPoint(v)).x;
                    if (x > 0f) inner = Mathf.Min(inner, x);
                }
            }
            Object.DestroyImmediate(baked);
            return inner < float.MaxValue ? inner : 0f;
        }

        static Material SkiMaterial(string name, string hex)
        {
            var m = GearMaterial(name);
            ColorUtility.TryParseHtmlString(hex, out var c);
            m.SetColor("_BaseColor", c);
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
