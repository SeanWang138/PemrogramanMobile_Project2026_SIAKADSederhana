using System.Globalization;
using SiakadSederhana.Models;

namespace SiakadSederhana.Services
{
    public sealed class UserSessionService
    {
        private const string KeyUserType = "ActiveUserType";
        private const string KeyDosenId = "ActiveDosenId";
        private const string KeyMahasiswaId = "ActiveMahasiswaId";
        private const string KeyUserName = "ActiveUserName";
        private const string KeyUserSubtitle = "ActiveUserSubtitle";
        private const string KeyLastSyncAt = "LastSyncAt";

        public event Action? SesiBerubah;

        public string ActiveUserType { get; private set; } = string.Empty;
        public int ActiveDosenId { get; private set; }
        public int ActiveMahasiswaId { get; private set; }
        public string ActiveUserName { get; private set; } = string.Empty;
        public string ActiveUserSubtitle { get; private set; } = string.Empty;
        public DateTime? LastSyncAtUtc { get; private set; }
        public int JumlahPermohonanMenunggu { get; private set; }
        public int JumlahSyncPending { get; private set; }

        public UserSessionService()
        {
            MuatDariPreferences();
        }

        public bool SudahMemilihPeran => ActiveUserType switch
        {
            PeranPengguna.Petugas => true,
            PeranPengguna.Dosen => ActiveDosenId > 0,
            PeranPengguna.Mahasiswa => ActiveMahasiswaId > 0,
            _ => false
        };

        public string LabelPeran => ActiveUserType switch
        {
            PeranPengguna.Petugas => "Petugas Akademik",
            PeranPengguna.Dosen => "Dosen",
            PeranPengguna.Mahasiswa => "Mahasiswa",
            _ => "Belum dipilih"
        };

        public string GetRuteBeranda() => ActiveUserType switch
        {
            PeranPengguna.Dosen => "dosen/dashboard",
            PeranPengguna.Mahasiswa => "mahasiswa/dashboard",
            PeranPengguna.Petugas => "",
            _ => "pilih-pengguna"
        };

        public void SetPetugas()
        {
            ActiveUserType = PeranPengguna.Petugas;
            ActiveDosenId = 0;
            ActiveMahasiswaId = 0;
            ActiveUserName = "Petugas Akademik";
            ActiveUserSubtitle = "Mode Administrasi Data Master";
            Simpan();
        }

        public void SetDosen(int dosenId, string nama, string? subtitle = null)
        {
            ActiveUserType = PeranPengguna.Dosen;
            ActiveDosenId = dosenId;
            ActiveMahasiswaId = 0;
            ActiveUserName = nama.Trim();
            ActiveUserSubtitle = subtitle?.Trim() ?? "Dosen Wali";
            Simpan();
        }

        public void SetMahasiswa(int mahasiswaId, string nama, string? subtitle = null)
        {
            ActiveUserType = PeranPengguna.Mahasiswa;
            ActiveDosenId = 0;
            ActiveMahasiswaId = mahasiswaId;
            ActiveUserName = nama.Trim();
            ActiveUserSubtitle = subtitle?.Trim() ?? "Mahasiswa";
            Simpan();
        }

        public void Bersihkan()
        {
            ActiveUserType = string.Empty;
            ActiveDosenId = 0;
            ActiveMahasiswaId = 0;
            ActiveUserName = string.Empty;
            ActiveUserSubtitle = string.Empty;

            Preferences.Default.Remove(KeyUserType);
            Preferences.Default.Remove(KeyDosenId);
            Preferences.Default.Remove(KeyMahasiswaId);
            Preferences.Default.Remove(KeyUserName);
            Preferences.Default.Remove(KeyUserSubtitle);
            SesiBerubah?.Invoke();
        }

        public void SetJumlahPermohonanMenunggu(int jumlah)
        {
            if (JumlahPermohonanMenunggu == jumlah) return;
            JumlahPermohonanMenunggu = Math.Max(0, jumlah);
            SesiBerubah?.Invoke();
        }

        public void SetJumlahSyncPending(int jumlah)
        {
            if (JumlahSyncPending == jumlah) return;
            JumlahSyncPending = Math.Max(0, jumlah);
            SesiBerubah?.Invoke();
        }

