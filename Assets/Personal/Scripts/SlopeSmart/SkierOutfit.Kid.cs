using System.Collections.Generic;
using SkiSafe;
using UnityEngine;

namespace SlopeSmart
{
    public partial class SkierOutfit
    {
        /// <summary>One tintable material of the kid; <see cref="shade"/> keeps the darker parts of a garment darker.</summary>
        struct Cloth { public Material mat; public float shade; }

        readonly Dictionary<Region, List<Cloth>> cloth = new Dictionary<Region, List<Cloth>>();
        readonly Dictionary<Part, Transform> anchorBone = new Dictionary<Part, Transform>();
        readonly List<SkinnedMeshRenderer> hair = new List<SkinnedMeshRenderer>();
        readonly List<Mesh> hairLoose = new List<Mesh>(), hairTucked = new List<Mesh>();
        Transform headBone, chestBone, handLBone, handRBone, hipsBone, armL, forearmL;
        KidLife life;
        bool bootsOn;

        static (Region region, float shade) RegionOf(string material)
        {
            // material assets are "<character> <model material>"
            if (material.EndsWith("Jacket Trim") || material.EndsWith("Jacket Stripe")) return (Region.Trim, 1f);
            if (material.EndsWith("Jacket Dark")) return (Region.Jacket, 0.75f);
            if (material.EndsWith("Jacket Cuff")) return (Region.Jacket, 0.9f);
            if (material.EndsWith("Jacket")) return (Region.Jacket, 1f);
            if (material.EndsWith("Pants")) return (Region.Pants, 1f);
            if (material.EndsWith("Gloves")) return (Region.Gloves, 1f);
            if (material.EndsWith("Boots Dark")) return (Region.Boots, 0.7f);
            if (material.EndsWith("Boots")) return (Region.Boots, 1f);
            if (material.EndsWith("Skin")) return (Region.Face, 1f);
            if (material.EndsWith("Hair")) return (Region.Hat, 1f);
            return (Region.Other, 1f);
        }

        /// <summary>Stands the kid in its idle, gives it its own materials and measures where things go.</summary>
        bool Measure()
        {
            life = GetComponent<KidLife>();
            var model = transform.Find("Model");
            if (life == null || model == null) return false;
            model.localPosition = Vector3.zero;   // no skis on the feet indoors: the boots stand on the floor
            life.TakeOffGear();
            life.Play("Idle");

            var shared = new Dictionary<Material, Material>();
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (r.name.StartsWith("skis")) { skis = r; continue; }
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    var (region, shade) = RegionOf(mats[i].name);
                    if (region == Region.Other) continue;
                    if (!shared.TryGetValue(mats[i], out var own))
                    {
                        own = shared[mats[i]] = new Material(mats[i]) { name = mats[i].name + " (outfit)" };
                        if (!cloth.TryGetValue(region, out var list)) cloth[region] = list = new List<Cloth>();
                        list.Add(new Cloth { mat = own, shade = shade });
                        if (region == Region.Face) skin = own.GetColor("_BaseColor");
                        if (region == Region.Hat) hairColor = own.GetColor("_BaseColor");
                    }
                    mats[i] = own;
                }
                r.sharedMaterials = mats;
            }

            Transform Bone(string n) => InstructorArmIK.FindDeep(model, n);
            headBone = Bone("head"); chestBone = Bone("Body_2"); hipsBone = Bone("Bone.002");
            handLBone = Bone("fingers.L"); handRBone = Bone("fingers.R");
            armL = Bone("hand.L"); forearmL = Bone("hand_2.L");   // upper arm and forearm, in this rig's naming

            var head = PartBounds("Head");
            faceB = PartBounds("Face Neutral");
            hatB = head;

            var gloves = PartBounds("Gloves");
            var boots = PartBounds("Boots");
            var pants = PartBounds("Pants");
            var jacket = PartBounds("Jacket");
            // the kid has no neck: the warmer wraps the jacket's collar (sized from the head it sat inside both)
            neckPoint = new Vector3(head.center.x, jacket.max.y - 0.01f, head.center.z);
            neckAxis = Vector3.up;
            neckB = new Bounds(neckPoint, new Vector3(0.36f, 0.08f, 0.29f));   // outer size round the collar
            Vector3 Local(Transform t) => transform.InverseTransformPoint(t.position);
            Set(Part.Head, faceB.center, headBone);
            Set(Part.Neck, neckPoint, chestBone);
            Set(Part.Chest, new Vector3(0, Mathf.Lerp(jacket.min.y, jacket.max.y, 0.65f), jacket.center.z), chestBone);
            Set(Part.Hips, new Vector3(0, Mathf.Lerp(pants.min.y, pants.max.y, 0.75f), pants.center.z), hipsBone);
            Set(Part.HandL, Local(handLBone) + Vector3.down * 0.04f, handLBone);
            Set(Part.HandR, Local(handRBone) + Vector3.down * 0.04f, handRBone);
            Set(Part.Feet, boots.center, transform);
            Debug.Log("SKIER_OUTFIT measured: head=" + head + " face=" + faceB + " gloves=" + gloves + " boots=" + boots + " handL=" + anchor[Part.HandL]);

            foreach (var smr in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (smr.name == "Hair" || smr.name == "Hair Cap") hair.Add(smr);
            return true;
        }

        Color hairColor = new Color(0.36f, 0.24f, 0.15f);

        void Set(Part p, Vector3 local, Transform bone)
        {
            anchor[p] = bone.InverseTransformPoint(transform.TransformPoint(local));
            anchorBone[p] = bone;
        }

        /// <summary>Root-local bounds of one of the model's parts, as posed now.</summary>
        Bounds PartBounds(string name)
        {
            if (!KidGear.PartBounds(transform, name, out var b)) Log.Warn("outfit", "no part '" + name + "' on " + this.name);
            return b;
        }

        /// <summary>The hair under the helmet.</summary>
        void BuildTuckedHair(Bounds shell)
        {
            foreach (var smr in hair)
            {
                hairLoose.Add(smr.sharedMesh);
                hairTucked.Add(KidGear.Tuck(smr, shell, transform));
            }
        }

        void TuckHair(bool under)
        {
            for (int i = 0; i < hairTucked.Count; i++) hair[i].sharedMesh = under ? hairTucked[i] : hairLoose[i];
        }

        void Tint(Region region, Color c)
        {
            if (!cloth.TryGetValue(region, out var list)) return;
            foreach (var k in list) SetColor(k.mat, new Color(c.r * k.shade, c.g * k.shade, c.b * k.shade, 1f));
        }

        void SetEmission(Region region, Color c)
        {
            if (!cloth.TryGetValue(region, out var list)) return;
            foreach (var k in list) if (k.mat.HasProperty("_EmissionColor")) k.mat.SetColor("_EmissionColor", c);
        }
    }
}
