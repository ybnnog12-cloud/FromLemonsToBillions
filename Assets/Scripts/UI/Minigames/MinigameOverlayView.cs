using System;
using System.Collections.Generic;
using Lemons.Core.Minigames;
using UnityEngine;
using UnityEngine.UIElements;

namespace Lemons.UI
{
    /// <summary>
    /// Tablero de los minijuegos 2-6 (§7): un cuadrado dibujado con Painter2D sobre la vista 3D, con un cursor que se
    /// mueve con el ratón o con el stick. Vista pasiva: dibuja el minijuego que le pasan y traduce la pantalla a
    /// coordenadas del tablero (0-1, y hacia abajo); la capa de juego decide qué hacer con ellas.
    /// </summary>
    public sealed class MinigameOverlayView
    {
        public readonly VisualElement Root;
        private readonly VisualElement board;
        private readonly Label title, hint, footer, feedback;
        private readonly List<Label> boardLabels = new List<Label>();

        private IManualMinigame game;
        private string businessId;
        private Vector2 cursor = new Vector2(0.5f, 0.5f);
        private string[] tacoNames = Array.Empty<string>();
        private string serveText = "";
        private float timeLeft01 = 1;

        // Colores del tablero (paleta del juego: tonos limpios y alegres).
        private static readonly Color Ink = new Color(0.17f, 0.15f, 0.2f);
        private static readonly Color Paper = new Color(1f, 0.98f, 0.92f);
        private static readonly Color Good = new Color(0.36f, 0.78f, 0.42f);
        private static readonly Color Bad = new Color(0.9f, 0.35f, 0.3f);
        private static readonly Color[] IngredientColors =
        {
            new Color(0.96f, 0.85f, 0.55f), // tortilla
            new Color(0.62f, 0.3f, 0.2f),   // carne
            new Color(0.93f, 0.9f, 0.95f),  // cebolla
            new Color(0.35f, 0.7f, 0.3f),   // cilantro
            new Color(0.86f, 0.2f, 0.18f),  // salsa
            new Color(1f, 0.8f, 0.25f),     // queso
        };

        public MinigameOverlayView(VisualElement root)
        {
            Root = new VisualElement { name = "mg2" };
            Root.pickingMode = PickingMode.Ignore;
            root.Add(Root);
            var window = new VisualElement { name = "mg2-window" };
            window.pickingMode = PickingMode.Ignore;
            Root.Add(window);
            title = new Label { name = "mg2-title" };
            window.Add(title);
            board = new VisualElement { name = "mg2-board" };
            board.pickingMode = PickingMode.Ignore;
            board.generateVisualContent += Draw;
            window.Add(board);
            feedback = new Label { name = "mg2-feedback" };
            board.Add(feedback);
            hint = new Label { name = "mg2-hint" };
            window.Add(hint);
            footer = new Label { name = "mg2-footer" };
            window.Add(footer);
            Root.style.display = DisplayStyle.None;
        }

        public bool Visible => Root.style.display == DisplayStyle.Flex;

        public void Show(bool visible)
        {
            Root.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (!visible) SetGame(null, null);
        }

        /// <summary>Cambia el minijuego que se dibuja (null = esperando cliente).</summary>
        public void SetGame(string business, IManualMinigame round, string[] tacoIngredientNames = null, string serveLabel = null)
        {
            businessId = business;
            game = round;
            if (tacoIngredientNames != null) tacoNames = tacoIngredientNames;
            if (serveLabel != null) serveText = serveLabel;
            foreach (var l in boardLabels) l.RemoveFromHierarchy();
            boardLabels.Clear();
            feedback.text = "";
            if (round is TacosMinigame t)
            {
                for (int i = 0; i < tacoNames.Length; i++)
                {
                    var r = TacoBin(i);
                    BoardLabel(tacoNames[i], r, "mg2-bin-label");
                }
                for (int i = 0; i < t.Order.Count; i++) BoardLabel(IngredientName(t.Order[i]), OrderChip(i, t.Order.Count), "mg2-chip-label");
            }
            else if (round is LatteMinigame)
            {
                BoardLabel(serveText, LatteServeButton, "mg2-bin-label");
            }
            board.MarkDirtyRepaint();
        }

        private string IngredientName(string id)
        {
            int i = IngredientIndex(id);
            return i >= 0 && i < tacoNames.Length ? tacoNames[i] : id;
        }

        private int ingredientsCount;
        private string[] ingredientIds = Array.Empty<string>();