        public void CatatSinkronisasi(DateTime? utcNow = null)
        {
            var waktu = (utcNow ?? DateTime.UtcNow).ToUniversalTime();
            LastSyncAtUtc = waktu;
            Preferences.Default.Set(KeyLastSyncAt, waktu.ToString("O", CultureInfo.InvariantCulture));
            SesiBerubah?.Invoke();
        }

        public string FormatWaktuSinkronisasi()
        {
            if (!LastSyncAtUtc.HasValue)
                return "Belum pernah sinkron";

            var lokal = LastSyncAtUtc.Value.ToLocalTime();
            return lokal.Date == DateTime.Today
                ? $"Hari ini, {lokal:HH:mm}"
                : lokal.ToString("dd MMM yyyy, HH:mm", new CultureInfo("id-ID"));
        }

        public static string? GetPeranWajibUntukRute(string relativePath)
        {
            var path = relativePath.Split('?', '#')[0].Trim('/').ToLowerInvariant();
            if (string.IsNullOrEmpty(path) || path == "pilih-pengguna" || path == "not-found")
                return null;

            if (path == "dosen/dashboard" ||
                path == "dosen/jadwal" || path.StartsWith("dosen/jadwal/", StringComparison.Ordinal) ||
                path == "dosen/permohonan" || path.StartsWith("dosen/permohonan/", StringComparison.Ordinal))
            {
                return PeranPengguna.Dosen;
            }

            if (path == "mahasiswa/dashboard" ||
                path == "mahasiswa/jadwal" || path.StartsWith("mahasiswa/jadwal/", StringComparison.Ordinal) ||
                path == "mahasiswa/ajukan" || path.StartsWith("mahasiswa/ajukan/", StringComparison.Ordinal) ||
                path == "mahasiswa/konsultasi" || path.StartsWith("mahasiswa/konsultasi/", StringComparison.Ordinal) ||
                path == "mahasiswa/draft" || path.StartsWith("mahasiswa/draft/", StringComparison.Ordinal) ||
                path == "mahasiswa/sinkronisasi" || path.StartsWith("mahasiswa/sinkronisasi/", StringComparison.Ordinal))
            {
                return PeranPengguna.Mahasiswa;
            }

            if (path == "dosen" || path.StartsWith("dosen/", StringComparison.Ordinal) ||
                path == "mahasiswa" || path.StartsWith("mahasiswa/", StringComparison.Ordinal))
            {
                return PeranPengguna.Petugas;
            }

            return null;
        }

        private void MuatDariPreferences()
        {
            ActiveUserType = Preferences.Default.Get(KeyUserType, string.Empty);
            ActiveDosenId = Preferences.Default.Get(KeyDosenId, 0);
            ActiveMahasiswaId = Preferences.Default.Get(KeyMahasiswaId, 0);
            ActiveUserName = Preferences.Default.Get(KeyUserName, string.Empty);
            ActiveUserSubtitle = Preferences.Default.Get(KeyUserSubtitle, string.Empty);

            var syncRaw = Preferences.Default.Get(KeyLastSyncAt, string.Empty);
            if (DateTime.TryParse(syncRaw, CultureInfo.InvariantCulture,
                    DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var parsed))
            {
                LastSyncAtUtc = parsed;
            }

            if (!SudahMemilihPeran)
            {
                ActiveUserType = string.Empty;
                ActiveDosenId = 0;
                ActiveMahasiswaId = 0;
            }
            else if (string.IsNullOrWhiteSpace(ActiveUserName))
            {
                ActiveUserName = LabelPeran;
            }
        }

        private void Simpan()
        {
            JumlahPermohonanMenunggu = 0;
            JumlahSyncPending = 0;
            Preferences.Default.Set(KeyUserType, ActiveUserType);
            Preferences.Default.Set(KeyDosenId, ActiveDosenId);
            Preferences.Default.Set(KeyMahasiswaId, ActiveMahasiswaId);
            Preferences.Default.Set(KeyUserName, ActiveUserName);
            Preferences.Default.Set(KeyUserSubtitle, ActiveUserSubtitle);
            SesiBerubah?.Invoke();
        }
    }
}
