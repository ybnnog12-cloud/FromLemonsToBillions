using UnityEngine;
using UnityEngine.UIElements;

namespace Lemons.UI
{
    /// <summary>
    /// Cara caricaturesca dibujada por código (§8.4: "foto" del candidato). Cabezona, como en el mundo 3D,
    /// y la boca cambia con la moral.
    /// </summary>
    public sealed class FaceView : VisualElement
    {
        private int look;
        private float morale = 70;
        private bool cap;

        public FaceView(int look, float size = 64)
        {
            this.look = look;
            AddToClassList("face");
            style.width = size;
            style.height = size;
            generateVisualContent += Draw;
        }

        public void Set(int newLook, float newMorale, bool withCap = false)
        {
            if (newLook == look && Mathf.Abs(newMorale - morale) < 0.5f && withCap == cap) return;
            look = newLook;
            morale = newMorale;
            cap = withCap;
            MarkDirtyRepaint();
        }

        private static readonly Color Ink = new Color(0.17f, 0.15f, 0.2f);

        private void Draw(MeshGenerationContext ctx)
        {
            var r = contentRect;
            float s = Mathf.Min(r.width, r.height);
            if (s <= 1) return;
            var c = new Vector2(r.width / 2, r.height * 0.54f);
            float head = s * 0.4f;
            var p = ctx.painter2D;
            p.lineWidth = s * 0.035f;
            p.strokeColor = Ink;

            // Hombros con la camisa.
            p.fillColor = LookPalette.Shirt(look);
            p.BeginPath();
            p.Arc(new Vector2(c.x, r.height + s * 0.12f), s * 0.42f, 180, 360);
            p.ClosePath();
            p.Fill();

            // Cabeza.
            p.fillColor = LookPalette.Skin(look);
            p.BeginPath();
            p.Arc(c, head, 0, 360);
            p.Fill();
            p.Stroke();

            // Pelo según el peinado.
            p.fillColor = LookPalette.Hair(look);
            int style = LookPalette.HairStyle(look);
            if (style != 2)
            {
                p.BeginPath();
                p.Arc(c, head * 1.02f, 180, 360);
                p.LineTo(new Vector2(c.x + head, c.y - head * 0.1f));
                p.ClosePath();
                p.Fill();
            }
            if (style == 1)
            {
                p.BeginPath();
                p.Arc(new Vector2(c.x, c.y - head * 1.1f), head * 0.32f, 0, 360);
                p.Fill();
            }
            if (style == 2)
            {
                foreach (float side in new[] { -1f, 1f })
                {
                    p.BeginPath();
                    p.Arc(new Vector2(c.x + side * head * 0.9f, c.y - head * 0.15f), head * 0.2f, 0, 360);
                    p.Fill();
                }
            }
            if (style == 3)
            {
                p.BeginPath();
                p.MoveTo(new Vector2(c.x - head, c.y - head * 0.2f));
                p.LineTo(new Vector2(c.x + head * 0.6f, c.y - head * 0.45f));
                p.LineTo(new Vector2(c.x + head, c.y - head * 0.3f));
                p.Arc(c, head * 1.02f, 340, 180, ArcDirection.CounterClockwise);
                p.ClosePath();
                p.Fill();
            }
            if (cap)
            {
                p.fillColor = new Color(1f, 0.83f, 0.15f);
                p.BeginPath();
                p.Arc(c, head * 1.05f, 190, 350);
                p.ClosePath();
                p.Fill();
                p.Stroke();
            }

            // Ojos.
            p.fillColor = Ink;
            foreach (float side in new[] { -1f, 1f })
            {
                p.BeginPath();
                p.Arc(new Vector2(c.x + side * head * 0.38f, c.y + head * 0.02f), head * 0.11f, 0, 360);
                p.Fill();
            }

            // Boca: sonríe con moral alta, se tuerce con moral baja.
            float mood = Mathf.Clamp01(morale / 100f) * 2 - 1; // -1 a 1
            float mw = head * 0.42f, my = c.y + head * 0.45f;
            p.BeginPath();
            p.MoveTo(new Vector2(c.x - mw, my));
            p.QuadraticCurveTo(new Vector2(c.x, my + mood * head * 0.35f), new Vector2(c.x + mw, my));
            p.Stroke();
        }
    }
}
