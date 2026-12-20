using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Zimmet_Bakim_Takip.Models;

namespace Zimmet_Bakim_Takip.Dialogs
{
    /// <summary>
    /// Aktif bir zimmeti iade almak için iade tarihi ve isteğe bağlı not soran pencere.
    /// </summary>
    public class ReturnAssignmentDialog : Window
    {
        private readonly DatePicker _datePicker;
        private readonly TextBox _noteBox;
        private readonly DateTime _assignmentDate;

        public DateTime ReturnDate => _datePicker.SelectedDate ?? DateTime.Today;
        public string Note => _noteBox.Text.Trim();

        public ReturnAssignmentDialog(Assignment assignment)
        {
            _assignmentDate = assignment.AssignmentDate.Date;

            Title = "Zimmet İade";
            Width = 440;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ShowInTaskbar = false;
            SetResourceReference(BackgroundProperty, "BackgroundBrush");

            var root = new StackPanel { Margin = new Thickness(24) };

            root.Children.Add(Text("Zimmet İade Al", 20, FontWeights.SemiBold, "PrimaryTextBrush", new Thickness(0, 0, 0, 12)));

            var info = new Border
            {
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(12),
                Margin = new Thickness(0, 0, 0, 16)
            };
            info.SetResourceReference(Border.BackgroundProperty, "CardBackgroundBrush");
            var infoPanel = new StackPanel();
            infoPanel.Children.Add(Text($"Cihaz: {assignment.Device?.Name} ({assignment.Device?.SerialNumber})", 13, FontWeights.Normal, "PrimaryTextBrush"));
            infoPanel.Children.Add(Text($"Personel: {assignment.Personnel?.FullName}", 13, FontWeights.Normal, "PrimaryTextBrush"));
            infoPanel.Children.Add(Text($"Zimmet tarihi: {assignment.AssignmentDate:dd.MM.yyyy}", 13, FontWeights.Normal, "SecondaryTextBrush"));
            info.Child = infoPanel;
            root.Children.Add(info);

            root.Children.Add(Text("İade Tarihi", 13, FontWeights.SemiBold, "PrimaryTextBrush", new Thickness(0, 0, 0, 4)));
            _datePicker = new DatePicker
            {
                SelectedDate = DateTime.Today,
                DisplayDateStart = _assignmentDate,
                Height = 32,
                Margin = new Thickness(0, 0, 0, 12)
            };
            root.Children.Add(_datePicker);

            root.Children.Add(Text("Not (isteğe bağlı, ör. cihazın teslim durumu)", 13, FontWeights.SemiBold, "PrimaryTextBrush", new Thickness(0, 0, 0, 4)));
            _noteBox = new TextBox
            {
                Height = 70,
                TextWrapping = TextWrapping.Wrap,
                AcceptsReturn = true,
                MaxLength = 200,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Padding = new Thickness(6),
                Margin = new Thickness(0, 0, 0, 20)
            };
            root.Children.Add(_noteBox);

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var cancel = new Button { Content = "İptal", Width = 100, Height = 34, Margin = new Thickness(0, 0, 10, 0), IsCancel = true };
            var ok = new Button { Content = "İade Al", Width = 120, Height = 34, IsDefault = true, Foreground = Brushes.White, FontWeight = FontWeights.SemiBold };
            ok.SetResourceReference(Button.BackgroundProperty, "SuccessBrush");
            ok.Click += Ok_Click;
            buttons.Children.Add(cancel);
            buttons.Children.Add(ok);
            root.Children.Add(buttons);

            Content = root;
        }

        private void Ok_Click(object sender, RoutedEventArgs e)
        {
            if (_datePicker.SelectedDate == null)
            {
                MessageBox.Show("Lütfen bir iade tarihi seçin.", "Uyarı", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (_datePicker.SelectedDate.Value.Date < _assignmentDate)
            {
                MessageBox.Show($"İade tarihi zimmet tarihinden ({_assignmentDate:dd.MM.yyyy}) önce olamaz.", "Uyarı", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (_datePicker.SelectedDate.Value.Date > DateTime.Today)
            {
                MessageBox.Show("İade tarihi ileri bir tarih olamaz.", "Uyarı", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            DialogResult = true;
        }

        private static TextBlock Text(string text, double size, FontWeight weight, string brushKey, Thickness? margin = null)
        {
            var tb = new TextBlock
            {
                Text = text,
                FontSize = size,
                FontWeight = weight,
                TextWrapping = TextWrapping.Wrap,
                Margin = margin ?? new Thickness(0, 0, 0, 2)
            };
            tb.SetResourceReference(TextBlock.ForegroundProperty, brushKey);
            return tb;
        }
    }
}
