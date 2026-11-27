using UnityEngine;

namespace RobotHub
{
    public sealed partial class HubShell
    {
        static readonly Color PageColor = new Color32(14, 21, 30, 255);
        static readonly Color PanelColor = new Color32(23, 34, 46, 255);
        static readonly Color InsetColor = new Color32(17, 26, 36, 255);
        static readonly Color RuleColor = new Color32(49, 66, 82, 255);
        const float PageInset = 18;
        const float ButtonHeight = 38;
        const float ScrollbarSpace = 23;

        GUIStyle title, subtitle, body, caption, button, primaryButton, stopButton, field, textArea, toggle;
        float uiWidth, uiHeight, contentWidth;
        Vector2 scroll, contextScroll, statusScroll, dialogueScroll, detailScroll, noticeScroll;
        Vector2 voiceStatusScroll, inputStatusScroll, stopStatusScroll;
        object displayedSession;
        (bool settings, string robot, string app, Backend? backend) displayedPage;
        float FormWidth => Mathf.Min(contentWidth, 580);

        void InitializeLayout()
        {
            title = TextStyle(30, new Color32(241, 247, 252, 255), FontStyle.Bold);
            subtitle = TextStyle(21, new Color32(231, 240, 248, 255), FontStyle.Bold);
            body = TextStyle(16, new Color32(220, 230, 239, 255));
            caption = TextStyle(14, new Color32(168, 191, 209, 255));
            button = ButtonStyle(new Color32(36, 51, 66, 255), new Color32(51, 72, 91, 255), new Color32(40, 106, 118, 255));
            primaryButton = ButtonStyle(new Color32(26, 99, 101, 255), new Color32(31, 118, 120, 255), new Color32(33, 135, 137, 255));
            stopButton = ButtonStyle(new Color32(161, 46, 58, 255), new Color32(186, 52, 66, 255), new Color32(202, 59, 73, 255));
            field = new GUIStyle(GUI.skin.textField) { fontSize = 16, padding = new RectOffset(8, 8, 6, 6) };
            textArea = new GUIStyle(GUI.skin.textArea) { fontSize = 16, padding = new RectOffset(8, 8, 6, 6) };
            toggle = new GUIStyle(GUI.skin.toggle) { fontSize = 16, wordWrap = true, padding = new RectOffset(22, 4, 5, 5) };
        }

        static GUIStyle TextStyle(int size, Color color, FontStyle weight = FontStyle.Normal)
        {
            var style = new GUIStyle(GUI.skin.label) { fontSize = size, fontStyle = weight, wordWrap = true, clipping = TextClipping.Clip };
            style.normal.textColor = color;
            return style;
        }

        static GUIStyle ButtonStyle(Color normal, Color hover, Color active)
        {
            var style = new GUIStyle(GUI.skin.button) {
                fontSize = 16, wordWrap = true, clipping = TextClipping.Clip,
                border = new RectOffset(5, 5, 5, 5), padding = new RectOffset(12, 12, 4, 4),
                margin = new RectOffset(0, 8, 3, 3), stretchWidth = false
            };
            style.normal.background = ButtonBackground(normal);
            style.hover.background = style.focused.background = ButtonBackground(hover);
            style.active.background = style.onNormal.background = style.onFocused.background = ButtonBackground(active);
            style.onHover.background = style.onActive.background = style.active.background;
            style.normal.textColor = style.hover.textColor = style.focused.textColor = style.active.textColor = Color.white;
            style.onNormal.textColor = style.onHover.textColor = style.onFocused.textColor = style.onActive.textColor = Color.white;
            return style;
        }

        static Texture2D ButtonBackground(Color color)
        {
            const int size = 12;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int edgeX = Mathf.Min(x, size - 1 - x);
                    int edgeY = Mathf.Min(y, size - 1 - y);
                    pixels[y * size + x] = edgeX + edgeY < 2 ? Color.clear :
                        edgeX == 0 || edgeY == 0 ? Color.Lerp(color, Color.white, .16f) : color;
                }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            return texture;
        }

        static void Fill(Rect rect, Color color)
        {
            var previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }

        Rect PageRect(float maxWidth)
        {
            float width = Mathf.Min(uiWidth - 40, maxWidth);
            return new Rect((uiWidth - width) / 2, 18, width, uiHeight - 36);
        }

