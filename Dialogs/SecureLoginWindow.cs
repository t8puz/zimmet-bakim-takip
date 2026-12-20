using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Zimmet_Bakim_Takip.Models;
using Zimmet_Bakim_Takip.Services;
using Zimmet_Bakim_Takip.Utilities;

namespace Zimmet_Bakim_Takip.Dialogs
{
    /// <summary>
    /// Uygulama açılışında ve "Çıkış" sonrasında gösterilen giriş penceresi.
    /// Başarılı girişte <see cref="Session.CurrentUser"/> dolar ve DialogResult = true olur.
    /// Kayıt olma ya da şifresiz giriş yoktur; kullanıcıları yönetici Ayarlar > Kullanıcı Yönetimi'nden ekler.
    /// </summary>
    public class SecureLoginWindow : Window
    {
        private const int MaxAttempts = 5;
        private static readonly TimeSpan LockDuration = TimeSpan.FromSeconds(30);

        // Pencere yeniden açılsa da (Çıkış → tekrar giriş) deneme sayısı korunur
        private static int _failedAttempts;
        private static DateTime _lockedUntil = DateTime.MinValue;

        private readonly TextBox _username;
        private readonly PasswordBox _password;
        private readonly TextBlock _error;
        private readonly Button _loginButton;
        private readonly DispatcherTimer _lockTimer;

        public SecureLoginWindow(string? lastUsername = null)
        {
            Title = "Zimmet & Bakım Takip - Giriş";
            Width = 400;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            SetResourceReference(BackgroundProperty, "BackgroundBrush");

            var root = new StackPanel { Margin = new Thickness(32, 28, 32, 28) };

            var logo = CompanyLogo.Load();
            if (logo != null)
            {
                root.Children.Add(new Border
                {
                    Background = Brushes.White,
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(6),
                    Width = 72,
                    Height = 72,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 0, 0, 12),
                    Child = new Image { Source = logo, Stretch = Stretch.Uniform }
                });
            }

            root.Children.Add(Label(CompanyLogo.CompanyName() ?? "Zimmet & Bakım", 18, FontWeights.SemiBold, "PrimaryTextBrush", HorizontalAlignment.Center));
            root.Children.Add(Label("Zimmet & Bakım Takip Sistemi", 12, FontWeights.Normal, "TertiaryTextBrush", HorizontalAlignment.Center, new Thickness(0, 2, 0, 22)));

            root.Children.Add(Label("Kullanıcı Adı", 13, FontWeights.SemiBold, "PrimaryTextBrush", margin: new Thickness(0, 0, 0, 4)));
            _username = new TextBox { Height = 34, Padding = new Thickness(6, 0, 6, 0), VerticalContentAlignment = VerticalAlignment.Center, Text = lastUsername ?? string.Empty };
            root.Children.Add(_username);

            root.Children.Add(Label("Şifre", 13, FontWeights.SemiBold, "PrimaryTextBrush", margin: new Thickness(0, 12, 0, 4)));
            _password = new PasswordBox { Height = 34, Padding = new Thickness(6, 0, 6, 0), VerticalContentAlignment = VerticalAlignment.Center };
            root.Children.Add(_password);

            _error = Label(string.Empty, 12, FontWeights.Normal, "ErrorBrush", margin: new Thickness(0, 10, 0, 0));
            _error.TextWrapping = TextWrapping.Wrap;
            _error.Visibility = Visibility.Collapsed;
            root.Children.Add(_error);

            _loginButton = new Button
            {
                Content = "Giriş Yap",
                Height = 40,
                Margin = new Thickness(0, 18, 0, 0),
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0),
                FontWeight = FontWeights.SemiBold,
                IsDefault = true
            };
            _loginButton.SetResourceReference(BackgroundProperty, "PrimaryBrush");
            _loginButton.Click += async (_, _) => await TryLoginAsync();
            root.Children.Add(_loginButton);

