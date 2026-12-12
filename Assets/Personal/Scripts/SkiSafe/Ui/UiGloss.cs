using UnityEngine;
using UnityEngine.UI;

namespace SkiSafe
{
    public enum UiGlossKind { Button, Disc }

    /// <summary>
    /// Remembers which glossy sprite and colour an Image wears, so code can recolour a button (right/wrong/cue
    /// states, selected choice) without tinting: the sprite is swapped for the cached one in the new colour.
    /// </summary>
    public class UiGloss : MonoBehaviour
    {
        public UiGlossKind Kind;
        public Color Color;
        Image image;

        public static UiGloss Apply(Image img, UiGlossKind kind, Color c)
        {
            var g = img.GetComponent<UiGloss>() ?? img.gameObject.AddComponent<UiGloss>();
            g.image = img;
            g.Kind = kind;
            g.Set(c);
            return g;
        }

        public void Set(Color c)
        {
            Color = c;
            if (image == null) image = GetComponent<Image>();
            if (image == null) return;
            if (Kind == UiGlossKind.Disc)
            {
                image.sprite = UiSprites.Disc(c);
                image.type = Image.Type.Simple;
                image.preserveAspect = true;
            }
            else
            {
                image.sprite = UiSprites.Button(c);
                image.type = Image.Type.Sliced;
                image.preserveAspect = false;
            }
            image.color = Color.white;
            var label = GetComponentInChildren<UiButtonContent>();
            if (label != null) label.SetInk(UiTheme.LabelOn(c));
        }
    }
}
