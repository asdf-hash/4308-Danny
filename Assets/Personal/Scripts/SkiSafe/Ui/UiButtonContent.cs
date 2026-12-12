using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SkiSafe
{
    /// <summary>
    /// Lays out a glossy button's icon and label on its face (above the 3D lip): icon on the left and the label in
    /// the rest, or the icon centred when there is no label (or the label is hidden, e.g. text off). Re-runs when
    /// the button changes size.
    /// </summary>
    public class UiButtonContent : MonoBehaviour
    {
        public TMP_Text Label;
        public Image Icon;
        public bool Round;
        Vector2 lastSize;
        bool lastLabel;

        public static UiButtonContent Attach(RectTransform button, TMP_Text label, UiIcon icon, Color ink, bool round)
        {
            var c = button.gameObject.AddComponent<UiButtonContent>();
            c.Label = label;
            c.Round = round;
            if (icon != UiIcon.None)
            {
                var rt = UiKit.Rect(button, "Icon", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
                c.Icon = rt.gameObject.AddComponent<Image>();
                c.Icon.sprite = UiIcons.Get(icon);
                c.Icon.preserveAspect = true;
                c.Icon.raycastTarget = false;
                c.Icon.color = ink;
            }
            c.Layout();
            return c;
        }

        public void SetIcon(UiIcon icon)
        {
            if (Icon != null) Icon.sprite = UiIcons.Get(icon);
        }

        public void SetInk(Color ink)
        {
            if (Icon != null) Icon.color = ink;
            if (Label != null) Label.color = ink;
        }

        bool LabelShown => Label != null && Label.gameObject.activeSelf && !string.IsNullOrEmpty(Label.text);

        void LateUpdate()
        {
            var size = ((RectTransform)transform).rect.size;
            if (size == lastSize && LabelShown == lastLabel) return;
            Layout();
        }

        public void Layout()
        {
            var rt = (RectTransform)transform;
            Vector2 size = rt.rect.size;
            lastSize = size;
            lastLabel = LabelShown;
            // face area: above the lip and inside the outline
            float lip = Round ? 0 : UiTheme.Lip;
            float faceH = Mathf.Max(10, size.y - lip - 2 * UiTheme.Outline);
            float lift = lip * 0.5f;
            if (Icon != null)
            {
                var irt = Icon.rectTransform;
                float s = LabelShown ? Mathf.Min(faceH * 0.62f, size.x * 0.3f) : Mathf.Min(faceH, size.x) * (Round ? 0.58f : 0.66f);
                irt.sizeDelta = new Vector2(s, s);
                float pad = Mathf.Max(18, faceH * 0.22f);
                irt.anchoredPosition = LabelShown ? new Vector2(-size.x * 0.5f + pad + s * 0.5f, lift) : new Vector2(0, lift);
                if (Label != null)
                {
                    var lrt = Label.rectTransform;
                    lrt.offsetMin = new Vector2(LabelShown ? pad + s + 8 : 18, lip + 6);
                    lrt.offsetMax = new Vector2(-pad * 0.8f, -6);
                }
            }
            else if (Label != null)
            {
                var lrt = Label.rectTransform;
                lrt.offsetMin = new Vector2(20, lip + 6);
                lrt.offsetMax = new Vector2(-20, -6);
            }
        }
    }
}
