using System;
using System.IO;

namespace Zimmet_Bakim_Takip.Utilities
{
    /// <summary>
    /// Giriş ekranında kolaylık için son kullanıcı adını hatırlar. Şifre asla saklanmaz.
    /// </summary>
    public static class LastLogin
    {
        private static string FilePath => Path.Combine(CompanyLogo.Folder, "last_login.txt");

        public static string? Load()
        {
            try
            {
                if (!File.Exists(FilePath)) return null;
                string name = File.ReadAllText(FilePath).Trim();
                return name.Length is > 0 and <= 100 ? name : null;
            }
            catch
            {
                return null;
            }
        }

        public static void Save(string username)
        {
            try
            {
                Directory.CreateDirectory(CompanyLogo.Folder);
                File.WriteAllText(FilePath, username);
            }
            catch
            {
                // Hatırlanamazsa kullanıcı adı bir sonraki girişte elle yazılır
            }
        }
    }
}
