using System;
using System.Data;
using System.Data.SQLite;
using System.Diagnostics;
using System.IO;
using Dapper;

namespace Zimmet_Bakim_Takip
{
    public static class DatabaseUpdater
    {
        /// <summary>
        /// Uygulama başlangıcında veritabanını günceller, eksik sütunları ekler
        /// </summary>
        public static void UpdateDatabase(string connectionString)
        {
            try
            {
                Debug.WriteLine("DatabaseUpdater: Veritabanı güncellemesi başlatılıyor...");
                
                // SQLite bağlantısı oluştur
                using (IDbConnection connection = new SQLiteConnection(connectionString))
                {
                    connection.Open();
                    Debug.WriteLine("DatabaseUpdater: Veritabanına bağlantı kuruldu.");
                    
                    // Zimmet (Assignments) tablosu kontrolü
                    if (TableExists(connection, "Assignments"))
                    {
                        // Description sütunu ekle
                        if (!ColumnExists(connection, "Assignments", "Description"))
                        {
                            connection.Execute("ALTER TABLE Assignments ADD COLUMN Description TEXT");
                            Debug.WriteLine("DatabaseUpdater: Assignments tablosuna Description sütunu eklendi.");
                        }
                        
                        // IsActive sütunu ekle
                        if (!ColumnExists(connection, "Assignments", "IsActive"))
                        {
                            connection.Execute("ALTER TABLE Assignments ADD COLUMN IsActive INTEGER DEFAULT 1");
                            Debug.WriteLine("DatabaseUpdater: Assignments tablosuna IsActive sütunu eklendi.");
                        }
                    }
                    else
                    {
                        Debug.WriteLine("DatabaseUpdater: Assignments tablosu bulunamadı!");
                    }
                    
                    // Maintenances tablosu: eski veritabanlarında EnsureCreated sonradan eklenen
                    // tabloları oluşturmadığı için eksik kalabiliyor (veri temizleme bu tabloyu kullanır)
                    if (!TableExists(connection, "Maintenances") && TableExists(connection, "Devices"))
                    {
                        connection.Execute(@"
                            CREATE TABLE ""Maintenances"" (
                                ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_Maintenances"" PRIMARY KEY AUTOINCREMENT,
                                ""DeviceId"" INTEGER NOT NULL,
                                ""MaintenanceDate"" TEXT NOT NULL,
                                ""NextMaintenanceDate"" TEXT NULL,
                                ""MaintenanceType"" TEXT NOT NULL,
                                ""Status"" TEXT NOT NULL,
                                ""Description"" TEXT NOT NULL,
                                ""Cost"" decimal(18,2) NULL,
                                ""Technician"" TEXT NOT NULL,
                                ""Company"" TEXT NOT NULL,
                                ""Department"" TEXT NOT NULL,
                                ""Notes"" TEXT NOT NULL,
                                ""CreatedAt"" TEXT NOT NULL,
                                ""UpdatedAt"" TEXT NOT NULL,
                                ""CreatedBy"" TEXT NOT NULL,
                                ""UpdatedBy"" TEXT NOT NULL,
                                CONSTRAINT ""FK_Maintenances_Devices_DeviceId"" FOREIGN KEY (""DeviceId"") REFERENCES ""Devices"" (""Id"") ON DELETE CASCADE
                            );
                            CREATE INDEX ""IX_Maintenances_DeviceId"" ON ""Maintenances"" (""DeviceId"");");
                        Debug.WriteLine("DatabaseUpdater: Eksik Maintenances tablosu oluşturuldu.");
                    }

                    if (TableExists(connection, "Devices"))
                    {
                        // Eski sürümlerden kalan Türkçe cihaz durumlarını standart kodlara çevir.
                        // Uygulama durumları İngilizce kod olarak saklar, ekranda Türkçe gösterir;
                        // karışık değerler zimmet-durum senkronunu ve filtreleri bozuyordu.
                        int normalized = connection.Execute(@"
                            UPDATE Devices SET Status = CASE Status
                                WHEN 'Müsait'   THEN 'Available'
                                WHEN 'Aktif'    THEN 'Available'
                                WHEN 'Zimmetli' THEN 'Assigned'
                                WHEN 'Bakımda'  THEN 'InMaintenance'
                                WHEN 'Arızalı'  THEN 'Damaged'
                                WHEN 'Emekli'   THEN 'Retired'
                                ELSE Status END
                            WHERE Status IN ('Müsait','Aktif','Zimmetli','Bakımda','Arızalı','Emekli')");
                        if (normalized > 0)
                        {
                            Debug.WriteLine($"DatabaseUpdater: {normalized} cihaz durumu standart koda çevrildi.");
                        }

                        // Müsait/Zimmetli durumlarını aktif zimmet kayıtlarıyla eşitle
                        if (TableExists(connection, "Assignments"))
                        {
                            connection.Execute(@"
                                UPDATE Devices SET Status = CASE
                                    WHEN EXISTS (SELECT 1 FROM Assignments a WHERE a.DeviceId = Devices.Id AND a.Status = 'Aktif')
                                    THEN 'Assigned' ELSE 'Available' END
                                WHERE Status IN ('Available','Assigned')");
                        }
                    }

                    // Boş e-postalar benzersiz indeksle çakışmasın diye NULL olarak saklanır
                    if (TableExists(connection, "Personnel"))
                    {
                        connection.Execute("UPDATE Personnel SET Email = NULL WHERE Email IS NOT NULL AND TRIM(Email) = ''");
                    }

                    Debug.WriteLine("DatabaseUpdater: Veritabanı güncellemesi tamamlandı.");
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"DatabaseUpdater HATA: {ex.Message}");
                
                if (ex.InnerException != null)
                {
                    Debug.WriteLine($"İç hata: {ex.InnerException.Message}");
                }
            }
        }
        
        private static bool TableExists(IDbConnection connection, string tableName)
        {
            var query = "SELECT name FROM sqlite_master WHERE type='table' AND name=@tableName";
            var result = connection.QueryFirstOrDefault<string>(query, new { tableName });
            return result != null;
        }
        
        private static bool ColumnExists(IDbConnection connection, string tableName, string columnName)
        {
            try
            {
                var tableInfo = connection.Query($"PRAGMA table_info({tableName})").AsList();
                foreach (var column in tableInfo)
                {
                    if (column.name?.ToString().Equals(columnName, StringComparison.OrdinalIgnoreCase) == true)
                    {
                        return true;
                    }
                }
                return false;
            }
            catch
            {
                return false;
            }
        }
    }
} 