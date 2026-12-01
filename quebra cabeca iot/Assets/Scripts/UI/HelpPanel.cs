using UnityEngine;

namespace IoTLab
{
    /// <summary>
    /// Draws the help panel: the step number, its title, what to do, what the lab highlights and what is still missing,
    /// with buttons to go back, go forward and close. It reads everything from <see cref="HelpManager"/>.
    /// Like the rest of the interface it uses immediate-mode GUI with sizes that follow the screen height.
    /// Button clicks are not applied inside OnGUI. They are saved and applied by <see cref="ApplyRequests"/>, which the
    /// interface calls from Update, so the panel never changes its own controls in the middle of a GUI pass.
    /// </summary>
    public sealed class HelpPanel
    {
        private enum Request
        {
            None,
            Previous,
            Next,
            Close
        }

        private static readonly Color DoneColor = new Color(0.5f, 1f, 0.55f);
        private static readonly Color StatusColor = new Color(1f, 0.85f, 0.4f);
        private static readonly Color TextColor = new Color(1f, 1f, 1f, 0.95f);
        private static readonly Color FeedbackColor = new Color(0.6f, 0.82f, 1f);
        private static readonly Color PendingColor = new Color(1f, 0.88f, 0.5f);

        private readonly HelpManager help;
        private Request request;
        private Rect lastRect;

        private GUIStyle headerStyle;
        private GUIStyle titleStyle;
        private GUIStyle bodyStyle;
        private GUIStyle buttonStyle;
        private int styleHeight;

        public HelpPanel(HelpManager help)
        {
            this.help = help;
        }

        /// <summary>True when the GUI point (origin at the top left) is over the panel as it was last drawn.</summary>
        public bool Contains(Vector2 guiPoint)
        {
            return help.IsOpen && lastRect.Contains(guiPoint);
        }

        /// <summary>Applies what the user clicked in the last GUI pass. Call it from Update.</summary>
        public void ApplyRequests()
        {
            Request pending = request;
            request = Request.None;
            switch (pending)
            {
                case Request.Previous: help.Previous(); break;
                case Request.Next: help.Next(); break;
                case Request.Close: help.Close(); break;
            }
        }

        /// <summary>Draws the panel on the left of the screen, under <paramref name="top"/>. Call it from OnGUI.</summary>
        public void Draw(float margin, float top)
        {
            if (!help.IsOpen)
            {
                lastRect = Rect.zero;
                return;
            }

            EnsureStyles();
            float width = Mathf.Max(Screen.width * 0.3f, 300f);
            float innerWidth = width - margin * 2f;
            float maxHeight = Mathf.Max(Screen.height - top - margin * 2f - Screen.height * 0.06f, 100f);
            float height = Mathf.Min(Layout(innerWidth, false) + margin * 2f, maxHeight);

            lastRect = new Rect(margin, top, width, height);
            Color previous = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.78f);
            GUI.DrawTexture(lastRect, Texture2D.whiteTexture);
            GUI.color = previous;

            GUI.BeginGroup(new Rect(lastRect.x + margin, lastRect.y + margin, innerWidth, height - margin * 2f));
            Layout(innerWidth, true);
            GUI.EndGroup();
        }

        /// <summary>Measures the panel content and, when asked, draws it. Both passes follow the same steps.</summary>
        private float Layout(float width, bool draw)
        {
            float gap = Screen.height * 0.008f;
            float buttonHeight = Screen.height * 0.045f;
            float y = 0f;

            // Header: "Ajuda | Etapa 2 de 7" and the close button.
            float closeWidth = Mathf.Max(Screen.width * 0.07f, 70f);
            if (draw)
            {
                GUI.Label(new Rect(0f, y, width - closeWidth, buttonHeight),
                    $"Ajuda  |  Etapa {help.CurrentIndex + 1} de {HelpManager.Steps.Count}", headerStyle);
                if (GUI.Button(new Rect(width - closeWidth, y, closeWidth, buttonHeight), "Fechar", buttonStyle))
                    request = Request.Close;
            }
            y += buttonHeight + gap;

            HelpStep step = help.Current;
            y = Text(step.Title, titleStyle, Color.white, FontStyle.Bold, y, width, gap, draw);

            string status = help.Status;
            if (status != null)
                y = Text(status, bodyStyle, help.CurrentDone ? DoneColor : StatusColor, FontStyle.Bold, y, width, gap, draw);

            y = Text(step.Instruction, bodyStyle, TextColor, FontStyle.Normal, y, width, gap, draw);
            y = Text(step.Feedback, bodyStyle, FeedbackColor, FontStyle.Italic, y, width, gap, draw);

            System.Collections.Generic.IReadOnlyList<string> pending = help.Pending;
            if (pending.Count > 0)
            {
                string title = help.Current.Kind == HelpStepKind.Verify ? "Problemas encontrados:" : "Falta fazer:";
                y = Text(title, bodyStyle, PendingColor, FontStyle.Bold, y, width, gap, draw);
                foreach (string line in pending)
                    y = Text("• " + line, bodyStyle, PendingColor, FontStyle.Normal, y, width, gap, draw);
            }

            // Navigation.
            float half = (width - gap) * 0.5f;
            if (draw)
            {
                bool previousGui = GUI.enabled;
                GUI.enabled = help.HasPrevious;
                if (GUI.Button(new Rect(0f, y, half, buttonHeight), "< Anterior", buttonStyle)) request = Request.Previous;
                GUI.enabled = help.HasNext;
                if (GUI.Button(new Rect(half + gap, y, half, buttonHeight), "Próxima >", buttonStyle)) request = Request.Next;
                GUI.enabled = previousGui;
            }
            return y + buttonHeight;
        }

        private float Text(string text, GUIStyle style, Color color, FontStyle fontStyle, float y, float width, float gap, bool draw)
        {
            style.fontStyle = fontStyle;
            style.normal.textColor = color;
            float height = style.CalcHeight(new GUIContent(text), width);
            if (draw) GUI.Label(new Rect(0f, y, width, height), text, style);
            return y + height + gap;
        }

        private void EnsureStyles()
        {
            if (bodyStyle != null && styleHeight == Screen.height) return;
            styleHeight = Screen.height;

            headerStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleLeft,
                fontSize = Mathf.Max(12, Mathf.RoundToInt(Screen.height * 0.021f)),
                fontStyle = FontStyle.Bold
            };
            headerStyle.normal.textColor = new Color(1f, 0.82f, 0.25f);

            titleStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.UpperLeft,
                wordWrap = true,
                fontSize = Mathf.Max(15, Mathf.RoundToInt(Screen.height * 0.03f))
            };

            bodyStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.UpperLeft,
                wordWrap = true,
                fontSize = Mathf.Max(12, Mathf.RoundToInt(Screen.height * 0.022f))
            };

            buttonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = Mathf.Max(12, Mathf.RoundToInt(Screen.height * 0.022f)),
                fontStyle = FontStyle.Bold
            };
        }
    }
}
