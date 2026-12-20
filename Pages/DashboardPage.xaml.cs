using System;
using System.Linq;
using System.Windows.Controls;
using Zimmet_Bakim_Takip.Models;
using Zimmet_Bakim_Takip.Services;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Input;
using Zimmet_Bakim_Takip.Dialogs;
using Zimmet_Bakim_Takip.Utilities;

namespace Zimmet_Bakim_Takip.Pages
{
    public partial class DashboardPage : Page
    {
        private readonly ICihazService _cihazService;
        private readonly IBakimService _bakimService;
        private readonly IMaintenanceService _maintenanceService;
        private readonly IZimmetService _zimmetService;

        public DashboardPage(ICihazService cihazService = null, IBakimService bakimService = null, IMaintenanceService maintenanceService = null, IZimmetService zimmetService = null)
        {
            InitializeComponent();
            _cihazService = cihazService ?? App.CihazService;
            _bakimService = bakimService ?? App.BakimService;
            _maintenanceService = maintenanceService ?? App.MaintenanceService;
            _zimmetService = zimmetService ?? App.ZimmetService;
            LoadDashboardData();
        }

        private async void LoadDashboardData()
        {
            try
            {
                // İstatistikleri yükle
                var devices = await _cihazService.GetAllDevicesAsync();
                
                // Toplam cihaz sayısı
                TotalDevicesText.Text = devices.Count.ToString();

                // Zimmetli cihaz sayısı
                var assignments = await _zimmetService.GetAllAsync();
                AssignedDevicesText.Text = assignments.Count(a => a.Status == "Aktif").ToString();

                // Bakımdaki cihaz sayısı (cihaz durumundan; bakım kaydı sayısı değil)
                MaintenanceDevicesText.Text = devices.Count(d => d.Status == "InMaintenance").ToString();

                // Son zimmet işlemleri
                if (_zimmetService != null)
                {
                    try
                    {
                        var recentAssignments = await _zimmetService.GetRecentAssignmentsAsync(5);
                        
                        // Verilerin olduğunu kontrol et
                        if (recentAssignments != null)
                        {
                            // Sonuçları dönüştür
                            var recentAssignmentsViewModel = recentAssignments.Select(a => new
                            {
                                DeviceName = a?.Device?.Name ?? "Bilinmeyen Cihaz",
                                PersonnelName = a?.Personnel?.FullName ?? "Bilinmeyen Personel", 
                                Date = a?.AssignmentDate.ToString("dd.MM.yyyy") ?? "Tarih Bilinmiyor"
                            }).ToList();
                            
                            RecentAssignmentsList.ItemsSource = recentAssignmentsViewModel;
                        }
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"Zimmet bilgileri yüklenirken hata: {ex.Message}");
                        // Hata mesajını gösterme, sadece bu kısmı atla
                    }
                }

                // Bakım ve garanti hatırlatmaları
                var records = await _maintenanceService.GetAllMaintenanceRecordsAsync();
                var reminders = Hatirlatmalar.Olustur(devices, records);
                RemindersList.ItemsSource = reminders;
                NoRemindersText.Visibility = reminders.Count == 0 ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                UpcomingMaintenanceText.Text = reminders.Count.ToString();
                int overdue = reminders.Count(r => r.Onem == "Error");
                ReminderCardLabel.Text = overdue > 0 ? $"Hatırlatma ({overdue} gecikmiş)" : "Hatırlatma";
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show(
                    $"Veriler yüklenirken bir hata oluştu: {ex.Message}",
                    "Hata",
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Error);
            }
        }

        private void RemindersList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (RemindersList.SelectedItem is Hatirlatma reminder)
            {
                new DeviceHistoryWindow(reminder.Device) { Owner = System.Windows.Window.GetWindow(this) }.ShowDialog();
            }
        }

        private async void btnExportExcel_Click(object sender, System.Windows.RoutedEventArgs e)
        {
            var dialog = new Microsoft.Win32.SaveFileDialog
            {
                Title = "Excel Raporunu Kaydet",
                Filter = "Excel Çalışma Kitabı (*.xlsx)|*.xlsx",
                FileName = $"ZimmetBakim_Rapor_{DateTime.Now:yyyy-MM-dd}.xlsx",
                InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
            };
            if (dialog.ShowDialog() != true) return;

            btnExportExcel.IsEnabled = false;
            try
            {
                var devices = await _cihazService.GetAllDevicesAsync();
                var personnel = await App.PersonelService.GetAllAsync();
                var assignments = await _zimmetService.GetAllAsync();
                var records = (await _maintenanceService.GetAllMaintenanceRecordsAsync()).ToList();

                ExcelRaporu.Olustur(devices, personnel, assignments, records).Save(dialog.FileName);

                var answer = System.Windows.MessageBox.Show(
                    $"Rapor kaydedildi:\n{dialog.FileName}\n\nŞimdi açılsın mı?",
                    "Excel Raporu", System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Information);
                if (answer == System.Windows.MessageBoxResult.Yes)
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(dialog.FileName) { UseShellExecute = true });
                }
            }
            catch (System.IO.IOException ex)
            {
                System.Windows.MessageBox.Show(
                    $"Dosya yazılamadı. Dosya Excel'de açıksa kapatıp tekrar deneyin.\n\n{ex.Message}",
                    "Excel Raporu", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show($"Rapor oluşturulurken hata oluştu: {ex.Message}",
                    "Hata", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
            }
            finally
            {
                btnExportExcel.IsEnabled = true;
            }
        }

        private async void btnGenerateSampleData_Click(object sender, System.Windows.RoutedEventArgs e)
        {
            try
            {
                btnGenerateSampleData.IsEnabled = false;
                btnGenerateSampleData.Content = "Veriler Oluşturuluyor...";
                
                // Örnek verileri oluştur
                await SampleDataGenerator.GenerateAllSampleData();
                
                // Verileri yeniden yükle
                LoadDashboardData();
                
                System.Windows.MessageBox.Show(
                    "Örnek veriler başarıyla oluşturuldu.",
                    "Bilgi",
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show(
                    $"Örnek veriler oluşturulurken bir hata oluştu: {ex.Message}",
                    "Hata",
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Error);
            }
            finally
            {
                btnGenerateSampleData.IsEnabled = true;
                btnGenerateSampleData.Content = "Örnek Veri Oluştur";
            }
        }
    }
} 