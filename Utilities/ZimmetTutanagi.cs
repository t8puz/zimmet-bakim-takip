using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Zimmet_Bakim_Takip.Models;

namespace Zimmet_Bakim_Takip.Utilities
{
    /// <summary>
    /// Bir zimmet kaydından yazdırılabilir A4 "Demirbaş Zimmet Tutanağı" üretir.
    /// Zimmet iade alınmışsa belgeye iade bölümü de eklenir.
    /// </summary>
    public static class ZimmetTutanagi
    {
        // A4, 96 DPI
        public const double PageWidth = 793.7;
        public const double PageHeight = 1122.5;

        private static readonly Brush Ink = new SolidColorBrush(Color.FromRgb(0x1F, 0x29, 0x37));
        private static readonly Brush Muted = new SolidColorBrush(Color.FromRgb(0x6B, 0x72, 0x80));
        private static readonly Brush Line = new SolidColorBrush(Color.FromRgb(0x9C, 0xA3, 0xAF));
        private static readonly Brush HeaderFill = new SolidColorBrush(Color.FromRgb(0xF3, 0xF4, 0xF6));

        public static string DocumentNumber(Assignment a) => $"ZMT-{a.AssignmentDate:yyyy}-{a.Id:D5}";

        public static bool IsReturned(Assignment a) => a.ReturnDate.HasValue && a.Status == "Tamamlandı";

        public static FlowDocument Create(Assignment a)
        {
            var company = CompanyHeader.Load();
            bool returned = IsReturned(a);

            var doc = new FlowDocument
            {
                PageWidth = PageWidth,
                PageHeight = PageHeight,
                PagePadding = new Thickness(56, 48, 56, 48),
                ColumnWidth = PageWidth, // tek sütun (FlowDocument varsayılanı çok sütunlu dizer)
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 12,
                Foreground = Ink,
                Background = Brushes.White
            };

            // --- Başlık: firma + belge bilgisi ---
            var header = new Table { CellSpacing = 0, Margin = new Thickness(0, 0, 0, 6) };
            header.Columns.Add(new TableColumn { Width = new GridLength(3, GridUnitType.Star) });
            header.Columns.Add(new TableColumn { Width = new GridLength(2, GridUnitType.Star) });
            var hg = new TableRowGroup();
            var hr = new TableRow();

            var left = new TableCell();
            if (company.Logo != null)
            {
                left.Blocks.Add(new BlockUIContainer(new Image { Source = company.Logo, Height = 44, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 4) }));
            }
            left.Blocks.Add(new Paragraph(new Run(company.Name)) { FontSize = 15, FontWeight = FontWeights.Bold, Margin = new Thickness(0) });
            if (!string.IsNullOrWhiteSpace(company.Address))
                left.Blocks.Add(new Paragraph(new Run(company.Address)) { Foreground = Muted, FontSize = 10.5, Margin = new Thickness(0, 2, 0, 0) });
            if (!string.IsNullOrWhiteSpace(company.Contact))
                left.Blocks.Add(new Paragraph(new Run(company.Contact)) { Foreground = Muted, FontSize = 10.5, Margin = new Thickness(0) });
            hr.Cells.Add(left);

            var right = new TableCell { TextAlignment = TextAlignment.Right };
            right.Blocks.Add(new Paragraph(new Run($"Belge No: {DocumentNumber(a)}")) { FontWeight = FontWeights.SemiBold, Margin = new Thickness(0) });
            right.Blocks.Add(new Paragraph(new Run($"Düzenleme: {DateTime.Now:dd.MM.yyyy}")) { Foreground = Muted, Margin = new Thickness(0, 2, 0, 0) });
            hr.Cells.Add(right);
            hg.Rows.Add(hr);
            header.RowGroups.Add(hg);
            doc.Blocks.Add(header);

            doc.Blocks.Add(new Paragraph
            {
                BorderBrush = Ink,
                BorderThickness = new Thickness(0, 2, 0, 0),
                Margin = new Thickness(0, 4, 0, 14),
                FontSize = 2
            });

