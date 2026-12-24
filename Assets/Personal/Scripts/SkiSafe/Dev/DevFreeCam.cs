#if !SKISAFE_RELEASE
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace SkiSafe
{
    /// <summary>
    /// TEMPORARY dev free camera, in the editor and local builds, compiled out of the itch.io build (SKISAFE_RELEASE): delete this file before release. F4 on/off; WASD move, E/Q up/down,
    /// Shift faster, right-drag or arrow keys look, wheel zoom. It overrides the main camera after the lesson camera,
    /// which keeps its own state, so turning it off returns to the game's shot.
    /// </summary>
    [DefaultExecutionOrder(ExecOrder.Camera + 100)]
    public class DevFreeCam : MonoBehaviour
    {
        const float Speed = 3f, FastSpeed = 12f, LookPerPixel = 0.15f, KeyLook = 70f;

        Camera cam;
        Vector3 pos, gamePos;
        Quaternion gameRot;
        float yaw, pitch, fov, gameFov;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void AutoCreate()
        {
            var go = new GameObject("[SkiSafe Free Cam]");
            DontDestroyOnLoad(go);
            go.AddComponent<DevFreeCam>();
        }

        void OnEnable() => SceneManager.activeSceneChanged += OnSceneChanged;
        void OnDisable() => SceneManager.activeSceneChanged -= OnSceneChanged;
        void OnSceneChanged(Scene from, Scene to) => cam = null;   // off in a new scene

        void LateUpdate()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.f4Key.wasPressedThisFrame) Toggle();
            if (cam == null) return;

            float dt = GameClock.DeltaTime;
            var look = new Vector2(Axis(kb.rightArrowKey, kb.leftArrowKey), Axis(kb.upArrowKey, kb.downArrowKey)) * (KeyLook * dt);
            var mouse = Mouse.current;
            if (mouse != null)
            {
                if (mouse.rightButton.isPressed) look += mouse.delta.ReadValue() * LookPerPixel;
                float wheel = mouse.scroll.ReadValue().y;
                if (wheel != 0f) fov = Mathf.Clamp(fov - Mathf.Sign(wheel) * 3f, 10f, 100f);
            }
            yaw += look.x;
            pitch = Mathf.Clamp(pitch - look.y, -89f, 89f);
            var rot = Quaternion.Euler(pitch, yaw, 0f);
            var move = rot * new Vector3(Axis(kb.dKey, kb.aKey), 0f, Axis(kb.wKey, kb.sKey)) + Vector3.up * Axis(kb.eKey, kb.qKey);
            pos += move * ((kb.shiftKey.isPressed ? FastSpeed : Speed) * dt);
            cam.transform.SetPositionAndRotation(pos, rot);
            cam.fieldOfView = fov;
        }

        static float Axis(UnityEngine.InputSystem.Controls.KeyControl plus, UnityEngine.InputSystem.Controls.KeyControl minus) =>
            (plus.isPressed ? 1f : 0f) - (minus.isPressed ? 1f : 0f);

        void Toggle()
        {
            if (cam != null)
            {
                cam.transform.SetPositionAndRotation(gamePos, gameRot);
                cam.fieldOfView = gameFov;
                cam = null;
            }
            else
            {
                cam = Camera.main;
                if (cam == null) return;
                pos = gamePos = cam.transform.position;
                gameRot = cam.transform.rotation;
                var e = gameRot.eulerAngles;
                yaw = e.y;
                pitch = Mathf.DeltaAngle(0f, e.x);
                fov = gameFov = cam.fieldOfView;
            }
            Log.Info("dev", "free cam " + (cam != null ? "on" : "off"));
        }
    }
}
#endif