        /// <summary>Ingredientes en el orden de los cubos (los de minigames.json).</summary>
        public void SetIngredients(IReadOnlyList<string> ids)
        {
            ingredientIds = new string[ids.Count];
            for (int i = 0; i < ids.Count; i++) ingredientIds[i] = ids[i];
            ingredientsCount = ids.Count;
        }

        private int IngredientIndex(string id) => Array.IndexOf(ingredientIds, id);

        private void BoardLabel(string text, Rect uv, string cls)
        {
            var l = new Label(text);
            l.AddToClassList(cls);
            l.pickingMode = PickingMode.Ignore;
            l.style.position = Position.Absolute;
            l.style.left = Length.Percent(uv.x * 100);
            l.style.top = Length.Percent(uv.y * 100);
            l.style.width = Length.Percent(uv.width * 100);
            l.style.height = Length.Percent(uv.height * 100);
            board.Add(l);
            boardLabels.Add(l);
        }

        public void SetTexts(string titleText, string hintText, string footerText)
        {
            title.text = titleText;
            hint.text = hintText;
            footer.text = footerText;
        }

        /// <summary>Texto breve sobre el tablero (acierto, fallo...).</summary>
        public void SetFeedback(string text, bool good)
        {
            feedback.text = text ?? "";
            feedback.EnableInClassList("good", good);
            feedback.EnableInClassList("bad", !good);
        }

        public void SetCursor(Vector2 uv, float timeLeft)
        {
            cursor = uv;
            timeLeft01 = Mathf.Clamp01(timeLeft);
            board.MarkDirtyRepaint();
        }

        /// <summary>Pasa un punto de la pantalla (píxeles, origen abajo a la izquierda) al tablero.</summary>
        public bool ScreenToBoard(Vector2 screen, out Vector2 uv)
        {
            uv = default;
            if (board.panel == null) return false;
            var size = board.layout.size;
            if (size.x <= 1 || size.y <= 1) return false;
            var panelPos = RuntimePanelUtils.ScreenToPanel(board.panel, new Vector2(screen.x, Screen.height - screen.y));
            var local = board.WorldToLocal(panelPos);
            uv = new Vector2(local.x / size.x, local.y / size.y);
            return true;
        }

        // ------------------------------------------------------------------ distribución (compartida con el juego)

        /// <summary>Cubo de ingrediente i (3 por fila, abajo).</summary>
        public static Rect TacoBin(int i)
        {
            int col = i % 3, row = i / 3;
            return new Rect(0.05f + col * 0.31f, 0.56f + row * 0.21f, 0.28f, 0.18f);
        }

        private static Rect OrderChip(int i, int count)
        {
            float w = 0.9f / Mathf.Max(1, count);
            return new Rect(0.05f + i * w, 0.04f, w - 0.02f, 0.1f);
        }

        public static int TacoBinAt(Vector2 uv, int count)
        {
            for (int i = 0; i < count; i++) if (TacoBin(i).Contains(uv)) return i;
            return -1;
        }

        public static readonly Rect LatteServeButton = new Rect(0.68f, 0.86f, 0.3f, 0.11f);

        /// <summary>Esquinas de la sábana: arriba izq., arriba der., abajo izq., abajo der.</summary>
        public static Vector2 HotelCorner(int i) => new Vector2(i % 2 == 0 ? 0.18f : 0.82f, i < 2 ? 0.3f : 0.9f);
        public static Vector2 HotelOutward(int i) => new Vector2(i % 2 == 0 ? -1 : 1, i < 2 ? -1 : 1).normalized;

        // ------------------------------------------------------------------ dibujo

        private void Draw(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D;
            float w = board.layout.width, h = board.layout.height;
            if (w <= 1 || h <= 1) return;
            RoundRect(p, new Rect(0, 0, w, h), 18, Paper, Ink, 3);

            switch (game)
            {
                case TacosMinigame t: DrawTacos(p, t, w, h); break;
                case CarWashMinigame c: DrawWash(p, c, w, h); break;
                case LatteMinigame l: DrawLatte(p, l, w, h); break;
                case GymMinigame g: DrawGym(p, g, w, h); break;
                case HotelMinigame ho: DrawHotel(p, ho, w, h); break;
            }

            if (game != null)
            {
                // Tiempo que queda.
                var bar = new Rect(w * 0.05f, h - 10, w * 0.9f, 5);
                Box(p, bar, new Color(0, 0, 0, 0.12f));
                Box(p, new Rect(bar.x, bar.y, bar.width * timeLeft01, bar.height), timeLeft01 > 0.25f ? Good : Bad);
                // Cursor.
                var c = new Vector2(cursor.x * w, cursor.y * h);
                Circle(p, c, 9, null, Ink, 3);
                Circle(p, c, 3, Ink, null, 0);
            }
        }

