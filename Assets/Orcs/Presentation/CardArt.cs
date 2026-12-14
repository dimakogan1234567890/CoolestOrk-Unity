using UnityEngine;
using UnityEngine.UIElements;

namespace CoolestOrc.Presentation
{
    // Vector placeholders remain crisp on phones. Replace the art independently of game rules.
    internal sealed class TraitIcon : VisualElement
    {
        private readonly int rank;
        internal TraitIcon(int rank)
        { this.rank = rank; AddToClassList("trait-icon"); pickingMode = PickingMode.Ignore; generateVisualContent += Paint; }
        private void Paint(MeshGenerationContext context)
        {
            var p = context.painter2D; float s = Mathf.Min(contentRect.width, contentRect.height) / 32f;
            p.fillColor = new Color32(238, 225, 178, 255); p.strokeColor = p.fillColor; p.lineWidth = 2 * s;
            if (rank == 0)
            {
                // Fist with three claws: distinct from the Rubily blade.
                Polygon(p, s, new[] { new Vector2(7, 16), new Vector2(9, 10), new Vector2(23, 10), new Vector2(27, 17), new Vector2(23, 27), new Vector2(12, 27) });
                for (int i = 0; i < 3; i++) Polygon(p, s, new[] { new Vector2(10 + i * 5, 14), new Vector2(12 + i * 5, 1), new Vector2(14 + i * 5, 14) });
            }
            else if (rank == 1)
            {
                p.BeginPath(); p.Arc(new Vector2(20, 12) * s, 7 * s, 0, 360); p.Fill();
                Line(p, s, new Vector2(2, 24), new Vector2(12, 18)); Line(p, s, new Vector2(5, 29), new Vector2(16, 23));
            }
            else if (rank == 2)
            {
                Polygon(p, s, new[] { new Vector2(12, 20), new Vector2(23, 3), new Vector2(29, 2), new Vector2(25, 11), new Vector2(17, 24) });
                Line(p, s, new Vector2(7, 16), new Vector2(21, 27)); Line(p, s, new Vector2(5, 29), new Vector2(13, 20));
            }
            else if (rank == 3)
            {
                Polygon(p, s, new[] { new Vector2(7, 4), new Vector2(25, 4), new Vector2(28, 15), new Vector2(4, 15) });
                Polygon(p, s, new[] { new Vector2(13, 13), new Vector2(19, 13), new Vector2(19, 30), new Vector2(13, 30) });
            }
            else
            {
                var points = new Vector2[16];
                for (int i = 0; i < 16; i++) { float a = i * Mathf.PI / 8; float r = i % 2 == 0 ? 15 : 8; points[i] = new Vector2(16 + Mathf.Cos(a) * r, 16 + Mathf.Sin(a) * r); }
                Polygon(p, s, points);
            }
        }
        private static void Line(Painter2D p, float s, Vector2 a, Vector2 b) { p.BeginPath(); p.MoveTo(a * s); p.LineTo(b * s); p.Stroke(); }
        private static void Polygon(Painter2D p, float s, Vector2[] points)
        { p.BeginPath(); p.MoveTo(points[0] * s); for (int i = 1; i < points.Length; i++) p.LineTo(points[i] * s); p.ClosePath(); p.Fill(); }
    }

    internal sealed class OrcPortrait : VisualElement
    {
        private readonly int id;
        internal OrcPortrait(int id) { this.id = id; AddToClassList("orc-art"); pickingMode = PickingMode.Ignore; generateVisualContent += Paint; }
        private void Paint(MeshGenerationContext context)
        {
            var p = context.painter2D; float w = contentRect.width; float h = contentRect.height;
            if (w <= 0 || h <= 0) return;
            p.fillColor = Color.Lerp(new Color32(108, 146, 71, 255), new Color32(57, 109, 80, 255), (id % 5) / 4f);
            p.BeginPath(); p.MoveTo(new Vector2(w * .15f, h * .25f)); p.LineTo(new Vector2(w * .4f, h * .28f));
            p.LineTo(new Vector2(w * .5f, h * .06f)); p.LineTo(new Vector2(w * .63f, h * .28f)); p.LineTo(new Vector2(w * .9f, h * .2f));
            p.LineTo(new Vector2(w * .76f, h * .69f)); p.LineTo(new Vector2(w * .68f, h * .92f)); p.LineTo(new Vector2(w * .3f, h * .92f));
            p.LineTo(new Vector2(w * .22f, h * .64f)); p.ClosePath(); p.Fill();
            p.strokeColor = new Color32(19, 30, 24, 255); p.lineWidth = 3;
            p.BeginPath(); p.MoveTo(new Vector2(w * .32f, h * .48f)); p.LineTo(new Vector2(w * .44f, h * .52f));
            p.MoveTo(new Vector2(w * .59f, h * .52f)); p.LineTo(new Vector2(w * .71f, h * .45f)); p.Stroke();
            p.fillColor = new Color32(244, 231, 183, 255);
            for (int i = 0; i < 2; i++) { float x = w * (.34f + i * .25f); p.BeginPath(); p.MoveTo(new Vector2(x, h * .8f)); p.LineTo(new Vector2(x + w * .04f, h * .63f)); p.LineTo(new Vector2(x + w * .09f, h * .8f)); p.ClosePath(); p.Fill(); }
        }
    }
}