            doc.Blocks.Add(new Paragraph(new Run(returned ? "DEMİRBAŞ ZİMMET VE İADE TUTANAĞI" : "DEMİRBAŞ ZİMMET TUTANAĞI"))
            {
                FontSize = 18,
                FontWeight = FontWeights.Bold,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(0, 0, 0, 16)
            });

            // --- Teslim alan personel ---
            var p = a.Personnel;
            doc.Blocks.Add(Section("TESLİM ALAN PERSONEL"));
            doc.Blocks.Add(InfoTable(
                ("Adı Soyadı", p?.FullName),
                ("Departman", Coalesce(p?.Department, a.Department)),
                ("Görevi", p?.Position),
                ("E-posta", p?.Email),
                ("Telefon", p?.Phone)));

            // --- Cihaz bilgileri ---
            var d = a.Device;
            doc.Blocks.Add(Section("ZİMMETLENEN DEMİRBAŞ"));
            doc.Blocks.Add(InfoTable(
                ("Cihaz Adı", d?.Name),
                ("Türü", d?.Type),
                ("Marka / Model", JoinNonEmpty(" / ", d?.Brand, d?.Model)),
                ("Seri No", d?.SerialNumber),
                ("Konum", d?.Location)));

            // --- Zimmet bilgileri ---
            doc.Blocks.Add(Section("ZİMMET BİLGİLERİ"));
            doc.Blocks.Add(InfoTable(
                ("Zimmet Tarihi", a.AssignmentDate.ToString("dd.MM.yyyy")),
                ("Durum", a.Status),
                ("Açıklama / Notlar", JoinNonEmpty(Environment.NewLine, a.Description, a.Notes))));

            // --- Taahhüt ---
            doc.Blocks.Add(new Paragraph(new Run(
                "Yukarıda bilgileri yazılı demirbaşı eksiksiz ve çalışır durumda teslim aldım. " +
                "Demirbaşı yalnızca işimle ilgili amaçlarla ve özenle kullanacağımı, yetkili onayı olmadan " +
                "başkasına devretmeyeceğimi, kaybolma veya hasar durumunda derhal bildireceğimi ve görevimden " +
                "ayrılmam ya da talep edilmesi halinde eksiksiz olarak iade edeceğimi kabul ve taahhüt ederim."))
            {
                TextAlignment = TextAlignment.Justify,
                LineHeight = 18,
                Margin = new Thickness(0, 14, 0, 18)
            });

            doc.Blocks.Add(SignatureTable(
                ("TESLİM EDEN", ""),
                ("TESLİM ALAN", p?.FullName ?? "")));

            // --- İade bölümü ---
            if (returned)
            {
                doc.Blocks.Add(Section("İADE BİLGİLERİ"));
                doc.Blocks.Add(InfoTable(
                    ("İade Tarihi", a.ReturnDate!.Value.ToString("dd.MM.yyyy")),
                    ("Zimmette Kalma Süresi", $"{Math.Max(0, (a.ReturnDate.Value.Date - a.AssignmentDate.Date).Days)} gün")));
                doc.Blocks.Add(new Paragraph(new Run(
                    "Yukarıda bilgileri yazılı demirbaş, belirtilen tarihte iade alınmıştır."))
                {
                    Margin = new Thickness(0, 10, 0, 18)
                });
                doc.Blocks.Add(SignatureTable(
                    ("İADE EDEN", p?.FullName ?? ""),
                    ("İADE ALAN", "")));
            }

            doc.Blocks.Add(new Paragraph(new Run("Bu tutanak iki nüsha olarak düzenlenmiş olup bir nüshası personelde, bir nüshası kurumda kalır."))
            {
                FontSize = 9.5,
                Foreground = Muted,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(0, 24, 0, 0)
            });

            return doc;
        }

        private static Paragraph Section(string title) => new Paragraph(new Run(title))
        {
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Foreground = Muted,
            Margin = new Thickness(0, 10, 0, 4)
        };

