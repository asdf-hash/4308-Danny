using System.Collections.Generic;
using UnityEngine;

namespace SkiSafe.Tests
{
    /// <summary>
    /// A rig's bind pose = the pose its model is in when it is instantiated (the pose the code resets the bones to: skier
    /// crouch with the pole grip, Pip's T-pose flippers), read from the prefab asset's own hierarchy so it does not depend
    /// on what the bones are doing when the probe starts. (The skinned mesh's own bind poses are a different pose: do not use them.)
    /// Every bone's rotation and position are in the prefab root's space, looked up by bone name.
    /// </summary>
    public class BindPose
    {
        readonly Dictionary<string, (Quaternion rot, Vector3 pos)> map = new Dictionary<string, (Quaternion, Vector3)>();

        /// <param name="source">the prefab root (or any untouched instance of it)</param>
        public BindPose(Transform source)
        {
            foreach (var t in source.GetComponentsInChildren<Transform>(true))
            {
                if (map.ContainsKey(t.name)) continue;
                Matrix4x4 m = source.worldToLocalMatrix * t.localToWorldMatrix;
                map[t.name] = (m.rotation, m.GetPosition());
            }
        }

        public bool Has(Transform t) => t != null && map.ContainsKey(t.name);
        public Quaternion Rot(Transform t) => map[t.name].rot;
        public Vector3 Pos(Transform t) => map[t.name].pos;
        public int Count => map.Count;

        /// <summary>The kid, or the instructor (same bone names, its own rest), from the game's character prefab.</summary>
        public static BindPose Skier(bool coach = false)
        {
            var prefab = Resources.Load<GameObject>(coach ? KidModels.Coach : KidModels.Boy);
            if (prefab == null) { Debug.LogWarning("[SkiSafe] polish: kid prefab not found: no joint limits"); return null; }
            return new BindPose(prefab.transform);
        }

        /// <summary>Pip, from the model prefab Pip is built from (Resources/SkiSafe/Pip).</summary>
        public static BindPose Pip()
        {
            var prefab = Resources.Load<GameObject>(PipBuilder.PrefabResource);
            if (prefab == null) { Debug.LogWarning("[SkiSafe] polish: Pip prefab not found: no joint limits"); return null; }
            return new BindPose(prefab.transform);
        }
    }
}
