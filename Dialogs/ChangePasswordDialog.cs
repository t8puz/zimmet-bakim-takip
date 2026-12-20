using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Zimmet_Bakim_Takip.Models;
using Zimmet_Bakim_Takip.Services;

namespace Zimmet_Bakim_Takip.Dialogs
{
    /// <summary>
    /// Şifre değiştirme. forced = true iken varsayılan şifreyle giriş yapılmıştır:
    /// mevcut şifre zaten doğrulandığı için sorulmaz ve pencere başlığı bunu açıklar.
    /// </summary>
    public class ChangePasswordDialog : Window
    {
        private readonly User _user;
        private readonly string? _knownCurrentPassword;
        private readonly PasswordBox? _current;
        private readonly PasswordBox _new;
        private readonly PasswordBox _confirm;
        private readonly TextBlock _error;
        private readonly Button _save;

        public ChangePasswordDialog(User user, string? knownCurrentPassword = null, bool forced = false)
        {
            _user = user;
            _knownCurrentPassword = knownCurrentPassword;

            Title = "Şifre Değiştir";
            Width = 400;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ShowInTaskbar = false;
            SetResourceReference(BackgroundProperty, "BackgroundBrush");

            var root = new StackPanel { Margin = new Thickness(28, 24, 28, 24) };
            root.Children.Add(SecureLoginWindow.Label(forced ? "Yeni Şifre Belirleyin" : "Şifre Değiştir", 18, FontWeights.SemiBold, "PrimaryTextBrush"));
            if (forced)
            {
                root.Children.Add(SecureLoginWindow.Label(
                    "Varsayılan şifreyle giriş yaptınız. Güvenliğiniz için devam etmeden önce yeni bir şifre belirleyin.",
                    12, FontWeights.Normal, "SecondaryTextBrush", margin: new Thickness(0, 6, 0, 4), wrap: true));
            }

            if (knownCurrentPassword == null)
            {
                root.Children.Add(SecureLoginWindow.Label("Mevcut Şifre", 13, FontWeights.SemiBold, "PrimaryTextBrush", margin: new Thickness(0, 14, 0, 4)));
                _current = Box();
                root.Children.Add(_current);
            }

            root.Children.Add(SecureLoginWindow.Label("Yeni Şifre", 13, FontWeights.SemiBold, "PrimaryTextBrush", margin: new Thickness(0, 14, 0, 4)));
            _new = Box();
            root.Children.Add(_new);
            root.Children.Add(SecureLoginWindow.Label($"En az {Session.MinPasswordLength} karakter, harf ve rakam içermeli.", 11, FontWeights.Normal, "TertiaryTextBrush", margin: new Thickness(0, 3, 0, 0)));

            root.Children.Add(SecureLoginWindow.Label("Yeni Şifre (Tekrar)", 13, FontWeights.SemiBold, "PrimaryTextBrush", margin: new Thickness(0, 12, 0, 4)));
            _confirm = Box();
            root.Children.Add(_confirm);

            _error = SecureLoginWindow.Label(string.Empty, 12, FontWeights.Normal, "ErrorBrush", margin: new Thickness(0, 10, 0, 0), wrap: true);
            _error.Visibility = Visibility.Collapsed;
            root.Children.Add(_error);

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 18, 0, 0) };
            var cancel = new Button { Content = "Vazgeç", Width = 100, Height = 36, Margin = new Thickness(0, 0, 10, 0), IsCancel = true, BorderThickness = new Thickness(0) };
            cancel.SetResourceReference(BackgroundProperty, "SidebarBackgroundBrush");
            cancel.SetResourceReference(ForegroundProperty, "PrimaryTextBrush");
            _save = new Button { Content = "Şifreyi Kaydet", Width = 130, Height = 36, IsDefault = true, Foreground = Brushes.White, BorderThickness = new Thickness(0) };
            _save.SetResourceReference(BackgroundProperty, "SuccessBrush");
            _save.Click += async (_, _) => await SaveAsync();
            buttons.Children.Add(cancel);
            buttons.Children.Add(_save);
            root.Children.Add(buttons);

            Content = root;
            Loaded += (_, _) => (_current ?? _new).Focus();
        }

        private static PasswordBox Box() =>
            new PasswordBox { Height = 34, Padding = new Thickness(6, 0, 6, 0), VerticalContentAlignment = VerticalAlignment.Center };

        private async Task SaveAsync()
        {
            string current = _knownCurrentPassword ?? _current!.Password;
            string next = _new.Password;

            if (_current != null && current.Length == 0) { ShowError("Mevcut şifrenizi girin."); return; }
            string? problem = Session.ValidateNewPassword(_user.Username, next);
            if (problem != null) { ShowError(problem); return; }
            if (next != _confirm.Password) { ShowError("Yeni şifreler eşleşmiyor."); return; }
            if (next == current) { ShowError("Yeni şifre eskisiyle aynı olamaz."); return; }

            _save.IsEnabled = false;
            try
            {
                if (!await App.UserService.ChangePasswordAsync(_user.Id, current, next))
                {
                    ShowError("Mevcut şifre hatalı.");
                    _save.IsEnabled = true;
                    return;
                }
            }
            catch (Exception ex)
            {
                ShowError($"Şifre kaydedilemedi: {ex.Message}");
                _save.IsEnabled = true;
                return;
            }

            MessageBox.Show("Şifreniz değiştirildi.", "Şifre Değiştir", MessageBoxButton.OK, MessageBoxImage.Information);
            DialogResult = true;
        }

        private void ShowError(string message)
        {
            _error.Text = message;
            _error.Visibility = Visibility.Visible;
        }
    }
}
