using System;
using System.Collections.Generic;
using Lemons.Core.City;
using Lemons.Core.Data;
using UnityEngine;
using UnityEngine.UIElements;

namespace Lemons.UI
{
    public enum MapMarkerKind { MyBusiness, ClosedVenue, Vehicle }

    public struct MapMarker
    {
        public Vector2 Uv;
        public MapMarkerKind Kind;
        public string Label;
    }

    /// <summary>
    /// Mapa de la ciudad (§14, tecla M): vista desde arriba con barrios, tus negocios, los locales por abrir y tus
    /// vehículos. Clic (o A) marca un destino. Vista pasiva: recibe todo ya calculado y en coordenadas 0-1.
    /// </summary>
    public sealed class MapView
    {
        public readonly VisualElement Root;
        /// <summary>Clic en el mapa (coordenadas 0-1).</summary>
        public event Action<Vector2> Clicked;
        private readonly VisualElement board, labels;
        private readonly Label title, help, legend;
        private readonly List<Label> pool = new List<Label>();

        private CityDef city;
        private Func<int, bool> districtOpen;
        private readonly List<MapMarker> markers = new List<MapMarker>();
        private Vector2 player, cursor;
        private float playerYaw;
        private Vector2? destination;
        private bool showCursor;

        private static readonly Color Ink = new Color(0.17f, 0.15f, 0.2f);
        private static readonly Color[] DistrictTints =
        {
            new Color(0.55f, 0.75f, 0.95f), // 0 agua
            new Color(1f, 0.86f, 0.55f),    // 1 Calle Mayor
            new Color(0.62f, 0.86f, 0.9f),  // 2 El Puerto
            new Color(0.95f, 0.72f, 0.62f), // 3 Centro
            new Color(0.78f, 0.74f, 0.68f), // 4 Polígono
            new Color(0.7f, 0.78f, 0.98f),  // 5 Distrito Tech
            new Color(0.82f, 0.9f, 0.64f),  // 6 La Colina
        };

        public MapView(VisualElement root)
        {
            Root = new VisualElement { name = "map" };
            root.Add(Root);
            var window = new VisualElement { name = "map-window" };
            Root.Add(window);
            title = new Label { name = "map-title" };
            window.Add(title);
            var row = new VisualElement { name = "map-row" };
            window.Add(row);
            board = new VisualElement { name = "map-board" };
            board.generateVisualContent += Draw;
            board.RegisterCallback<PointerDownEvent>(e =>
            {
                var size = board.layout.size;
                if (size.x > 1) Clicked?.Invoke(new Vector2(e.localPosition.x / size.x, e.localPosition.y / size.y));
            });
            row.Add(board);
            labels = new VisualElement { name = "map-labels" };
            labels.pickingMode = PickingMode.Ignore;
            board.Add(labels);
            var side = new VisualElement { name = "map-side" };
            row.Add(side);
            legend = new Label { name = "map-legend" };
            side.Add(legend);
            help = new Label { name = "map-help" };
            side.Add(help);
            Root.style.display = DisplayStyle.None;
        }

        public bool Visible => Root.style.display == DisplayStyle.Flex;
        public void Show(bool visible) => Root.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;

        public void SetCity(CityDef c, Func<int, bool> isOpen)
        {
            city = c;
            districtOpen = isOpen;
        }

        public void SetTexts(string titleText, string legendText, string helpText)
        {
            title.text = titleText;
            legend.text = legendText;
            help.text = helpText;
        }

        /// <summary>Nombres de los barrios: (posición 0-1, texto).</summary>
        public void SetDistrictNames(IReadOnlyList<(Vector2 uv, string text)> names)
        {
            while (pool.Count < names.Count)
            {
                var l = new Label();
                l.AddToClassList("map-district");
                l.pickingMode = PickingMode.Ignore;
                labels.Add(l);
                pool.Add(l);
            }
            for (int i = 0; i < pool.Count; i++)
            {
                var l = pool[i];
                if (i >= names.Count) { l.style.display = DisplayStyle.None; continue; }
                l.style.display = DisplayStyle.Flex;
                l.text = names[i].text;
                l.style.left = Length.Percent(names[i].uv.x * 100);
                l.style.top = Length.Percent(names[i].uv.y * 100);
            }
        }

        public void SetState(IReadOnlyList<MapMarker> list, Vector2 playerUv, float yawDegrees, Vector2? destinationUv, Vector2 cursorUv, bool cursorVisible)
        {
            markers.Clear();
            markers.AddRange(list);
            player = playerUv;
            playerYaw = yawDegrees;
            destination = destinationUv;
            cursor = cursorUv;
            showCursor = cursorVisible;
            board.MarkDirtyRepaint();
        }

        public bool ScreenToMap(Vector2 screen, out Vector2 uv)
        {
            uv = default;
            if (board.panel == null) return false;
            var size = board.layout.size;
            if (size.x <= 1) return false;
            var panelPos = RuntimePanelUtils.ScreenToPanel(board.panel, new Vector2(screen.x, Screen.height - screen.y));
            var local = board.WorldToLocal(panelPos);
            uv = new Vector2(local.x / size.x, local.y / size.y);
            return uv.x >= 0 && uv.y >= 0 && uv.x <= 1 && uv.y <= 1;
        }

