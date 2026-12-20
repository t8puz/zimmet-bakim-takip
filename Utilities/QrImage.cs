using System.Windows;
using System.Windows.Media;

namespace Zimmet_Bakim_Takip.Utilities
{
    public static class QrImage
    {
        /// <summary>QR matrisini net basılan vektör çizime çevirir (4 modül sessiz bölge dahil).</summary>
        public static DrawingImage Create(string text)
        {
            bool[,] m = QrEncoder.Encode(text);
            int n = m.GetLength(0), quiet = 4, total = n + quiet * 2;

            var geometry = new StreamGeometry();
            using (var ctx = geometry.Open())
            {
                for (int r = 0; r < n; r++)
                    for (int c = 0; c < n; c++)
                    {
                        if (!m[r, c]) continue;
                        // Yan yana koyu modülleri tek dikdörtgende birleştir
                        int start = c;
                        while (c + 1 < n && m[r, c + 1]) c++;
                        double x = quiet + start, y = quiet + r, w = c - start + 1;
                        ctx.BeginFigure(new Point(x, y), true, true);
                        ctx.LineTo(new Point(x + w, y), false, false);
                        ctx.LineTo(new Point(x + w, y + 1), false, false);
                        ctx.LineTo(new Point(x, y + 1), false, false);
                    }
            }
            geometry.Freeze();

            var group = new DrawingGroup();
            group.Children.Add(new GeometryDrawing(Brushes.White, null, new RectangleGeometry(new Rect(0, 0, total, total))));
            group.Children.Add(new GeometryDrawing(Brushes.Black, null, geometry));
            group.Freeze();
            var image = new DrawingImage(group);
            image.Freeze();
            return image;
        }
    }
}
