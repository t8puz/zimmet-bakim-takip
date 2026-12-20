using System;
using System.IO;
using System.Linq;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Zimmet_Bakim_Takip.Utilities
{
    /// <summary>
    /// Firma logosu: Belgeler\ZimmetBakimTakip\company_logo.(png|jpg|jpeg|bmp) olarak saklanır,
    /// zimmet tutanağında ve ayarlar sayfasında kullanılır.
    /// </summary>
    public static class CompanyLogo
    {
        private static readonly string[] AllowedExtensions = { ".png", ".jpg", ".jpeg", ".bmp" };
        private const long MaxBytes = 5 * 1024 * 1024;

        public static string Folder =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "ZimmetBakimTakip");

        public static string FileDialogFilter => "Resim dosyaları (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp";

        public static string? FindPath() =>
            Directory.Exists(Folder)
                ? Directory.GetFiles(Folder, "company_logo.*")
                    .FirstOrDefault(f => AllowedExtensions.Contains(Path.GetExtension(f).ToLowerInvariant()))
                : null;

        /// <summary>Logoyu belleğe yükler (dosyayı kilitlemez). Yoksa veya okunamazsa null.</summary>
        public static ImageSource? Load()
        {
            string? path = FindPath();
            if (path == null) return null;
            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
                bmp.UriSource = new Uri(path);
                bmp.EndInit();
                bmp.Freeze();
                return bmp;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>Seçilen resmi firma logosu olarak kopyalar; eski logoyu siler.</summary>
        public static void Set(string sourcePath)
        {
            string ext = Path.GetExtension(sourcePath).ToLowerInvariant();
            if (!AllowedExtensions.Contains(ext))
                throw new InvalidOperationException("Sadece PNG, JPG veya BMP resimleri kullanılabilir.");
            if (new FileInfo(sourcePath).Length > MaxBytes)
                throw new InvalidOperationException("Logo dosyası 5 MB'tan büyük olamaz.");

            // Dosyanın gerçekten okunabilir bir resim olduğunu doğrula
            var probe = new BitmapImage();
            probe.BeginInit();
            probe.CacheOption = BitmapCacheOption.OnLoad;
            probe.UriSource = new Uri(sourcePath);
            probe.EndInit();

            Directory.CreateDirectory(Folder);
            string target = Path.Combine(Folder, "company_logo" + ext);
            string temp = target + ".tmp";
            File.Copy(sourcePath, temp, true);
            Remove();
            File.Move(temp, target);
        }

        public static void Remove()
        {
            if (!Directory.Exists(Folder)) return;
            foreach (var f in Directory.GetFiles(Folder, "company_logo.*")
                         .Where(f => AllowedExtensions.Contains(Path.GetExtension(f).ToLowerInvariant())))
            {
                File.Delete(f);
            }
        }
    }
}