        private void DrawTacos(Painter2D p, TacosMinigame t, float w, float h)
        {
            // Comanda.
            for (int i = 0; i < t.Order.Count; i++)
            {
                var r = Scale(OrderChip(i, t.Order.Count), w, h);
                int k = IngredientIndex(t.Order[i]);
                Color col = k >= 0 ? IngredientColors[k % IngredientColors.Length] : Color.gray;
                if (i < t.Next) col = Color.Lerp(col, Good, 0.6f);
                if (i == t.Next) r.y -= Mathf.Abs(Mathf.Sin(Time.unscaledTime * 7f)) * 5f; // el siguiente da saltitos
                RoundRect(p, r, 8, col, Ink, i == t.Next ? 4 : 2);
            }
            // El taco que se va montando: capas de colores.
            var center = new Vector2(w * 0.5f, h * 0.36f);
            for (int i = 0; i < t.Next; i++)
            {
                int k = IngredientIndex(t.Order[i]);
                Color col = k >= 0 ? IngredientColors[k % IngredientColors.Length] : Color.gray;
                float r = i == 0 ? w * 0.2f : w * (0.17f - i * 0.012f);
                HalfDisc(p, center + Vector2.up * (-i * 5), r, col, Ink, 2);
            }
            if (t.Next == 0) HalfDisc(p, center, w * 0.2f, new Color(0, 0, 0, 0.06f), new Color(0, 0, 0, 0.25f), 2);
            // Cubos.
            for (int i = 0; i < ingredientsCount; i++)
            {
                var r = Scale(TacoBin(i), w, h);
                bool hover = TacoBin(i).Contains(cursor);
                var col = IngredientColors[i % IngredientColors.Length];
                if (hover) { float g = 3f + Mathf.Sin(Time.unscaledTime * 10f) * 2f; r = new Rect(r.x - g, r.y - g, r.width + 2 * g, r.height + 2 * g); }
                RoundRect(p, r, 12, hover ? Color.Lerp(col, Color.white, 0.3f) : col, Ink, hover ? 4 : 2);
            }
        }

        private void DrawWash(Painter2D p, CarWashMinigame c, float w, float h)
        {
            // Silueta del coche de perfil.
            var body = new Color(0.36f, 0.62f, 0.9f);
            RoundRect(p, new Rect(w * 0.06f, h * 0.38f, w * 0.88f, h * 0.32f), 26, body, Ink, 3);
            RoundRect(p, new Rect(w * 0.24f, h * 0.18f, w * 0.5f, h * 0.24f), 30, body, Ink, 3);
            RoundRect(p, new Rect(w * 0.3f, h * 0.22f, w * 0.17f, h * 0.15f), 10, new Color(0.8f, 0.92f, 1f), Ink, 2);
            RoundRect(p, new Rect(w * 0.51f, h * 0.22f, w * 0.17f, h * 0.15f), 10, new Color(0.8f, 0.92f, 1f), Ink, 2);
            Circle(p, new Vector2(w * 0.27f, h * 0.72f), w * 0.085f, new Color(0.2f, 0.2f, 0.22f), Ink, 3);
            Circle(p, new Vector2(w * 0.73f, h * 0.72f), w * 0.085f, new Color(0.2f, 0.2f, 0.22f), Ink, 3);
            // Manchas, espuma y brillo.
            int n = c.Size;
            float cw = w / n, ch = h / n;
            for (int x = 0; x < n; x++)
                for (int y = 0; y < n; y++)
                {
                    byte cell = c.Cell(x, y);
                    if (cell == 0) continue;
                    var at = new Vector2((x + 0.5f) * cw, (y + 0.5f) * ch);
                    if (cell == 1) Circle(p, at, cw * 0.62f, new Color(0.45f, 0.32f, 0.18f, 0.85f), null, 0);
                    else if (cell == 2) Circle(p, at, cw * 0.6f, new Color(1, 1, 1, 0.92f), new Color(0.75f, 0.85f, 0.95f), 1);
                    else Circle(p, at, cw * 0.18f, new Color(1, 1, 1, 0.8f), null, 0);
                }
            // Herramienta: esponja amarilla o chorro de agua.
            var tool = new Vector2(cursor.x * w, cursor.y * h);
            float wob = Mathf.Sin(Time.unscaledTime * 18f) * 3f;
            tool.x += wob;
            if (c.Phase == WashPhase.Soap) RoundRect(p, new Rect(tool.x - 16, tool.y - 11, 32, 22), 6, new Color(1f, 0.86f, 0.3f, 0.9f), Ink, 2);
            else Circle(p, tool, 16, new Color(0.5f, 0.8f, 1f, 0.6f), new Color(0.2f, 0.5f, 0.9f), 2);
        }

