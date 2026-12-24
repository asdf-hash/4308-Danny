using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using SkiSafe.EditorTools;
using UnityEngine;

namespace SkiSafe.Tests
{
    /// <summary>
    /// Look check of a whole lesson run (env SKISAFE_FILM = folder, needs a GPU: <c>Tools/kid/film.sh</c>): whenever a character's
    /// pose has changed enough, photographs kid and instructor from fixed angles around them and counts where the drawn
    /// meshes really cross (limbs vs chair, bar, own body): <see cref="ClipChecks"/> only knows capsules.
    /// Writes one strip per sample + <c>index.txt</c>; <c>Tools/kid/film_sheet.py</c> joins them.
    /// </summary>
    [DefaultExecutionOrder(10001)]
    public class PoseFilm : MonoBehaviour
    {
        const int Size = 360, Every = 6;
        const float PoseStep = 14f;    // degrees (sum of the biggest bone turns) between two pictures
        public static string Folder => System.Environment.GetEnvironmentVariable("SKISAFE_FILM");

        public Transform kid, coach;
        public PhaseLabel phase;
        public string run;

        Camera cam;
        RenderTexture rt;
        readonly List<Quaternion> last = new List<Quaternion>();
        Transform[] bones;
        MeshCross kidCross, coachCross;
        int frame, shots, lastShot = -999;
        StringBuilder index = new StringBuilder();

        public static void Attach(GameObject go, string run, Transform kid, Transform coach, PhaseLabel phase)
        {
            if (string.IsNullOrEmpty(Folder) || kid == null || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            var f = go.AddComponent<PoseFilm>();
            f.run = run; f.kid = kid; f.coach = coach; f.phase = phase;
        }

        void Start()
        {
            Directory.CreateDirectory(Path.Combine(Folder, run));
            cam = new GameObject("Film Camera").AddComponent<Camera>();
            cam.enabled = false;
            cam.fieldOfView = 26f;
            cam.nearClipPlane = 0.3f;
            rt = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            string[] names = { "Bone.002", "Body", "head", "hand.L", "hand_2.L", "fingers.L", "hand.R", "hand_2.R", "fingers.R", "leg.L", "leg.R", "shin.L", "shin.R" };
            bones = new[] { kid, coach }.Where(c => c != null).SelectMany(c => c.GetComponentsInChildren<Transform>().Where(t => names.Contains(t.name))).ToArray();
            kidCross = new MeshCross("kid", kid);
            if (coach != null) coachCross = new MeshCross("coach", coach);
        }

        void LateUpdate()
        {
            if (++frame % Every != 0) return;
            bool changed = last.Count != bones.Length || frame - lastShot > 600;
            for (int i = 0; i < bones.Length && !changed; i++)
                changed = Quaternion.Angle(last[i], Rel(bones[i])) > PoseStep;
            if (!changed) return;
            lastShot = frame;
            last.Clear();
            last.AddRange(bones.Select(Rel));
            string cross = kidCross.Report() + (coachCross != null ? coachCross.Report() : "");
            index.AppendLine(shots.ToString("000") + "\t" + frame + "\t" + phase.Now() + "\t" + cross);
            File.WriteAllText(Path.Combine(Folder, run, "index.txt"), index.ToString());
            Shoot();
            shots++;
        }

        Quaternion Rel(Transform b) => Quaternion.Inverse((b.IsChildOf(kid) ? kid : coach).rotation) * b.rotation;

        void Shoot()
        {
            float side = coach != null ? Mathf.Sign(Vector3.Dot(kid.position - coach.position, kid.right)) : 1f;
            var strip = new Texture2D(Size * 5, Size, TextureFormat.RGB24, false);
            Snap(strip, 0, kid, 35f * side, 8f, 4.4f);
            Snap(strip, 1, kid, 90f * side, 4f, 4.4f);
            Snap(strip, 2, kid, 20f * side, 50f, 4.4f);
            if (coach != null)
            {
                Snap(strip, 3, coach, -35f * side, 8f, 6f);
                Snap(strip, 4, coach, -90f * side, 4f, 6f);
            }
            strip.Apply();
            File.WriteAllBytes(Path.Combine(Folder, run, shots.ToString("000") + ".jpg"), strip.EncodeToJPG(88));
            Destroy(strip);
        }

        void Snap(Texture2D to, int at, Transform who, float yaw, float pitch, float dist)
        {
            float s = who.lossyScale.y;
            Vector3 look = who.position + Vector3.up * (0.82f * s);
            Vector3 dir = Quaternion.AngleAxis(who.eulerAngles.y + yaw, Vector3.up) * Quaternion.Euler(-pitch, 0, 0) * Vector3.forward;
            cam.transform.SetPositionAndRotation(look + dir * dist, Quaternion.LookRotation(-dir));
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            to.ReadPixels(new Rect(0, 0, Size, Size), at * Size, 0);
            RenderTexture.active = null;
            cam.targetTexture = null;
        }

        void OnDestroy()
        {
            if (cam != null) Destroy(cam.gameObject);
            kidCross?.Dispose(); coachCross?.Dispose();
        }
    }
}