        void BeginPanel(Rect rect)
        {
            Fill(rect, PanelColor);
            Fill(new Rect(rect.x, rect.y, rect.width, 1), RuleColor);
            contentWidth = rect.width - 2 * PageInset - ScrollbarSpace;
            GUILayout.BeginArea(new Rect(rect.x + PageInset, rect.y + 12, rect.width - 2 * PageInset, rect.height - 24));
        }

        void BeginPageScroll()
        {
            scroll = GUILayout.BeginScrollView(scroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar);
            GUILayout.BeginVertical(GUILayout.Width(contentWidth));
        }

        static void EndPageScroll()
        {
            GUILayout.EndVertical();
            GUILayout.EndScrollView();
        }

        void PageHeading(string heading)
        {
            GUILayout.Label(heading, subtitle);
            GUILayout.Space(4);
        }

        bool ActionButton(string label, float width = 0, GUIStyle style = null, float height = ButtonHeight)
        {
            style = style ?? button;
            if (width <= 0) width = Mathf.Ceil(style.CalcSize(new GUIContent(label)).x) + 4;
            return GUILayout.Button(label, style, GUILayout.Width(Mathf.Clamp(width, 72, contentWidth)), GUILayout.Height(height));
        }

        int ChoiceGrid(int selected, string[] labels, int columns, float width, float rowHeight = ButtonHeight)
        {
            return GUILayout.SelectionGrid(selected, labels, columns, button,
                GUILayout.Width(Mathf.Min(width, contentWidth)), GUILayout.Height(rowHeight * ((labels.Length + columns - 1) / columns)));
        }

        bool CheckBox(bool value, string label)
        {
            return GUILayout.Toggle(value, label, toggle, GUILayout.Width(contentWidth), GUILayout.MinHeight(30));
        }

        string TextField(string value, int maxLength, float width = 0) =>
            GUILayout.TextField(value, maxLength, field, GUILayout.Width(width > 0 ? width : FormWidth), GUILayout.Height(ButtonHeight));

        string PasswordField(string value) =>
            GUILayout.PasswordField(value, '*', 4096, field, GUILayout.Width(FormWidth), GUILayout.Height(34));

        static string Lines(params string[] text) => string.Join("\n", System.Array.FindAll(text, part => !string.IsNullOrEmpty(part)));

        void StatusPanel(ref Vector2 position, string text, float height)
        {
            var rect = GUILayoutUtility.GetRect(0, height, GUILayout.ExpandWidth(true));
            StatusPanel(rect, ref position, text);
        }

        void StatusPanel(Rect rect, ref Vector2 position, string text)
        {
            if (Event.current.type == EventType.Layout)
            {
                GUI.BeginScrollView(Rect.zero, position, Rect.zero);
                GUI.EndScrollView();
                return;
            }
            if (rect.width <= 13 || rect.height <= 10) return;
            Fill(rect, InsetColor);
            Fill(new Rect(rect.x, rect.y, 2, rect.height), RuleColor);
            var viewport = new Rect(rect.x + 8, rect.y + 5, rect.width - 13, rect.height - 10);
            float width = Mathf.Max(1, viewport.width - ScrollbarSpace);
            var message = new GUIContent(text ?? "");
            float height = body.CalcHeight(message, width);
            position.y = Mathf.Clamp(position.y, 0, Mathf.Max(0, height - viewport.height));
            bool controlsEnabled = GUI.enabled;
            GUI.enabled = true;
            position = GUI.BeginScrollView(viewport, position, new Rect(0, 0, width, height));
            GUI.Label(new Rect(0, 0, width, height), message, body);
            GUI.EndScrollView();
            GUI.enabled = controlsEnabled;
        }

        void ResetPageScroll()
        {
            var page = (showSettings, navigation?.Robot?.Id, navigation?.Application?.Id, (Backend?)navigation?.Backend);
            if (ReferenceEquals(displayedSession, coordinator.Active) && displayedPage == page) return;
            displayedSession = coordinator.Active;
            displayedPage = page;
            scroll = contextScroll = statusScroll = dialogueScroll = detailScroll = noticeScroll = Vector2.zero;
            voiceStatusScroll = inputStatusScroll = stopStatusScroll = Vector2.zero;
        }
    }
}
