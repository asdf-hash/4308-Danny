using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SkiSafe
{
    /// <summary>
    /// Press feel for a button: squashes <see cref="Target"/> on touch and springs back with a little bounce
    /// (unscaled time, so it works while a freeze slows the game), and plays the click. Only touches the scale while
    /// it is moving, so code that animates the same transform later (pulses, pops) is left alone; buttons whose own
    /// scale is animated set <see cref="Target"/> to a child, or <see cref="Squash"/> = false (sound only).
    /// </summary>
    public class UiPress : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public Transform Target;
        public bool Squash = true;
        public bool Sound = true;

        Selectable selectable;
        float scale = 1, velocity;
        bool held, moving;

        public static UiPress Add(GameObject go, Transform target = null)
        {
            var p = go.GetComponent<UiPress>() ?? go.AddComponent<UiPress>();
            p.Target = target != null ? target : go.transform;
            return p;
        }

        void Awake()
        {
            selectable = GetComponent<Selectable>();
            if (Target == null) Target = transform;
        }

        bool Interactable => selectable == null || selectable.IsInteractable();

        public void OnPointerDown(PointerEventData e)
        {
            if (!Interactable) return;
            held = true;
            moving = true;
            if (Sound) UiClick.Play();
        }

        public void OnPointerUp(PointerEventData e) => held = false;
        public void OnPointerExit(PointerEventData e) => held = false;

        void OnDisable()
        {
            if (moving && Squash && Target != null) Target.localScale = Vector3.one;
            held = moving = false;
            scale = 1; velocity = 0;
        }

        void Update()
        {
            if (!moving || !Squash || Target == null) return;
            float goal = held ? UiTheme.PressScale : 1f;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);
            float acc = UiTheme.PressSpring * (goal - scale) - UiTheme.PressDamping * velocity;
            velocity += acc * dt;
            scale += velocity * dt;
            if (!held && Mathf.Abs(scale - 1) < 0.002f && Mathf.Abs(velocity) < 0.02f)
            {
                scale = 1; velocity = 0; moving = false;
            }
            // squash: a touch wider than tall, like a soft rubber button
            float sx = 1 + (scale - 1) * 0.6f, sy = scale;
            Target.localScale = new Vector3(sx, sy, 1);
        }
    }
}
