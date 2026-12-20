using System;
using System.Collections.Generic;
using System.Linq;
using Zimmet_Bakim_Takip.Models;

namespace Zimmet_Bakim_Takip.Utilities
{
    /// <summary>
    /// Dashboard'daki "Excel Raporu": tüm listeleri tek çalışma kitabında ayrı sayfalara yazar.
    /// </summary>
    public static class ExcelRaporu
    {
        private const string Aktif = "Aktif";

        public static XlsxWriter Olustur(
            IReadOnlyCollection<Device> devices,
            IReadOnlyCollection<Personnel> personnel,
            IReadOnlyCollection<Assignment> assignments,
            IReadOnlyCollection<MaintenanceRecord> records)
        {
            var activeByDevice = assignments
                .Where(a => a.Status == Aktif)
                .GroupBy(a => a.DeviceId)
                .ToDictionary(g => g.Key, g => g.First());
            var activeCountByPerson = assignments
                .Where(a => a.Status == Aktif)
                .GroupBy(a => a.PersonnelId)
                .ToDictionary(g => g.Key, g => g.Count());
            var maintenanceCost = records
                .Where(r => r.Status != "İptal Edildi")
                .GroupBy(r => r.DeviceId)
                .ToDictionary(g => g.Key, g => g.Sum(r => r.Cost ?? 0));
            var deviceNames = devices.ToDictionary(d => d.Id, d => d.Name);

            var xlsx = new XlsxWriter();

            xlsx.AddSheet("Cihazlar",
                new[] { "Cihaz Adı", "Türü", "Marka", "Model", "Seri No", "Kategori", "Departman", "Konum", "Durum",
                        "Şu An Kimde", "Alış Tarihi", "Alış Fiyatı (₺)", "Garanti Bitişi", "Sonraki Bakım", "Toplam Bakım Maliyeti (₺)",
                        "Tedarikçi", "Notlar" },
                devices.OrderBy(d => d.Name).Select(d => new object?[]
                {
                    d.Name, d.Type, d.Brand, d.Model, d.SerialNumber, d.Category, d.Department, d.Location, d.Durum,
                    activeByDevice.TryGetValue(d.Id, out var a) ? a.Personnel?.FullName : null,
                    d.PurchaseDate,
                    d.PurchasePrice.HasValue ? new XlsxWriter.Money(d.PurchasePrice.Value) : null,
                    d.WarrantyExpiryDate,
                    d.NextMaintenanceDate,
                    maintenanceCost.TryGetValue(d.Id, out var cost) && cost > 0 ? new XlsxWriter.Money(cost) : null,
                    d.Supplier, d.Notes
                }));

            xlsx.AddSheet("Personel",
                new[] { "Adı Soyadı", "Departman", "Görevi", "E-posta", "Telefon", "Aktif Zimmet Sayısı", "Durum" },
                personnel.OrderBy(p => p.FirstName).ThenBy(p => p.LastName).Select(p => new object?[]
                {
                    p.FullName, p.Department, p.Position, p.Email, p.Phone,
                    activeCountByPerson.TryGetValue(p.Id, out var n) ? n : 0,
                    p.IsActive ? "Aktif" : "Pasif"
                }));

            xlsx.AddSheet("Zimmetler",
                new[] { "No", "Cihaz", "Seri No", "Personel", "Departman", "Zimmet Tarihi", "İade Tarihi", "Gün", "Durum", "Açıklama / Notlar" },
                assignments.OrderByDescending(a => a.AssignmentDate).Select(a => new object?[]
                {
                    a.Id,
                    a.Device?.Name ?? (deviceNames.TryGetValue(a.DeviceId, out var dn) ? dn : null),
                    a.Device?.SerialNumber,
                    a.Personnel?.FullName,
                    a.Personnel?.Department ?? a.Department,
                    a.AssignmentDate,
                    a.ReturnDate,
                    Days(a),
                    a.Status,
                    JoinNotes(a.Description, a.Notes)
                }));

            xlsx.AddSheet("Bakımlar",
                new[] { "Cihaz", "Bakım Türü", "Bakım Tarihi", "Sonraki Bakım", "Teknisyen", "Maliyet (₺)", "Durum", "Açıklama", "Notlar" },
                records.OrderByDescending(r => r.MaintenanceDate).Select(r => new object?[]
                {
                    r.Device?.Name ?? (deviceNames.TryGetValue(r.DeviceId, out var dn) ? dn : null),
                    r.MaintenanceType, r.MaintenanceDate, r.NextMaintenanceDate, r.TechnicianName,
                    r.Cost.HasValue ? new XlsxWriter.Money(r.Cost.Value) : null,
                    r.Status, r.Description, r.Notes
                }));

            xlsx.AddSheet("Hatırlatmalar",
                new[] { "Uyarı", "Cihaz", "Tarih", "Kalan / Geçen", "Ayrıntı" },
                Hatirlatmalar.Olustur(devices, records).Select(h => new object?[]
                {
                    h.Baslik, h.DeviceName, h.Tarih, h.KalanMetni, h.Detay
                }));

            return xlsx;
        }

        // Zimmette kalınan gün: aktifse bugüne kadar, kapanmışsa iade tarihine kadar; bilinmiyorsa boş
        private static int? Days(Assignment a)
        {
            if (a.Status == Aktif) return Math.Max(0, (DateTime.Today - a.AssignmentDate.Date).Days);
            if (a.ReturnDate.HasValue && a.Status != "İptal Edildi")
                return Math.Max(0, (a.ReturnDate.Value.Date - a.AssignmentDate.Date).Days);
            return null;
        }

        private static string JoinNotes(string? description, string? notes) =>
            string.Join(" | ", new[] { description, notes }.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s!.Trim()).Distinct());
    }
}
