using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Zimmet_Bakim_Takip.Models;

namespace Zimmet_Bakim_Takip.Dialogs
{
    /// <summary>
    /// Bir cihazın zimmet ve bakım geçmişini özet kartları ve tarih sıralı zaman çizelgesi olarak gösterir.
    /// </summary>
    public class DeviceHistoryWindow : Window
    {
        private static readonly CultureInfo Tr = new CultureInfo("tr-TR");

        private readonly Device _device;
        private readonly StackPanel _summary = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 16) };
        private readonly StackPanel _timeline = new StackPanel();
        private readonly TextBlock _status = new TextBlock { Text = "Yükleniyor...", Margin = new Thickness(0, 20, 0, 0), HorizontalAlignment = HorizontalAlignment.Center };

        private enum EventKind { AssignmentStart, AssignmentEnd, Maintenance }

        private sealed record HistoryEvent(DateTime Date, EventKind Kind, string Title, string Detail, string? Badge, string BadgeBrushKey);

        public DeviceHistoryWindow(Device device)
        {
            _device = device;

            Title = $"Cihaz Geçmişi - {device.Name}";
            Width = 760;
            Height = 720;
            MinWidth = 560;
            MinHeight = 420;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ShowInTaskbar = false;
            SetResourceReference(BackgroundProperty, "BackgroundBrush");

            var root = new DockPanel { Margin = new Thickness(24) };

            var header = new StackPanel { Margin = new Thickness(0, 0, 0, 16) };
            header.Children.Add(Themed(new TextBlock { Text = device.Name, FontSize = 22, FontWeight = FontWeights.SemiBold }, "PrimaryTextBrush"));
            string sub = string.Join("  •  ", new[] { device.Type, device.Brand, device.Model, string.IsNullOrWhiteSpace(device.SerialNumber) ? null : "Seri No: " + device.SerialNumber }
                .Where(s => !string.IsNullOrWhiteSpace(s)));
            header.Children.Add(Themed(new TextBlock { Text = sub, FontSize = 13, Margin = new Thickness(0, 4, 0, 0), TextWrapping = TextWrapping.Wrap }, "SecondaryTextBrush"));
            DockPanel.SetDock(header, Dock.Top);
            root.Children.Add(header);

            DockPanel.SetDock(_summary, Dock.Top);
            root.Children.Add(_summary);

            var close = new Button { Content = "Kapat", Width = 100, Height = 34, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 16, 0, 0), IsCancel = true };
            DockPanel.SetDock(close, Dock.Bottom);
            root.Children.Add(close);

            var listCard = new Border { CornerRadius = new CornerRadius(10), Padding = new Thickness(16) };
            listCard.SetResourceReference(Border.BackgroundProperty, "CardBackgroundBrush");
            var listPanel = new StackPanel();
            listPanel.Children.Add(Themed(new TextBlock { Text = "Zaman Çizelgesi", FontSize = 15, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 12) }, "PrimaryTextBrush"));
            listPanel.Children.Add(_timeline);
            Themed(_status, "TertiaryTextBrush");
            listPanel.Children.Add(_status);
            listCard.Child = new ScrollViewer { Content = listPanel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            root.Children.Add(listCard);

            Content = root;
            Loaded += async (s, e) => await LoadAsync();
        }

        private async Task LoadAsync()
        {
            try
            {
                var assignments = await App.ZimmetService.GetZimmetlerByCihazIdAsync(_device.Id);
                var maintenances = (await App.MaintenanceService.GetMaintenanceRecordsByDeviceIdAsync(_device.Id)).ToList();

                BuildSummary(assignments, maintenances);
                BuildTimeline(assignments, maintenances);
            }
            catch (Exception ex)
            {
                _status.Text = $"Geçmiş yüklenirken hata oluştu: {ex.Message}";
            }
        }

        private void BuildSummary(List<Assignment> assignments, List<MaintenanceRecord> maintenances)
        {
            var active = assignments.FirstOrDefault(a => a.Status == "Aktif");
            // Süre yalnızca bilinen aralıklardan hesaplanır: aktif zimmet bugüne kadar,
            // kapanmış zimmet iade tarihine kadar. İade tarihi girilmemiş kapalı zimmetler sayılmaz.
            var measurable = assignments
                .Where(a => a.Status == "Aktif" || (a.Status != "İptal Edildi" && a.ReturnDate.HasValue))
                .ToList();
            int totalDays = measurable.Sum(a => Math.Max(0, ((a.ReturnDate ?? DateTime.Today).Date - a.AssignmentDate.Date).Days));
            string usageCaption = measurable.Count > 0 ? $"toplam {totalDays} gün kullanımda" : "kullanım süresi bilgisi yok";
            decimal totalCost = maintenances.Sum(m => m.Cost ?? 0);

            string holder = active?.Personnel?.FullName
                ?? (_device.Status == "Available" ? "Depoda / Müsait" : "Kimsede değil");
            string holderCaption = active != null
                ? $"{active.AssignmentDate:dd.MM.yyyy} tarihinden beri"
                : $"Cihaz durumu: {_device.Durum}";

            _summary.Children.Clear();
            _summary.Children.Add(SummaryCard("Şu An Kimde", holder, holderCaption));
            _summary.Children.Add(SummaryCard("Zimmet Sayısı", assignments.Count.ToString(), usageCaption));
            _summary.Children.Add(SummaryCard("Bakım Sayısı", maintenances.Count.ToString(), "kayıtlı bakım"));
            _summary.Children.Add(SummaryCard("Bakım Maliyeti", totalCost.ToString("N2", Tr) + " ₺", "toplam"));
        }

        private void BuildTimeline(List<Assignment> assignments, List<MaintenanceRecord> maintenances)
        {
            var events = new List<HistoryEvent>();

            foreach (var a in assignments)
            {
                string person = a.Personnel?.FullName ?? "Bilinmeyen personel";
                string dept = string.IsNullOrWhiteSpace(a.Personnel?.Department) ? a.Department : a.Personnel!.Department!;
                string badgeKey = a.Status switch
                {
                    "Aktif" => "PrimaryBrush",
                    "Tamamlandı" => "SuccessBrush",
                    "İptal Edildi" => "ErrorBrush",
                    _ => "SidebarBackgroundBrush"
                };
                events.Add(new HistoryEvent(a.AssignmentDate, EventKind.AssignmentStart,
                    $"Zimmetlendi → {person}",
                    JoinNonEmpty(dept, a.Notes),
                    a.Status, badgeKey));

                if (a.ReturnDate.HasValue && a.Status != "Aktif")
                {
                    int days = Math.Max(0, (a.ReturnDate.Value.Date - a.AssignmentDate.Date).Days);
                    events.Add(new HistoryEvent(a.ReturnDate.Value, EventKind.AssignmentEnd,
                        $"İade alındı ← {person}",
                        $"{days} gün zimmette kaldı",
                        null, "SuccessBrush"));
                }
            }

            foreach (var m in maintenances)
            {
                string? cost = m.Cost.HasValue ? m.Cost.Value.ToString("N2", Tr) + " ₺" : null;
                events.Add(new HistoryEvent(m.MaintenanceDate, EventKind.Maintenance,
                    $"Bakım: {(string.IsNullOrWhiteSpace(m.MaintenanceType) ? "Genel" : m.MaintenanceType)}",
                    JoinNonEmpty(m.TechnicianName, cost, m.Description),
                    m.Status, m.Status == "Tamamlandı" ? "SuccessBrush" : m.Status == "İptal Edildi" ? "ErrorBrush" : "WarningBrush"));
            }

            _timeline.Children.Clear();
            foreach (var ev in events.OrderByDescending(e => e.Date).ThenBy(e => e.Kind))
            {
                _timeline.Children.Add(TimelineRow(ev));
            }

            _status.Text = events.Count == 0 ? "Bu cihaz için henüz zimmet veya bakım kaydı yok." : string.Empty;
            _status.Visibility = events.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private UIElement TimelineRow(HistoryEvent ev)
        {
            var grid = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(90) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(36) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var date = Themed(new TextBlock { Text = ev.Date.ToString("dd.MM.yyyy"), FontSize = 13, Margin = new Thickness(0, 6, 0, 0) }, "SecondaryTextBrush");
            grid.Children.Add(date);

            string glyph = ev.Kind switch
            {
                EventKind.AssignmentStart => "\uE77B", // kişi
                EventKind.AssignmentEnd => "\uE7A7",   // geri al
                _ => "\uE90F"                          // anahtar (bakım)
            };
            string iconBrush = ev.Kind switch
            {
                EventKind.AssignmentStart => "PrimaryBrush",
                EventKind.AssignmentEnd => "SuccessBrush",
                _ => "WarningBrush"
            };
            var icon = new Border { Width = 28, Height = 28, CornerRadius = new CornerRadius(14), VerticalAlignment = VerticalAlignment.Top };
            icon.SetResourceReference(Border.BackgroundProperty, "SidebarBackgroundBrush");
            icon.Child = Themed(new TextBlock { Text = glyph, FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 13, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }, iconBrush);
            Grid.SetColumn(icon, 1);
            grid.Children.Add(icon);

            var body = new StackPanel();
            var titleRow = new StackPanel { Orientation = Orientation.Horizontal };
            titleRow.Children.Add(Themed(new TextBlock { Text = ev.Title, FontSize = 14, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center }, "PrimaryTextBrush"));
            if (!string.IsNullOrWhiteSpace(ev.Badge))
            {
                var badge = new Border { CornerRadius = new CornerRadius(4), Padding = new Thickness(6, 1, 6, 1), Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
                badge.SetResourceReference(Border.BackgroundProperty, ev.BadgeBrushKey);
                badge.Child = new TextBlock { Text = ev.Badge, FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White };
                titleRow.Children.Add(badge);
            }
            body.Children.Add(titleRow);
            if (!string.IsNullOrWhiteSpace(ev.Detail))
            {
                body.Children.Add(Themed(new TextBlock { Text = ev.Detail, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) }, "TertiaryTextBrush"));
            }
            Grid.SetColumn(body, 2);
            grid.Children.Add(body);

            return grid;
        }

        private static Border SummaryCard(string label, string value, string caption)
        {
            var card = new Border { CornerRadius = new CornerRadius(10), Padding = new Thickness(14, 10, 14, 10), Margin = new Thickness(0, 0, 10, 0), MinWidth = 150 };
            card.SetResourceReference(Border.BackgroundProperty, "CardBackgroundBrush");
            var panel = new StackPanel();
            panel.Children.Add(Themed(new TextBlock { Text = label, FontSize = 12 }, "TertiaryTextBrush"));
            panel.Children.Add(Themed(new TextBlock { Text = value, FontSize = 17, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 2, 0, 2), TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 200 }, "PrimaryTextBrush"));
            panel.Children.Add(Themed(new TextBlock { Text = caption, FontSize = 11 }, "SecondaryTextBrush"));
            card.Child = panel;
            return card;
        }

        private static string JoinNonEmpty(params string?[] values) =>
            string.Join("  •  ", values.Where(v => !string.IsNullOrWhiteSpace(v)).Select(v => v!.Trim().Replace(Environment.NewLine, " ")));

        private static T Themed<T>(T element, string brushKey) where T : FrameworkElement
        {
            element.SetResourceReference(TextBlock.ForegroundProperty, brushKey);
            return element;
        }
    }
}