            root.Children.Add(Label("Şifrenizi unuttuysanız bir yöneticiden Ayarlar > Kullanıcı Yönetimi'nden sıfırlamasını isteyin.",
                11, FontWeights.Normal, "TertiaryTextBrush", HorizontalAlignment.Center, new Thickness(0, 14, 0, 0), wrap: true));

            Content = root;

            _lockTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _lockTimer.Tick += (_, _) => UpdateLockState();

            Loaded += (_, _) =>
            {
                if (string.IsNullOrEmpty(_username.Text)) _username.Focus(); else _password.Focus();
                UpdateLockState();
            };
            Closed += (_, _) => _lockTimer.Stop();
        }

        private async Task TryLoginAsync()
        {
            if (IsLocked()) { UpdateLockState(); return; }

            string username = _username.Text.Trim();
            string password = _password.Password;
            if (username.Length == 0 || password.Length == 0)
            {
                ShowError("Kullanıcı adı ve şifre girin.");
                return;
            }

            _loginButton.IsEnabled = false;
            User? user;
            try
            {
                user = await App.UserService.AuthenticateAsync(username, password);
            }
            catch (Exception ex)
            {
                ShowError($"Giriş yapılamadı: {ex.Message}");
                _loginButton.IsEnabled = true;
                return;
            }

            if (user == null)
            {
                _failedAttempts++;
                _password.Clear();
                if (_failedAttempts >= MaxAttempts)
                {
                    _failedAttempts = 0;
                    _lockedUntil = DateTime.Now + LockDuration;
                    UpdateLockState();
                }
                else
                {
                    // Hangi bilginin yanlış olduğu bilerek söylenmez
                    ShowError($"Kullanıcı adı veya şifre hatalı. Kalan deneme: {MaxAttempts - _failedAttempts}");
                    _loginButton.IsEnabled = true;
                }
                return;
            }

            if (!Session.IsAllowed(user))
            {
                _password.Clear();
                ShowError("Bu hesabın uygulamaya giriş yetkisi yok. Yalnızca Yönetici ve IT Direktörü rolleri girebilir.");
                _loginButton.IsEnabled = true;
                return;
            }

            _failedAttempts = 0;

            if (Session.MustChangePassword(user.Username, password))
            {
                var change = new ChangePasswordDialog(user, password, forced: true) { Owner = this };
                if (change.ShowDialog() != true)
                {
                    _password.Clear();
                    ShowError("Devam etmek için şifrenizi değiştirmeniz gerekiyor.");
                    _loginButton.IsEnabled = true;
                    return;
                }
            }

            Session.Start(user);
            DialogResult = true;
        }

        private bool IsLocked() => DateTime.Now < _lockedUntil;

        private void UpdateLockState()
        {
            if (IsLocked())
            {
                int seconds = (int)Math.Ceiling((_lockedUntil - DateTime.Now).TotalSeconds);
                ShowError($"Çok fazla hatalı deneme. {seconds} saniye sonra tekrar deneyin.");
                _loginButton.IsEnabled = false;
                if (!_lockTimer.IsEnabled) _lockTimer.Start();
            }
            else if (_lockTimer.IsEnabled)
            {
                _lockTimer.Stop();
                _error.Visibility = Visibility.Collapsed;
                _loginButton.IsEnabled = true;
                _password.Focus();
            }
        }

        private void ShowError(string message)
        {
            _error.Text = message;
            _error.Visibility = Visibility.Visible;
        }

        internal static TextBlock Label(string text, double size, FontWeight weight, string brushKey,
            HorizontalAlignment align = HorizontalAlignment.Left, Thickness? margin = null, bool wrap = false)
        {
            var block = new TextBlock
            {
                Text = text,
                FontSize = size,
                FontWeight = weight,
                HorizontalAlignment = align,
                Margin = margin ?? new Thickness(0),
                TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap,
                TextAlignment = align == HorizontalAlignment.Center ? TextAlignment.Center : TextAlignment.Left
            };
            block.SetResourceReference(TextBlock.ForegroundProperty, brushKey);
            return block;
        }
    }
}
