using System;
using UnityEngine;

namespace SkiSafe
{
    /// <summary>First parent-gate use on a device that can sign in: PIN with no account, or an account with a password.</summary>
    public static class ParentSetupChoice
    {
        public static void Open(Action onPass, Action onCancel)
        {
            var canvas = UiKit.Canvas("[SkiSafe Parent Setup]", 60);
            var go = canvas.gameObject;
            UiKit.Blocker(go.transform);
            var card = UiKit.Box(go.transform, "Card", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900, 900));
            UiKit.Fit(card);
            UiKit.Panel(card, UiTheme.Purple);
            UiKit.TitleTab(card, Loc.Get("parent.gate.title"), UiTheme.Purple, 600, 120);
            var close = UiKit.Box(card, "Close", new Vector2(1, 1), new Vector2(-30, -30), new Vector2(120, 120));
            UiKit.IconButton(close, UiKit.Red, UiIcon.Close, () => { UnityEngine.Object.Destroy(go); onCancel?.Invoke(); });
            UiKit.Text(UiKit.Rect(card, "Help", new Vector2(0.06f, 0.6f), new Vector2(0.94f, 0.84f)), Loc.Get("parent.choice.help"), 42, UiKit.Ink);
            UiKit.Button(UiKit.Rect(card, "Pin", new Vector2(0.08f, 0.36f), new Vector2(0.92f, 0.52f)), UiKit.Blue,
                Loc.Get("parent.choice.pin"), 46, () => { UnityEngine.Object.Destroy(go); ParentGate.AskPin(onPass, onCancel); }, UiIcon.Lock);
            UiKit.Button(UiKit.Rect(card, "Account", new Vector2(0.08f, 0.14f), new Vector2(0.92f, 0.3f)), UiKit.Green,
                Loc.Get("parent.choice.account"), 46, () => { UnityEngine.Object.Destroy(go); CloudPanel.Open(onCancel, onPass); }, UiIcon.Players);
        }
    }
}
