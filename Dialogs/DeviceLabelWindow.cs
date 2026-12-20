using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Zimmet_Bakim_Takip.Models;
using Zimmet_Bakim_Takip.Utilities;

namespace Zimmet_Bakim_Takip.Dialogs
{
    /// <summary>
    /// QR kodlu demirbaş etiketlerinin önizlemesi ve yazdırılması.
    /// İki düzen: A4 etiket kâğıdı (3×7, 63,5×38,1 mm) veya etiket yazıcısı (her sayfaya bir etiket).
    /// </summary>
    public class DeviceLabelWindow : Window
    {
        private const int PreviewLimit = 60;

        private readonly IReadOnlyList<Device> _devices;
        private readonly string? _company;
        private readonly ComboBox _layout;
        private readonly ComboBox _startSlot;

        public DeviceLabelWindow(IReadOnlyList<Device> devices)
        {
            _devices = devices;
            _company = CompanyLogo.CompanyName();

            Title = devices.Count == 1 ? $"Demirbaş Etiketi - {devices[0].Name}" : $"Demirbaş Etiketleri ({devices.Count} cihaz)";
            Width = 860;
            Height = 640;
            MinWidth = 600;
            MinHeight = 400;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            SetResourceReference(BackgroundProperty, "BackgroundBrush");

            var root = new DockPanel();

            // Üst çubuk: düzen seçimi ve butonlar
            var bar = new DockPanel { Margin = new Thickness(16, 12, 16, 12) };
            DockPanel.SetDock(bar, Dock.Top);

            var buttons = new StackPanel { Orientation = Orientation.Horizontal };
            DockPanel.SetDock(buttons, Dock.Right);
            var close = new Button { Content = "Kapat", Width = 90, Height = 34, Margin = new Thickness(0, 0, 10, 0), IsCancel = true, BorderThickness = new Thickness(0) };
            close.SetResourceReference(BackgroundProperty, "SidebarBackgroundBrush");
            close.SetResourceReference(ForegroundProperty, "PrimaryTextBrush");
            var print = new Button { Content = "Yazdır", Width = 110, Height = 34, Foreground = Brushes.White, BorderThickness = new Thickness(0), IsDefault = true };
            print.SetResourceReference(BackgroundProperty, "PrimaryBrush");
            print.Click += Print_Click;
            buttons.Children.Add(close);
            buttons.Children.Add(print);
            bar.Children.Add(buttons);

            var options = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            options.Children.Add(Caption("Düzen:"));
            _layout = new ComboBox { Width = 260, Height = 30, Margin = new Thickness(6, 0, 16, 0), VerticalContentAlignment = VerticalAlignment.Center };
            _layout.Items.Add("A4 etiket kâğıdı (3×7, 63,5×38,1 mm)");
            _layout.Items.Add("Etiket yazıcısı (sayfa başına 1)");
            _layout.SelectedIndex = 0;
            options.Children.Add(_layout);

            options.Children.Add(Caption("Başlangıç:"));
            _startSlot = new ComboBox { Width = 80, Height = 30, Margin = new Thickness(6, 0, 0, 0), VerticalContentAlignment = VerticalAlignment.Center,
                ToolTip = "Yarısı kullanılmış etiket kâğıdında boş ilk etiketin sırası (soldan sağa, yukarıdan aşağı)" };
            for (int i = 1; i <= 21; i++) _startSlot.Items.Add(i);
            _startSlot.SelectedIndex = 0;
            options.Children.Add(_startSlot);
            _layout.SelectionChanged += (_, _) => _startSlot.IsEnabled = _layout.SelectedIndex == 0;
            bar.Children.Add(options);
            root.Children.Add(bar);

            var hint = new TextBlock
            {
                Text = "Etiketteki QR kod telefon kamerasıyla okutulunca demirbaş no, cihaz adı, seri no ve firma bilgisi görünür." +
                       (devices.Count > PreviewLimit ? $"  Önizlemede ilk {PreviewLimit} etiket gösteriliyor; yazdırmada hepsi basılır." : ""),
                Margin = new Thickness(16, 0, 16, 10),
                TextWrapping = TextWrapping.Wrap,
                FontSize = 12
            };
            hint.SetResourceReference(TextBlock.ForegroundProperty, "TertiaryTextBrush");
            DockPanel.SetDock(hint, Dock.Top);
            root.Children.Add(hint);

            // Önizleme: etiketler gerçek boyutta, gri zemin üzerinde
            var wrap = new WrapPanel { Margin = new Thickness(12) };
            foreach (var device in devices.Take(PreviewLimit))
            {
                wrap.Children.Add(new Border
                {
                    Margin = new Thickness(6),
                    BorderBrush = new SolidColorBrush(Color.FromRgb(0xCB, 0xD5, 0xE1)),
                    BorderThickness = new Thickness(1),
                    Child = CihazEtiketi.Create(device, _company)
                });
            }
            root.Children.Add(new ScrollViewer
            {
                Content = wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Background = new SolidColorBrush(Color.FromRgb(0xE5, 0xE7, 0xEB))
            });

            Content = root;
        }

        private TextBlock Caption(string text)
        {
            var block = new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center, FontSize = 13 };
            block.SetResourceReference(TextBlock.ForegroundProperty, "PrimaryTextBrush");
            return block;
        }

        private void Print_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var dialog = new PrintDialog();
                if (dialog.ShowDialog() != true) return;

                FixedDocument doc = _layout.SelectedIndex == 0
                    ? CihazEtiketi.A4Sheets(_devices, _company, _startSlot.SelectedIndex)
                    : CihazEtiketi.SinglePerPage(_devices, _company, new Size(dialog.PrintableAreaWidth, dialog.PrintableAreaHeight));

                dialog.PrintDocument(doc.DocumentPaginator, Title);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Etiketler yazdırılamadı: {ex.Message}", "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