        private void DrawLatte(Painter2D p, LatteMinigame l, float w, float h)
        {
            var center = new Vector2(w * 0.5f, h * 0.48f);
            Circle(p, center, w * 0.46f, new Color(0.95f, 0.95f, 0.97f), Ink, 3);
            Circle(p, center, w * 0.4f, new Color(0.55f, 0.36f, 0.22f), Ink, 2);
            Circle(p, center, w * 0.36f, new Color(0.84f, 0.68f, 0.5f), null, 0);
            // Vapor que sube del café.
            for (int i = 0; i < 3; i++)
            {
                float k = Mathf.Repeat(Time.unscaledTime * 0.5f + i / 3f, 1f);
                var at = center + new Vector2((i - 1) * w * 0.12f + Mathf.Sin(k * 6f + i) * 6f, -w * 0.42f - k * h * 0.06f);
                Circle(p, at, 5 + k * 6, new Color(1, 1, 1, 0.35f * (1 - k)), null, 0);
            }
            // Plantilla: puntos tenues.
            foreach (var pt in l.Template) Circle(p, new Vector2((float)pt.x * w, (float)pt.y * h), 2.5f, new Color(0.45f, 0.28f, 0.16f, 0.45f), null, 0);
            // Lo dibujado: leche blanca.
            var d = l.Drawn;
            if (d.Count > 1)
            {
                p.strokeColor = new Color(1f, 0.98f, 0.94f);
                p.lineWidth = 9;
                p.lineCap = LineCap.Round;
                p.lineJoin = LineJoin.Round;
                p.BeginPath();
                p.MoveTo(new Vector2((float)d[0].x * w, (float)d[0].y * h));
                for (int i = 1; i < d.Count; i++) p.LineTo(new Vector2((float)d[i].x * w, (float)d[i].y * h));
                p.Stroke();
            }
            bool hover = LatteServeButton.Contains(cursor);
            RoundRect(p, Scale(LatteServeButton, w, h), 10, hover ? new Color(1f, 0.82f, 0.24f) : new Color(1f, 0.91f, 0.45f), Ink, hover ? 4 : 2);
        }

        private void DrawGym(Painter2D p, GymMinigame g, float w, float h)
        {
            var center = new Vector2(w * 0.5f, h * 0.56f);
            float r = w * 0.34f;
            Circle(p, center, r, new Color(0.93f, 0.9f, 0.98f), Ink, 3);
            // Sector bueno (0 arriba, sentido horario).
            float a0 = ((float)(g.Target - g.TargetWidth / 2)) * 360f - 90f, a1 = ((float)(g.Target + g.TargetWidth / 2)) * 360f - 90f;
            p.fillColor = Good;
            p.BeginPath();
            p.MoveTo(center);
            p.Arc(center, r - 3, Angle.Degrees(a0), Angle.Degrees(a1));
            p.ClosePath();
            p.Fill();
            // Aguja.
            float a = (float)g.Pointer * Mathf.PI * 2 - Mathf.PI / 2;
            var tip = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (r - 8);
            p.strokeColor = Ink;
            p.lineWidth = 6;
            p.lineCap = LineCap.Round;
            p.BeginPath();
            p.MoveTo(center);
            p.LineTo(tip);
            p.Stroke();
            Circle(p, center, 10, Ink, null, 0);
            // Intentos.
            for (int i = 0; i < g.Attempts; i++)
            {
                var at = new Vector2(w * 0.5f + (i - (g.Attempts - 1) / 2f) * 30, h * 0.16f);
                Color col = i < g.Attempt ? (i < g.Successes ? Good : Bad) : new Color(0, 0, 0, 0.1f);
                Circle(p, at, 10, col, Ink, 2);
            }
        }

