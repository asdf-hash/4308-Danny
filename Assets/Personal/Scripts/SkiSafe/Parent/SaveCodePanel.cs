using UnityEngine;
using UnityEngine.UI;

namespace SkiSafe
{
    /// <summary>
    /// Parent panel to export the save code (copy) or import one (paste), so progress survives Safari wiping
    /// browser storage or moves to another device. Import replaces every profile on this device.
    /// </summary>
    public class SaveCodePanel : MonoBehaviour
    {
        const string Area = "savecode";

        InputField field;
        Text status;
        System.Action onClosed;
        bool confirmImport;

        public static SaveCodePanel Open(System.Action onClosed = null)
        {
            var canvas = UiKit.Canvas("[SkiSafe Save Code]", 60);
            var p = canvas.gameObject.AddComponent<SaveCodePanel>();
            p.onClosed = onClosed;
            p.Build();
            return p;
        }

        void Build()
        {
            UiKit.Blocker(transform);
            var card = UiKit.Box(transform, "Card", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(960, 1300));
            UiKit.Image(card, UiKit.Card);
            var title = UiKit.Rect(card, "Title", new Vector2(0.05f, 0.88f), new Vector2(0.95f, 0.97f));
            UiKit.Text(title, Loc.Get("settings.savecode"), 60, UiKit.Blue);
            var help = UiKit.Rect(card, "Help", new Vector2(0.06f, 0.74f), new Vector2(0.94f, 0.87f));
            UiKit.Text(help, Loc.Get("settings.savecode.help"), 38, UiKit.Blue);

            var fr = UiKit.Rect(card, "Code", new Vector2(0.06f, 0.42f), new Vector2(0.94f, 0.72f));
            UiKit.Image(fr, new Color(0.9f, 0.93f, 0.97f), null, true);
            var txt = UiKit.Text(fr, "", 30, Color.black, TextAnchor.UpperLeft);
            txt.fontStyle = FontStyle.Normal;
            txt.resizeTextForBestFit = false;
            txt.rectTransform.offsetMin = new Vector2(20, 14);
            txt.rectTransform.offsetMax = new Vector2(-20, -14);
            field = fr.gameObject.AddComponent<InputField>();
            field.textComponent = txt;
            field.lineType = InputField.LineType.MultiLineSubmit;
            field.characterLimit = 0;

            var st = UiKit.Rect(card, "Status", new Vector2(0.06f, 0.33f), new Vector2(0.94f, 0.41f));
            status = UiKit.Text(st, "", 38, UiKit.Blue);

            var row = UiKit.Rect(card, "Buttons", new Vector2(0.06f, 0.18f), new Vector2(0.94f, 0.3f));
            UiKit.Button(UiKit.Cell(row, 0, 2), UiKit.Sky, Loc.Get("settings.savecode.export"), 48, Export);
            UiKit.Button(UiKit.Cell(row, 1, 2), UiKit.Green, Loc.Get("settings.savecode.import"), 48, Import);
            var close = UiKit.Rect(card, "Close", new Vector2(0.3f, 0.04f), new Vector2(0.7f, 0.14f));
            UiKit.Button(close, UiKit.Grey, Loc.Get("ui.close"), 48, Close);
        }

        void Export()
        {
            string code = ProfileStore.Default.ExportCode();
            field.text = code;
            GUIUtility.systemCopyBuffer = code;
            status.color = UiKit.Blue;
            status.text = Loc.Get("settings.savecode.copied");
            Log.Info(Area, "exported " + code.Length + " chars");
            confirmImport = false;
        }

        void Import()
        {
            string code = field.text;
            if (string.IsNullOrWhiteSpace(code)) code = GUIUtility.systemCopyBuffer;
            if (string.IsNullOrWhiteSpace(code)) { Status(Loc.Get("settings.savecode.empty"), true); return; }
            if (!confirmImport)
            {
                confirmImport = true;
                Status(Loc.Get("settings.savecode.confirm"), true);
                return;
            }
            confirmImport = false;
            if (ProfileStore.Default.ImportCode(code.Trim(), out string error))
            {
                var p = ProfileStore.Default.Active;
                if (p != null) Loc.Current = p.Lang;
                Status(Loc.Get("settings.savecode.imported"), false);
            }
            else Status(Loc.Get("settings.savecode.bad") + " (" + error + ")", true);
        }

        void Status(string s, bool bad)
        {
            status.color = bad ? UiKit.Red : UiKit.Green;
            status.text = s;
        }

        void Close()
        {
            Destroy(gameObject);
            onClosed?.Invoke();
        }
    }
}
