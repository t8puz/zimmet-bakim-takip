using System;
using System.Linq;
using Zimmet_Bakim_Takip.Models;

namespace Zimmet_Bakim_Takip.Services
{
    /// <summary>
    /// Oturum açmış kullanıcı. Giriş penceresi doldurur, "Çıkış" temizler.
    /// </summary>
    public static class Session
    {
        /// <summary>Uygulamaya girebilen roller.</summary>
        public static readonly string[] AllowedRoles = { "Admin", "IT_Director" };

        // İlk kurulumda oluşturulan hesapların şifreleri; bunlarla girilirse şifre değiştirmek zorunludur
        private static readonly string[] DefaultPasswords = { "admin123", "kullanici123" };

        public const int MinPasswordLength = 8;

        public static User? CurrentUser { get; private set; }

        public static void Start(User user) => CurrentUser = user;

        public static void End() => CurrentUser = null;

        public static bool IsAllowed(User user) =>
            AllowedRoles.Contains(user.Role, StringComparer.OrdinalIgnoreCase);

        public static string RoleDisplayName(string? role) => role switch
        {
            "Admin" => "Yönetici",
            "IT_Director" => "IT Direktörü",
            "User" => "Kullanıcı",
            _ => role ?? string.Empty
        };

        public static string DisplayName(User user)
        {
            string full = $"{user.FirstName} {user.LastName}".Trim();
            return string.IsNullOrWhiteSpace(full) ? user.Username : full;
        }

        /// <summary>Bu şifre değiştirilmek zorunda mı (kurulum şifresi ya da kullanıcı adıyla aynı)?</summary>
        public static bool MustChangePassword(string username, string password) =>
            DefaultPasswords.Contains(password) ||
            string.Equals(password, username, StringComparison.OrdinalIgnoreCase);

        /// <summary>Yeni şifre kurallara uyuyorsa null, uymuyorsa Türkçe açıklama döner.</summary>
        public static string? ValidateNewPassword(string username, string password)
        {
            if (password.Length < MinPasswordLength)
                return $"Şifre en az {MinPasswordLength} karakter olmalı.";
            if (!password.Any(char.IsLetter) || !password.Any(char.IsDigit))
                return "Şifre en az bir harf ve bir rakam içermeli.";
            if (MustChangePassword(username, password))
                return "Bu şifre kullanılamaz (varsayılan şifre ya da kullanıcı adıyla aynı).";
            return null;
        }
    }
}