        private void DrawHotel(Painter2D p, HotelMinigame ho, float w, float h)
        {
            // Cama vista desde arriba.
            RoundRect(p, new Rect(w * 0.12f, h * 0.06f, w * 0.76f, h * 0.9f), 12, new Color(0.55f, 0.38f, 0.28f), Ink, 3);
            RoundRect(p, new Rect(w * 0.18f, h * 0.3f, w * 0.64f, h * 0.6f), 8, new Color(0.88f, 0.92f, 1f), Ink, 2);
            var pillow = new Rect(w * 0.26f, h * 0.1f, w * 0.48f, h * 0.15f);
            RoundRect(p, pillow, 20, Color.white, Ink, 2);
            // Esquinas: se rellenan al tirar.
            for (int i = 0; i < 4; i++)
            {
                var c = HotelCorner(i);
                var at = new Vector2(c.x * w, c.y * h);
                float done = (float)ho.Corner(i);
                Circle(p, at, 18, Color.Lerp(new Color(1f, 0.7f, 0.3f), Good, done), Ink, 3);
                if (done < 1)
                {
                    var o = HotelOutward(i);
                    p.strokeColor = Ink;
                    p.lineWidth = 3;
                    p.BeginPath();
                    p.MoveTo(at + o * 22);
                    p.LineTo(at + o * 40);
                    p.Stroke();
                }
            }
            if (ho.Phase != HotelPhase.Corners)
            {
                // Chocolatina que se balancea sobre la almohada; el centro está marcado.
                p.strokeColor = new Color(0.36f, 0.78f, 0.42f, 0.8f);
                p.lineWidth = 3;
                p.BeginPath();
                p.MoveTo(new Vector2(w * 0.5f, pillow.y + 4));
                p.LineTo(new Vector2(w * 0.5f, pillow.yMax - 4));
                p.Stroke();
                float x = pillow.x + 20 + (float)ho.ChocolatePos * (pillow.width - 40);
                RoundRect(p, new Rect(x - 16, pillow.center.y - 9, 32, 18), 4, new Color(0.4f, 0.22f, 0.12f), Ink, 2);
            }
        }

        // ------------------------------------------------------------------ primitivas

        private static Rect Scale(Rect uv, float w, float h) => new Rect(uv.x * w, uv.y * h, uv.width * w, uv.height * h);

        private static void Box(Painter2D p, Rect r, Color fill)
        {
            p.fillColor = fill;
            p.BeginPath();
            p.MoveTo(new Vector2(r.xMin, r.yMin));
            p.LineTo(new Vector2(r.xMax, r.yMin));
            p.LineTo(new Vector2(r.xMax, r.yMax));
            p.LineTo(new Vector2(r.xMin, r.yMax));
            p.ClosePath();
            p.Fill();
        }

        private static void RoundRect(Painter2D p, Rect r, float radius, Color fill, Color stroke, float width)
        {
            radius = Mathf.Min(radius, r.width / 2, r.height / 2);
            p.BeginPath();
            p.MoveTo(new Vector2(r.xMin + radius, r.yMin));
            p.ArcTo(new Vector2(r.xMax, r.yMin), new Vector2(r.xMax, r.yMax), radius);
            p.ArcTo(new Vector2(r.xMax, r.yMax), new Vector2(r.xMin, r.yMax), radius);
            p.ArcTo(new Vector2(r.xMin, r.yMax), new Vector2(r.xMin, r.yMin), radius);
            p.ArcTo(new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMin), radius);
            p.ClosePath();
            p.fillColor = fill;
            p.Fill();
            if (width > 0)
            {
                p.strokeColor = stroke;
                p.lineWidth = width;
                p.Stroke();
            }
        }

        private static void Circle(Painter2D p, Vector2 c, float r, Color? fill, Color? stroke, float width)
        {
            p.BeginPath();
            p.Arc(c, r, Angle.Degrees(0), Angle.Degrees(360));
            p.ClosePath();
            if (fill.HasValue) { p.fillColor = fill.Value; p.Fill(); }
            if (stroke.HasValue && width > 0) { p.strokeColor = stroke.Value; p.lineWidth = width; p.Stroke(); }
        }

        private static void HalfDisc(Painter2D p, Vector2 c, float r, Color fill, Color stroke, float width)
        {
            p.BeginPath();
            p.Arc(c, r, Angle.Degrees(0), Angle.Degrees(180));
            p.ClosePath();
            p.fillColor = fill;
            p.Fill();
            p.strokeColor = stroke;
            p.lineWidth = width;
            p.Stroke();
        }
    }
}
