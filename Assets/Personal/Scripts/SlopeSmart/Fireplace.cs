using UnityEngine;

namespace SlopeSmart
{
    /// <summary>Flickers the fire light and makes the flame meshes dance. Lives on the fireplace in the Gear Up room.</summary>
    public class Fireplace : MonoBehaviour
    {
        public Light fireLight;
        public Transform[] flames;
        public float flicker = 0.25f;

        float baseIntensity;
        Vector3[] baseScales;
        Vector3[] basePos;

        void Start()
        {
            if (fireLight != null) baseIntensity = fireLight.intensity;
            if (flames == null) flames = new Transform[0];
            baseScales = new Vector3[flames.Length];
            basePos = new Vector3[flames.Length];
            for (int i = 0; i < flames.Length; i++)
            {
                if (flames[i] == null) continue;
                baseScales[i] = flames[i].localScale;
                basePos[i] = flames[i].localPosition;
            }
        }

        void Update()
        {
            float t = Time.time;
            if (fireLight != null)
            {
                float n = Mathf.PerlinNoise(t * 7f, 0.3f) - 0.5f;
                fireLight.intensity = baseIntensity * (1f + n * 2f * flicker + Mathf.Sin(t * 23f) * 0.04f);
            }
            for (int i = 0; i < flames.Length; i++)
            {
                if (flames[i] == null) continue;
                float n = Mathf.PerlinNoise(t * 5f + i * 3.1f, i * 1.7f);
                float h = 0.75f + n * 0.55f;
                var s = baseScales[i];
                flames[i].localScale = new Vector3(s.x * (1.1f - n * 0.2f), s.y * h, s.z * (1.1f - n * 0.2f));
                flames[i].localPosition = basePos[i] + new Vector3(Mathf.Sin(t * 3f + i) * 0.015f, (h - 1f) * s.y * 0.5f, 0);
                flames[i].localRotation = Quaternion.Euler(0, 0, Mathf.Sin(t * 4f + i * 2f) * 6f);
            }
        }
    }
}
