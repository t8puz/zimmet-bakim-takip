using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Zimmet_Bakim_Takip.Database;
using Zimmet_Bakim_Takip.Models;

namespace Zimmet_Bakim_Takip.Services
{
    public class ZimmetService : IZimmetService
    {
        private readonly AppDbContext _context;

        public ZimmetService(AppDbContext context)
        {
            _context = context;
        }

        public async Task<List<Assignment>> GetAllAsync()
        {
            return await _context.Assignments
                .Include(a => a.Device)
                .Include(a => a.Personnel)
                .ToListAsync();
        }

        public async Task<Assignment?> GetByIdAsync(int id)
        {
            return await _context.Assignments
                .Include(a => a.Device)
                .Include(a => a.Personnel)
                .FirstOrDefaultAsync(a => a.Id == id);
        }

        /// <summary>
        /// Aynı cihazın aynı anda birden fazla aktif zimmeti olamaz.
        /// </summary>
        private async Task EnsureDeviceNotAlreadyAssignedAsync(Assignment zimmet)
        {
            if (zimmet.Status != ActiveStatus) return;

            var existing = await _context.Assignments
                .AsNoTracking()
                .Include(a => a.Personnel)
                .FirstOrDefaultAsync(a => a.DeviceId == zimmet.DeviceId
                                          && a.Status == ActiveStatus
                                          && a.Id != zimmet.Id);
            if (existing != null)
            {
                string kime = existing.Personnel?.FullName ?? "başka bir personel";
                throw new InvalidOperationException(
                    $"Bu cihaz zaten {kime} üzerine aktif olarak zimmetli. " +
                    "Önce mevcut zimmeti 'Tamamlandı' veya 'İptal Edildi' olarak kapatın.");
            }
        }

        private const string ActiveStatus = "Aktif";

        public async Task<bool> AddAsync(Assignment zimmet)
        {
            await EnsureDeviceNotAlreadyAssignedAsync(zimmet);

            try
            {
                await _context.Assignments.AddAsync(zimmet);
                await _context.SaveChangesAsync();
                await SyncDeviceStatusAsync(zimmet.DeviceId);
                return true;
            }
            catch (Exception)
            {
                // Başarısız kayıt izleyicide kalmasın, sonraki işlemleri bozmasın
                _context.ChangeTracker.Clear();
                return false;
            }
        }

        public async Task<bool> UpdateAsync(Assignment zimmet)
        {
            try
            {
                await EnsureDeviceNotAlreadyAssignedAsync(zimmet);
            }
            catch (InvalidOperationException)
            {
                // Diyalog izlenen nesneyi değiştirmiş olabilir; kaydedilmemiş değişiklikler
                // sonraki bir SaveChanges ile yanlışlıkla yazılmasın
                _context.ChangeTracker.Clear();
                throw;
            }

            try
            {
                // Cihaz değiştirildiyse eski cihazın durumunu da güncelleyebilmek için sakla
                int previousDeviceId = zimmet.DeviceId;
                if (_context.Entry(zimmet).State != EntityState.Detached)
                {
                    previousDeviceId = _context.Entry(zimmet).Property(a => a.DeviceId).OriginalValue;
                }

                _context.Assignments.Update(zimmet);
                await _context.SaveChangesAsync();

                await SyncDeviceStatusAsync(zimmet.DeviceId);
                if (previousDeviceId != zimmet.DeviceId)
                {
                    await SyncDeviceStatusAsync(previousDeviceId);
                }
                return true;
            }
            catch (Exception)
            {
                _context.ChangeTracker.Clear();
                return false;
            }
        }

        public async Task<bool> DeleteAsync(int id)
        {
            try
            {
                var zimmet = await GetByIdAsync(id);
                if (zimmet == null) return false;

                int deviceId = zimmet.DeviceId;
                _context.Assignments.Remove(zimmet);
                await _context.SaveChangesAsync();
                await SyncDeviceStatusAsync(deviceId);
                return true;
            }
            catch (Exception)
            {
                _context.ChangeTracker.Clear();
                return false;
            }
        }

        public async Task<List<Assignment>> GetZimmetlerByPersonelIdAsync(int personelId)
        {
            return await _context.Assignments
                .Include(a => a.Device)
                .Include(a => a.Personnel)
                .Where(a => a.PersonnelId == personelId)
                .ToListAsync();
        }

        public async Task<List<Assignment>> GetZimmetlerByCihazIdAsync(int cihazId)
        {
            return await _context.Assignments
                .Include(a => a.Device)
                .Include(a => a.Personnel)
                .Where(a => a.DeviceId == cihazId)
                .ToListAsync();
        }
        
        /// <summary>
        /// Cihazın durumunu aktif zimmet kayıtlarıyla uyumlu tutar (Available / Assigned).
        /// Bakımda, hasarlı veya emekli cihazların durumuna dokunmaz.
        /// </summary>
        private async Task SyncDeviceStatusAsync(int deviceId)
        {
            try
            {
                var device = await _context.Devices.FindAsync(deviceId);
                if (device == null) return;

                if (device.Status != "Available" && device.Status != "Assigned") return;

                bool hasActiveAssignment = await _context.Assignments
                    .AnyAsync(a => a.DeviceId == deviceId && a.Status == "Aktif");

                string newStatus = hasActiveAssignment ? "Assigned" : "Available";
                if (device.Status != newStatus)
                {
                    device.Status = newStatus;
                    device.UpdatedAt = DateTime.Now;
                    await _context.SaveChangesAsync();
                }
            }
            catch (Exception)
            {
                // Durum senkronizasyonu başarısız olsa bile zimmet kaydı geçerli kalır
            }
        }

        private const string CompletedStatus = "Tamamlandı";

        public async Task<bool> ReturnAsync(int id, DateTime returnDate, string? note = null)
        {
            var zimmet = await _context.Assignments.FirstOrDefaultAsync(a => a.Id == id);
            if (zimmet == null) return false;

            if (zimmet.Status != ActiveStatus)
            {
                throw new InvalidOperationException(
                    $"Sadece aktif zimmetler iade alınabilir. Bu zimmetin durumu: {zimmet.Status}.");
            }

            if (returnDate.Date < zimmet.AssignmentDate.Date)
            {
                throw new InvalidOperationException(
                    $"İade tarihi zimmet tarihinden ({zimmet.AssignmentDate:dd.MM.yyyy}) önce olamaz.");
            }

            try
            {
                zimmet.ReturnDate = returnDate;
                zimmet.Status = CompletedStatus;
                if (!string.IsNullOrWhiteSpace(note))
                {
                    string line = $"[İade {returnDate:dd.MM.yyyy}] {note.Trim()}";
                    zimmet.Notes = string.IsNullOrWhiteSpace(zimmet.Notes) ? line : zimmet.Notes + Environment.NewLine + line;
                    if (zimmet.Notes.Length > 500) zimmet.Notes = zimmet.Notes[..500];
                }
                zimmet.UpdatedAt = DateTime.Now;
                zimmet.UpdatedBy = Environment.UserName;

                await _context.SaveChangesAsync();
                await SyncDeviceStatusAsync(zimmet.DeviceId);
                return true;
            }
            catch (Exception)
            {
                _context.ChangeTracker.Clear();
                return false;
            }
        }

        public async Task<List<Assignment>> GetRecentAssignmentsAsync(int count)
        {
            return await _context.Assignments
                .Include(a => a.Device)
                .Include(a => a.Personnel)
                .OrderByDescending(a => a.AssignmentDate)
                .Take(count)
                .ToListAsync();
        }
    }
} 