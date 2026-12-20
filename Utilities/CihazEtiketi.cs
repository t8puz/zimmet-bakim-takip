using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Zimmet_Bakim_Takip.Models;

namespace Zimmet_Bakim_Takip.Utilities
{
    /// <summary>
    /// QR kodlu demirbaş etiketi. Telefonla okutulunca demirbaş no, cihaz, seri no ve firma bilgisi görünür.
    /// </summary>
    public static class CihazEtiketi
    {
        private const double Mm = 96 / 25.4;

        // A4 etiket sayfası: 3 sütun × 7 satır, 63,5 × 38,1 mm (yaygın 21'li etiket kâğıdı)
        public const double LabelWidthMm = 63.5, LabelHeightMm = 38.1;
        private const int SheetColumns = 3, SheetRows = 7;
        private const double SheetLeftMm = 7.2, SheetTopMm = 15.1, SheetPitchXMm = 66.0;

        public static string DemirbasNo(Device device) => $"ZB-{device.Id:D5}";

        /// <summary>QR koduna yazılan metin; QR sınırını aşarsa sondaki satırlar kısaltılır.</summary>
        public static string QrText(Device device, string? company)
        {
            var lines = new List<string>
            {
                $"Demirbaş No: {DemirbasNo(device)}",
                $"Cihaz: {device.Name}",
                $"Seri No: {device.SerialNumber}"
            };
            string brandModel = string.Join(" ", new[] { device.Brand, device.Model }.Where(s => !string.IsNullOrWhiteSpace(s)));
            if (brandModel.Length > 0) lines.Add($"Marka/Model: {brandModel}");
            if (!string.IsNullOrWhiteSpace(device.Type)) lines.Add($"Tür: {device.Type}");
            if (!string.IsNullOrWhiteSpace(company)) lines.Add($"Firma: {company}");

            int Bytes(string t) => Encoding.UTF8.GetByteCount(t);
            while (lines.Count > 3 && Bytes(string.Join("\n", lines)) > QrEncoder.MaxBytes)
                lines.RemoveAt(lines.Count - 1);
            string text = string.Join("\n", lines);
            while (Bytes(text) > QrEncoder.MaxBytes) text = text[..^1];
            return text;
        }

        /// <summary>Tek etiket görseli (63,5 × 38,1 mm).</summary>
        public static FrameworkElement Create(Device device, string? company)
        {
            var qr = new Image
            {
                Source = QrImage.Create(QrText(device, company)),
                Width = 33 * Mm,
                Height = 33 * Mm,
                Stretch = Stretch.Uniform,
                VerticalAlignment = VerticalAlignment.Center
            };
            RenderOptions.SetEdgeMode(qr, EdgeMode.Aliased);

            var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(2 * Mm, 0, 0, 0) };
            if (!string.IsNullOrWhiteSpace(company))
                text.Children.Add(Line(company!, 6.5, FontWeights.SemiBold, Brushes.DimGray, maxLines: 2));
            text.Children.Add(Line(device.Name, 9.5, FontWeights.Bold, Brushes.Black, top: 2, maxLines: 2));
            text.Children.Add(Line(DemirbasNo(device), 9, FontWeights.SemiBold, Brushes.Black, top: 3));
            if (!string.IsNullOrWhiteSpace(device.SerialNumber))
                text.Children.Add(Line("SN: " + device.SerialNumber, 7, FontWeights.Normal, Brushes.Black, top: 1));
            string brandModel = string.Join(" ", new[] { device.Brand, device.Model }.Where(s => !string.IsNullOrWhiteSpace(s)));
            if (brandModel.Length > 0)
                text.Children.Add(Line(brandModel, 6.5, FontWeights.Normal, Brushes.DimGray, top: 1));

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.Children.Add(qr);
            Grid.SetColumn(text, 1);
            grid.Children.Add(text);

            return new Border
            {
                Width = LabelWidthMm * Mm,
                Height = LabelHeightMm * Mm,
                Background = Brushes.White,
                Padding = new Thickness(2 * Mm, 1.5 * Mm, 2.5 * Mm, 1.5 * Mm),
                Child = grid
            };
        }

        private static TextBlock Line(string text, double pt, FontWeight weight, Brush brush, double top = 0, int maxLines = 1) =>
            new TextBlock
            {
                Text = text,
                FontSize = pt * 96 / 72,
                FontWeight = weight,
                Foreground = brush,
                FontFamily = new FontFamily("Segoe UI"),
                Margin = new Thickness(0, top, 0, 0),
                TextWrapping = maxLines > 1 ? TextWrapping.Wrap : TextWrapping.NoWrap,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxHeight = maxLines * pt * 96 / 72 * 1.35
            };

        /// <summary>A4 etiket kâğıdı (3×7) düzeninde belge; startIndex ile yarım kullanılmış kâğıdın boş yerinden başlanır.</summary>
        public static FixedDocument A4Sheets(IReadOnlyList<Device> devices, string? company, int startIndex = 0)
        {
            var doc = new FixedDocument();
            double pageW = 210 * Mm, pageH = 297 * Mm;
            doc.DocumentPaginator.PageSize = new Size(pageW, pageH);
            int perPage = SheetColumns * SheetRows;

            FixedPage? page = null;
            for (int i = 0; i < devices.Count; i++)
            {
                int slot = (startIndex + i) % perPage;
                if (page == null || slot == 0 && i > 0)
                {
                    page = new FixedPage { Width = pageW, Height = pageH };
                    doc.Pages.Add(new PageContent { Child = page });
                }
                var label = Create(devices[i], company);
                FixedPage.SetLeft(label, (SheetLeftMm + slot % SheetColumns * SheetPitchXMm) * Mm);
                FixedPage.SetTop(label, (SheetTopMm + slot / SheetColumns * LabelHeightMm) * Mm);
                page.Children.Add(label);
            }
            return doc;
        }

        /// <summary>Etiket yazıcısı düzeni: her sayfaya bir etiket, yazıcının kâğıt boyutuna sığdırılarak.</summary>
        public static FixedDocument SinglePerPage(IReadOnlyList<Device> devices, string? company, Size pageSize)
        {
            var doc = new FixedDocument();
            doc.DocumentPaginator.PageSize = pageSize;
            foreach (var device in devices)
            {
                var page = new FixedPage { Width = pageSize.Width, Height = pageSize.Height };
                var box = new Viewbox
                {
                    Width = pageSize.Width,
                    Height = pageSize.Height,
                    Stretch = Stretch.Uniform,
                    Child = Create(device, company)
                };
                page.Children.Add(box);
                doc.Pages.Add(new PageContent { Child = page });
            }
            return doc;
        }
    }
}
