using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Zimmet_Bakim_Takip.Models;
using Zimmet_Bakim_Takip.Utilities;

namespace Zimmet_Bakim_Takip.Dialogs
{
    /// <summary>
    /// Zimmet tutanağını önizler; "Yazdır" ile yazıcıya veya "Microsoft Print to PDF" ile PDF'e gönderir.
    /// </summary>
    public class TutanakPreviewWindow : Window
    {
        private readonly Assignment _assignment;

        public TutanakPreviewWindow(Assignment assignment)
        {
            _assignment = assignment;

            Title = $"Zimmet Tutanağı - {ZimmetTutanagi.DocumentNumber(assignment)}";
            Width = 900;
            Height = 900;
            MinWidth = 600;
            MinHeight = 500;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ShowInTaskbar = false;
            SetResourceReference(BackgroundProperty, "BackgroundBrush");

            var root = new DockPanel();

            // Üst araç çubuğu
            var toolbar = new DockPanel { Margin = new Thickness(16, 12, 16, 12) };
            var title = new TextBlock
            {
                Text = ZimmetTutanagi.IsReturned(assignment) ? "Zimmet ve İade Tutanağı" : "Zimmet Tutanağı",
                FontSize = 18,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            title.SetResourceReference(TextBlock.ForegroundProperty, "PrimaryTextBrush");

            var buttons = new StackPanel { Orientation = Orientation.Horizontal };
            DockPanel.SetDock(buttons, Dock.Right);
            var close = new Button { Content = "Kapat", Width = 90, Height = 34, Margin = new Thickness(0, 0, 10, 0), IsCancel = true };
            var print = new Button { Content = "Yazdır / PDF", Width = 130, Height = 34, Foreground = Brushes.White, FontWeight = FontWeights.SemiBold, IsDefault = true };
            print.SetResourceReference(Button.BackgroundProperty, "PrimaryBrush");
            print.Click += Print_Click;
            buttons.Children.Add(close);
            buttons.Children.Add(print);

            toolbar.Children.Add(buttons);
            toolbar.Children.Add(title);
            DockPanel.SetDock(toolbar, Dock.Top);
            root.Children.Add(toolbar);

            // Sayfa önizlemesi: beyaz A4 sayfası gri zemin üzerinde
            var viewer = new FlowDocumentScrollViewer
            {
                Document = ZimmetTutanagi.Create(assignment),
                IsToolBarVisible = false,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Background = new SolidColorBrush(Color.FromRgb(0xE5, 0xE7, 0xEB))
            };
            // Sabit sayfa genişliğinde belge, tekerlek olayını iç kaydırıcıya iletmiyor; elle kaydır
            viewer.PreviewMouseWheel += (s, e) =>
            {
                var scroller = FindDescendant<ScrollViewer>(viewer);
                if (scroller == null) return;
                scroller.ScrollToVerticalOffset(scroller.VerticalOffset - e.Delta);
                e.Handled = true;
            };
            root.Children.Add(viewer);

            Content = root;
        }

        private static T? FindDescendant<T>(DependencyObject parent) where T : DependencyObject
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                if (child is T match) return match;
                var nested = FindDescendant<T>(child);
                if (nested != null) return nested;
            }
            return null;
        }

        private void Print_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var dialog = new PrintDialog();
                if (dialog.ShowDialog() != true) return;

                // Yazdırma için yeni bir belge oluştur (önizlemedeki belge görüntüleyiciye bağlı)
                var doc = ZimmetTutanagi.Create(_assignment);
                double width = dialog.PrintableAreaWidth > 0 ? dialog.PrintableAreaWidth : ZimmetTutanagi.PageWidth;
                double height = dialog.PrintableAreaHeight > 0 ? dialog.PrintableAreaHeight : ZimmetTutanagi.PageHeight;
                doc.PageWidth = width;
                doc.PageHeight = height;
                doc.ColumnWidth = width;

                var paginator = ((IDocumentPaginatorSource)doc).DocumentPaginator;
                dialog.PrintDocument(paginator, Title);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Yazdırma sırasında bir hata oluştu: {ex.Message}", "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
