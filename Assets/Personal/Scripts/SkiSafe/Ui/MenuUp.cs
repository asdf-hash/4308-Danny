using UnityEngine;

namespace SkiSafe
{
    /// <summary>On every menu (title / results cards, grown-up panels): while one is up, no captions are shown.</summary>
    public class MenuUp : MonoBehaviour
    {
        static int open;
        public static bool Any => open > 0;

        /// <summary>Entering play mode without a domain reload keeps statics.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => open = 0;

        public static void Mark(Component menu) => menu.gameObject.AddComponent<MenuUp>();

        void OnEnable() => open++;
        void OnDisable() => open--;
    }
}
