using System;
using System.Collections.Generic;
using System.Linq;
using Zimmet_Bakim_Takip.Models;

namespace Zimmet_Bakim_Takip.Utilities
{
    public enum HatirlatmaTuru
    {
        GecikmisBakim,
        YaklasanBakim,
        GarantiBitiyor,
        GarantiBitti
    }

    public sealed class Hatirlatma
    {
        public Device Device { get; init; } = null!;
        public HatirlatmaTuru Tur { get; init; }
        public DateTime Tarih { get; init; }
        public string Detay { get; init; } = string.Empty;

        public string DeviceName => Device.Name;
        public int KalanGun => (Tarih.Date - DateTime.Today).Days;

        public string Baslik => Tur switch
        {
            HatirlatmaTuru.GecikmisBakim => "Bakım gecikti",
            HatirlatmaTuru.YaklasanBakim => "Bakım yaklaşıyor",
            HatirlatmaTuru.GarantiBitiyor => "Garanti bitiyor",
            _ => "Garanti bitti"
        };

        public string KalanMetni => KalanGun switch
        {
            0 => "bugün",
            < 0 => $"{-KalanGun} gün önce",
            _ => $"{KalanGun} gün kaldı"
        };

        public string TarihMetni => Tarih.ToString("dd.MM.yyyy");

        /// <summary>Dashboard'da renk seçimi için: Error, Warning veya Info.</summary>
        public string Onem => Tur switch
        {
            HatirlatmaTuru.GecikmisBakim or HatirlatmaTuru.GarantiBitti => "Error",
            HatirlatmaTuru.YaklasanBakim => "Warning",
            _ => "Info"
        };
    }

    /// <summary>
    /// Bakım ve garanti hatırlatmalarını cihaz ve bakım kayıtlarından üretir.
    /// </summary>
    public static class Hatirlatmalar
    {
        public const int VarsayilanGun = 30;

        public static List<Hatirlatma> Olustur(
            IEnumerable<Device> devices,
            IEnumerable<MaintenanceRecord> records,
            int gunOnce = VarsayilanGun)
        {
            var today = DateTime.Today;
            var limit = today.AddDays(gunOnce);
            var result = new List<Hatirlatma>();

            // Her cihaz için yalnızca en son (iptal edilmemiş) bakım kaydının "sonraki bakım" tarihi geçerlidir;
            // eski kayıtlardaki tarihler yeni bir bakımla zaten karşılanmıştır.
            var sonBakimlar = records
                .Where(r => r.Status != "İptal Edildi")
                .GroupBy(r => r.DeviceId)
                .ToDictionary(
                    g => g.Key,
                    g => g.OrderByDescending(r => r.MaintenanceDate)
                          .ThenByDescending(r => r.NextMaintenanceDate)
                          .First());

            foreach (var device in devices.Where(d => d.IsActive && d.Status != "Retired"))
            {
                DateTime? sonraki;
                string detay;
                if (sonBakimlar.TryGetValue(device.Id, out var son))
                {
                    sonraki = son.NextMaintenanceDate;
                    detay = string.IsNullOrWhiteSpace(son.MaintenanceType)
                        ? $"Son bakım: {son.MaintenanceDate:dd.MM.yyyy}"
                        : $"{son.MaintenanceType} • son bakım {son.MaintenanceDate:dd.MM.yyyy}";
                }
                else
                {
                    sonraki = device.NextMaintenanceDate;
                    detay = "Planlanan bakım";
                }

                if (sonraki.HasValue && sonraki.Value.Date <= limit)
                {
                    result.Add(new Hatirlatma
                    {
                        Device = device,
                        Tur = sonraki.Value.Date < today ? HatirlatmaTuru.GecikmisBakim : HatirlatmaTuru.YaklasanBakim,
                        Tarih = sonraki.Value.Date,
                        Detay = detay
                    });
                }

                if (device.WarrantyExpiryDate.HasValue)
                {
                    var garanti = device.WarrantyExpiryDate.Value.Date;
                    // Biten garanti, bittikten sonra bir süre daha hatırlatılır; sonra listeden düşer
                    if (garanti >= today && garanti <= limit)
                    {
                        result.Add(new Hatirlatma { Device = device, Tur = HatirlatmaTuru.GarantiBitiyor, Tarih = garanti, Detay = "Garanti bitiş tarihi" });
                    }
                    else if (garanti < today && garanti >= today.AddDays(-gunOnce))
                    {
                        result.Add(new Hatirlatma { Device = device, Tur = HatirlatmaTuru.GarantiBitti, Tarih = garanti, Detay = "Garanti süresi doldu" });
                    }
                }
            }

            // Önce gecikmişler, sonra tarihe göre
            return result
                .OrderBy(h => h.Tur is HatirlatmaTuru.GecikmisBakim or HatirlatmaTuru.GarantiBitti ? 0 : 1)
                .ThenBy(h => h.Tarih)
                .ToList();
        }
    }
}