        private void Draw(MeshGenerationContext ctx)
        {
            if (city == null) return;
            var p = ctx.painter2D;
            float w = board.layout.width, h = board.layout.height;
            float tw = w / city.Width, th = h / city.Height;
            for (int y = 0; y < city.Height; y++)
                for (int x = 0; x < city.Width; x++)
                {
                    var kind = CityModel.Tile(city, x, y);
                    int d = CityModel.DistrictIndex(city, x, y);
                    Color c = kind switch
                    {
                        TileKind.Road => new Color(0.42f, 0.42f, 0.46f),
                        TileKind.Water => new Color(0.36f, 0.62f, 0.86f),
                        TileKind.Beach => new Color(0.98f, 0.9f, 0.66f),
                        TileKind.Dock => new Color(0.6f, 0.45f, 0.32f),
                        TileKind.Park => new Color(0.45f, 0.76f, 0.4f),
                        TileKind.Plot => new Color(0.86f, 0.8f, 0.62f),
                        _ => DistrictTints[Mathf.Clamp(d, 0, DistrictTints.Length - 1)],
                    };
                    if (kind != TileKind.Water && d > 0 && districtOpen != null && !districtOpen(d)) c = Color.Lerp(c, new Color(0.3f, 0.3f, 0.34f), 0.55f);
                    Rect(p, new Rect(x * tw, y * th, tw + 0.5f, th + 0.5f), c);
                }

            if (destination.HasValue)
            {
                var a = Px(player, w, h);
                var b = Px(destination.Value, w, h);
                p.strokeColor = new Color(1f, 0.85f, 0.2f);
                p.lineWidth = 4;
                p.lineCap = LineCap.Round;
                p.BeginPath();
                p.MoveTo(a);
                p.LineTo(b);
                p.Stroke();
                Circle(p, b, 9, new Color(1f, 0.85f, 0.2f), Ink, 3);
            }

            foreach (var m in markers)
            {
                var at = Px(m.Uv, w, h);
                switch (m.Kind)
                {
                    case MapMarkerKind.MyBusiness: Circle(p, at, 9, new Color(1f, 0.86f, 0.2f), Ink, 3); break;
                    case MapMarkerKind.ClosedVenue: Circle(p, at, 6, new Color(1f, 1f, 1f, 0.8f), Ink, 2); break;
                    case MapMarkerKind.Vehicle: Square(p, at, 7, new Color(0.3f, 0.85f, 0.95f), Ink); break;
                }
            }

            // Jugador: flecha que apunta hacia donde mira (0 = norte, arriba).
            var pc = Px(player, w, h);
            float r = playerYaw * Mathf.Deg2Rad;
            Vector2 fwd = new Vector2(Mathf.Sin(r), -Mathf.Cos(r)), right = new Vector2(-fwd.y, fwd.x);
            p.fillColor = new Color(0.95f, 0.3f, 0.35f);
            p.strokeColor = Ink;
            p.lineWidth = 2;
            p.BeginPath();
            p.MoveTo(pc + fwd * 13);
            p.LineTo(pc - fwd * 8 + right * 8);
            p.LineTo(pc - fwd * 4);
            p.LineTo(pc - fwd * 8 - right * 8);
            p.ClosePath();
            p.Fill();
            p.Stroke();

            if (showCursor)
            {
                var cc = Px(cursor, w, h);
                Circle(p, cc, 10, null, Ink, 3);
            }
        }

        private static Vector2 Px(Vector2 uv, float w, float h) => new Vector2(uv.x * w, uv.y * h);

        private static void Rect(Painter2D p, Rect r, Color c)
        {
            p.fillColor = c;
            p.BeginPath();
            p.MoveTo(new Vector2(r.xMin, r.yMin));
            p.LineTo(new Vector2(r.xMax, r.yMin));
            p.LineTo(new Vector2(r.xMax, r.yMax));
            p.LineTo(new Vector2(r.xMin, r.yMax));
            p.ClosePath();
            p.Fill();
        }

        private static void Square(Painter2D p, Vector2 c, float half, Color fill, Color stroke)
        {
            p.fillColor = fill;
            p.strokeColor = stroke;
            p.lineWidth = 2;
            p.BeginPath();
            p.MoveTo(c + new Vector2(-half, -half));
            p.LineTo(c + new Vector2(half, -half));
            p.LineTo(c + new Vector2(half, half));
            p.LineTo(c + new Vector2(-half, half));
            p.ClosePath();
            p.Fill();
            p.Stroke();
        }

        private static void Circle(Painter2D p, Vector2 c, float r, Color? fill, Color? stroke, float width)
        {
            p.BeginPath();
            p.Arc(c, r, Angle.Degrees(0), Angle.Degrees(360));
            p.ClosePath();
            if (fill.HasValue) { p.fillColor = fill.Value; p.Fill(); }
            if (stroke.HasValue && width > 0) { p.strokeColor = stroke.Value; p.lineWidth = width; p.Stroke(); }
        }
    }
}
