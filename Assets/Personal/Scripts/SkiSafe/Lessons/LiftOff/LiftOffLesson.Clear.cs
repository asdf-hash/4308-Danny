using System.Collections.Generic;
using UnityEngine;

namespace SkiSafe
{
    /// <summary>
    /// The choice step, in the world: "where do you go now?" at the bottom of the ramp. Each option is a place (a
    /// tappable disc with a bobbing ball, labelled when text is on), all looking the same, spread out so they read as
    /// different places, not decoys: move clear = the clear spot at the side; stop here = just past the ramp bottom,
    /// under the line; wait on the ramp = on the ramp behind the kid; follow the chair = where the chairs swing round
    /// the bull wheel. Little gets 2 (clear / stop), Big 4. A wrong spot is explained and removed; Little then gets the
    /// clear spot pointed out, Big after <see cref="LiftOffRules.BigHintSeconds"/>. The camera widens to show them all.
    /// </summary>
    public partial class LiftOffLesson
    {
        readonly Dictionary<string, FallTarget> clearSpots = new Dictionary<string, FallTarget>();

        /// <summary>World place of each "where now?" option.</summary>
        public static Vector3 ClearOptionSpot(string id)
        {
            switch (id)
            {
                case LiftOffRules.MoveClear: return LiftTopGeo.ClearSpot;
                case LiftOffRules.StopBottom: return LiftTopGeo.BottomSpot + new Vector3(0, 0, -1.4f);
                case LiftOffRules.WaitRamp: return new Vector3(LiftTopGeo.KidX, LiftTopGeo.GroundY(-3.0f), -3.0f);
                default: return new Vector3(LiftTopGeo.DownX * 0.5f, LiftTopGeo.YardY, -11f);   // round the bull wheel with the chairs
            }
        }

        void SpawnClearSpots()
        {
            RemoveClearSpots();
            var ids = new List<string> { LiftOffRules.MoveClear };
            ids.AddRange(LiftOffRules.Decoys(LiftOffStep.Clear, Tier));
            foreach (var id in ids)
            {
                Vector3 p = ClearOptionSpot(id);
                var rot = id == LiftOffRules.WaitRamp ? Quaternion.Euler(-LiftTopGeo.RampPitchDeg, 0, 0) : Quaternion.identity;
                var t = FallTarget.Disc(id, p, rot, 1.1f, c => FlatMat(c, 0.3f));
                if (ActiveProfile.TextOn)
                {
                    var label = UiText.World(t.transform, Loc.Get(LiftOffRules.OptionKey(id)), 0.2f, Color.white, new Vector2(0.5f, 0f));
                    UiText.Outline(label, Color.black, 0.25f);
                    label.transform.localPosition = new Vector3(0, 1.05f, 0);
                    label.gameObject.AddComponent<Billboard>();
                }
                clearSpots[id] = t;
            }
        }

        void RemoveClearSpot(string id)
        {
            if (!clearSpots.TryGetValue(id, out var t)) return;
            if (t != null) Destroy(t.gameObject);
            clearSpots.Remove(id);
        }

        void RemoveClearSpots()
        {
            foreach (var t in clearSpots.Values) if (t != null) Destroy(t.gameObject);
            clearSpots.Clear();
        }

        Transform ClearSpotTarget => clearSpots.TryGetValue(LiftOffRules.MoveClear, out var t) && t != null ? t.transform : null;

        /// <summary>The nearest "where now?" spot to a screen tap within tolerance, or null.</summary>
        string ClearSpotAt(Vector2 screen, float tolerance)
        {
            string best = null;
            float bestD = tolerance;
            foreach (var kv in clearSpots)
            {
                if (kv.Value == null) continue;
                float d = kv.Value.ScreenDistance(Cam, screen);
                if (d <= bestD) { bestD = d; best = kv.Key; }
            }
            return best;
        }

        /// <summary>Keeps a world label facing the camera.</summary>
        class Billboard : MonoBehaviour
        {
            void LateUpdate()
            {
                var c = Camera.main;
                if (c != null) transform.rotation = Quaternion.LookRotation(transform.position - c.transform.position);
            }
        }
    }
}