        private static Table InfoTable(params (string Label, string? Value)[] rows)
        {
            var table = new Table { CellSpacing = 0, BorderBrush = Line, BorderThickness = new Thickness(1, 1, 0, 0), Margin = new Thickness(0, 0, 0, 4) };
            table.Columns.Add(new TableColumn { Width = new GridLength(2, GridUnitType.Star) });
            table.Columns.Add(new TableColumn { Width = new GridLength(5, GridUnitType.Star) });
            var group = new TableRowGroup();
            foreach (var (label, value) in rows)
            {
                var row = new TableRow();
                row.Cells.Add(Cell(label, FontWeights.SemiBold, HeaderFill));
                row.Cells.Add(Cell(string.IsNullOrWhiteSpace(value) ? "-" : value!, FontWeights.Normal, Brushes.White));
                group.Rows.Add(row);
            }
            table.RowGroups.Add(group);
            return table;
        }

        private static TableCell Cell(string text, FontWeight weight, Brush background) =>
            new TableCell(new Paragraph(new Run(text)) { Margin = new Thickness(0) })
            {
                Padding = new Thickness(8, 5, 8, 5),
                BorderBrush = Line,
                BorderThickness = new Thickness(0, 0, 1, 1),
                Background = background,
                FontWeight = weight
            };

        private static Table SignatureTable(params (string Role, string Name)[] parties)
        {
            var table = new Table { CellSpacing = 16 };
            foreach (var _ in parties) table.Columns.Add(new TableColumn { Width = new GridLength(5, GridUnitType.Star) });
            var group = new TableRowGroup();
            var row = new TableRow();
            foreach (var (role, name) in parties)
            {
                var cell = new TableCell
                {
                    BorderBrush = Line,
                    BorderThickness = new Thickness(1),
                    Padding = new Thickness(10, 8, 10, 8)
                };
                cell.Blocks.Add(new Paragraph(new Run(role)) { FontWeight = FontWeights.Bold, TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 0, 0, 8) });
                cell.Blocks.Add(new Paragraph(new Run("Adı Soyadı: " + (string.IsNullOrWhiteSpace(name) ? "" : name))) { Margin = new Thickness(0, 0, 0, 6) });
                cell.Blocks.Add(new Paragraph(new Run("Tarih: ")) { Margin = new Thickness(0, 0, 0, 6) });
                cell.Blocks.Add(new Paragraph(new Run("İmza:")) { Margin = new Thickness(0, 0, 0, 40) });
                row.Cells.Add(cell);
            }
            group.Rows.Add(row);
            table.RowGroups.Add(group);
            return table;
        }

        private static string? Coalesce(params string?[] values) => values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));

        private static string JoinNonEmpty(string separator, params string?[] values) =>
            string.Join(separator, values.Where(v => !string.IsNullOrWhiteSpace(v)).Select(v => v!.Trim()));

        /// <summary>
        /// Giriş ekranında kaydedilen firma bilgileri (Belgeler\ZimmetBakimTakip\company_info.json).
        /// </summary>
        private sealed class CompanyHeader
        {
            public string Name { get; private set; } = "Firma Adı";
            public string? Address { get; private set; }
            public string? Contact { get; private set; }
            public ImageSource? Logo { get; private set; }

            public static CompanyHeader Load()
            {
                var result = new CompanyHeader();
                try
                {
                    string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "ZimmetBakimTakip");
                    string jsonPath = Path.Combine(folder, "company_info.json");
                    if (File.Exists(jsonPath))
                    {
                        using var json = JsonDocument.Parse(File.ReadAllText(jsonPath));
                        var root = json.RootElement;
                        string? Get(string name) =>
                            root.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

                        result.Name = Coalesce(Get("CompanyName")) ?? result.Name;
                        result.Address = Get("Address");
                        result.Contact = JoinNonEmpty("  •  ", Get("Phone"), Get("Contact"), Get("Website"));
                    }

                    string? logoPath = Directory.Exists(folder)
                        ? Directory.GetFiles(folder, "company_logo.*").FirstOrDefault()
                        : null;
                    if (logoPath != null)
                    {
                        var bmp = new BitmapImage();
                        bmp.BeginInit();
                        bmp.CacheOption = BitmapCacheOption.OnLoad; // dosyayı kilitli bırakma
                        bmp.UriSource = new Uri(logoPath);
                        bmp.EndInit();
                        bmp.Freeze();
                        result.Logo = bmp;
                    }
                }
                catch
                {
                    // Firma bilgisi okunamazsa tutanak varsayılan başlıkla oluşturulur
                }
                return result;
            }
        }
    }
}
