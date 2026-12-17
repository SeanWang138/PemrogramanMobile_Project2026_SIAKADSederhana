using System.Globalization;
using SQLite;

namespace SiakadSederhana.Models.Local
{
    public static class SyncEntityType
    {
        public const string CheckIn = "CheckIn";
        public const string KonsultasiDraft = "KonsultasiDraft";
    }

    public static class SyncStatusValue
    {
        public const string Pending = "Pending";
        public const string Synced = "Synced";
        public const string Failed = "Failed";
    }

    public class CachedDosen
    {
        [PrimaryKey]
        public int DosenId { get; set; }
        public string Nidn { get; set; } = string.Empty;
        public string NamaDosen { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Prodi { get; set; } = string.Empty;
        public DateTime CachedAtUtc { get; set; }

        public Dosen ToModel() => new()
        {
            DosenId = DosenId,
            Nidn = Nidn,
            NamaDosen = NamaDosen,
            Email = Email,
            Prodi = Prodi
        };

        public static CachedDosen FromModel(Dosen d, DateTime utcNow) => new()
        {
            DosenId = d.DosenId,
            Nidn = d.Nidn,
            NamaDosen = d.NamaDosen,
            Email = d.Email,
            Prodi = d.Prodi,
            CachedAtUtc = utcNow
        };
    }

    public class CachedMahasiswa
    {
        [PrimaryKey]
        public int MahasiswaId { get; set; }
        public string Nim { get; set; } = string.Empty;
        public string NamaMahasiswa { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public int Angkatan { get; set; }
        public int DosenId { get; set; }
        public string NamaDosenWali { get; set; } = "-";
        public DateTime CachedAtUtc { get; set; }

        public Mahasiswa ToModel() => new()
        {
            MahasiswaId = MahasiswaId,
            Nim = Nim,
            NamaMahasiswa = NamaMahasiswa,
            Email = Email,
            Angkatan = Angkatan,
            DosenId = DosenId,
            NamaDosenWali = NamaDosenWali
        };

        public static CachedMahasiswa FromModel(Mahasiswa m, DateTime utcNow) => new()
        {
            MahasiswaId = m.MahasiswaId,
            Nim = m.Nim,
            NamaMahasiswa = m.NamaMahasiswa,
            Email = m.Email,
            Angkatan = m.Angkatan,
            DosenId = m.DosenId,
            NamaDosenWali = m.NamaDosenWali,
            CachedAtUtc = utcNow
        };
    }

    public class CachedJadwal
    {
        [PrimaryKey]
        public int JadwalKonsultasiId { get; set; }
        [Indexed]
        public int DosenId { get; set; }
        public string NamaDosen { get; set; } = "-";
        public string TanggalIso { get; set; } = string.Empty;
        public string JamMulaiIso { get; set; } = string.Empty;
        public string JamSelesaiIso { get; set; } = string.Empty;
        public string Metode { get; set; } = string.Empty;
        public string Lokasi { get; set; } = string.Empty;
        public string? Keterangan { get; set; }
        public string StatusJadwal { get; set; } = "Tersedia";
        public bool AdaRiwayatKonsultasi { get; set; }
        public DateTime CachedAtUtc { get; set; }

        public JadwalKonsultasi ToModel() => new()
        {
            JadwalKonsultasiId = JadwalKonsultasiId,
            DosenId = DosenId,
            NamaDosen = NamaDosen,
            Tanggal = DateOnly.TryParseExact(TanggalIso, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var t) ? t : default,
            JamMulai = TimeOnly.TryParse(JamMulaiIso, CultureInfo.InvariantCulture, out var m) ? m : default,
            JamSelesai = TimeOnly.TryParse(JamSelesaiIso, CultureInfo.InvariantCulture, out var s) ? s : default,
            Metode = Metode,
            Lokasi = Lokasi,
            Keterangan = Keterangan,
            StatusJadwal = StatusJadwal,
            AdaRiwayatKonsultasi = AdaRiwayatKonsultasi
        };

        public static CachedJadwal FromModel(JadwalKonsultasi j, DateTime utcNow) => new()
        {
            JadwalKonsultasiId = j.JadwalKonsultasiId,
            DosenId = j.DosenId,
            NamaDosen = j.NamaDosen,
            TanggalIso = j.Tanggal.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            JamMulaiIso = j.JamMulai.ToString("HH:mm:ss", CultureInfo.InvariantCulture),
            JamSelesaiIso = j.JamSelesai.ToString("HH:mm:ss", CultureInfo.InvariantCulture),
            Metode = j.Metode,
            Lokasi = j.Lokasi,
            Keterangan = j.Keterangan,
            StatusJadwal = j.StatusJadwal,
            AdaRiwayatKonsultasi = j.AdaRiwayatKonsultasi,
            CachedAtUtc = utcNow
        };
    }

    public class CachedKonsultasi
    {
        [PrimaryKey]
        public int KonsultasiId { get; set; }
        public int JadwalKonsultasiId { get; set; }
        [Indexed]
        public int MahasiswaId { get; set; }
        public string Nim { get; set; } = "-";
        public string NamaMahasiswa { get; set; } = "-";
        [Indexed]
        public int DosenId { get; set; }
        public string NamaDosen { get; set; } = "-";
        public string TanggalIso { get; set; } = string.Empty;
        public string JamMulaiIso { get; set; } = string.Empty;
        public string JamSelesaiIso { get; set; } = string.Empty;
        public string Metode { get; set; } = "-";
        public string Lokasi { get; set; } = "-";
        public string? KeteranganJadwal { get; set; }
        public string Topik { get; set; } = string.Empty;
        public string Deskripsi { get; set; } = string.Empty;
        public DateTime TanggalPengajuan { get; set; }
        public string StatusKonsultasi { get; set; } = "Diajukan";
        public string? AlasanPenolakan { get; set; }
        public string? CatatanDosen { get; set; }
        public string? WaktuCheckInIso { get; set; }
        public double? LatitudeCheckIn { get; set; }
        public double? LongitudeCheckIn { get; set; }
        public double? AkurasiLokasi { get; set; }
        public DateTime CachedAtUtc { get; set; }

        public Konsultasi ToModel() => new()
        {
            KonsultasiId = KonsultasiId,
            JadwalKonsultasiId = JadwalKonsultasiId,
            MahasiswaId = MahasiswaId,
            Nim = Nim,
            NamaMahasiswa = NamaMahasiswa,
            DosenId = DosenId,
            NamaDosen = NamaDosen,
            Tanggal = DateOnly.TryParseExact(TanggalIso, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var t) ? t : default,
            JamMulai = TimeOnly.TryParse(JamMulaiIso, CultureInfo.InvariantCulture, out var m) ? m : default,
            JamSelesai = TimeOnly.TryParse(JamSelesaiIso, CultureInfo.InvariantCulture, out var s) ? s : default,
            Metode = Metode,
            Lokasi = Lokasi,
            KeteranganJadwal = KeteranganJadwal,
            Topik = Topik,
            Deskripsi = Deskripsi,
            TanggalPengajuan = TanggalPengajuan,
            StatusKonsultasi = StatusKonsultasi,
            AlasanPenolakan = AlasanPenolakan,
            CatatanDosen = CatatanDosen,
            WaktuCheckIn = DateTimeOffset.TryParse(WaktuCheckInIso, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var ci) ? ci : null,
            LatitudeCheckIn = LatitudeCheckIn,
            LongitudeCheckIn = LongitudeCheckIn,
            AkurasiLokasi = AkurasiLokasi
        };

        public static CachedKonsultasi FromModel(Konsultasi k, DateTime utcNow) => new()
        {
            KonsultasiId = k.KonsultasiId,
            JadwalKonsultasiId = k.JadwalKonsultasiId,
            MahasiswaId = k.MahasiswaId,
            Nim = k.Nim,
            NamaMahasiswa = k.NamaMahasiswa,
            DosenId = k.DosenId,
            NamaDosen = k.NamaDosen,
            TanggalIso = k.Tanggal.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            JamMulaiIso = k.JamMulai.ToString("HH:mm:ss", CultureInfo.InvariantCulture),
            JamSelesaiIso = k.JamSelesai.ToString("HH:mm:ss", CultureInfo.InvariantCulture),
            Metode = k.Metode,
            Lokasi = k.Lokasi,
            KeteranganJadwal = k.KeteranganJadwal,
            Topik = k.Topik,
            Deskripsi = k.Deskripsi,
            TanggalPengajuan = k.TanggalPengajuan,
            StatusKonsultasi = k.StatusKonsultasi,
            AlasanPenolakan = k.AlasanPenolakan,
            CatatanDosen = k.CatatanDosen,
            WaktuCheckInIso = k.WaktuCheckIn?.ToString("O", CultureInfo.InvariantCulture),
            LatitudeCheckIn = k.LatitudeCheckIn,
            LongitudeCheckIn = k.LongitudeCheckIn,
            AkurasiLokasi = k.AkurasiLokasi,
            CachedAtUtc = utcNow
        };
    }

    public class DraftKonsultasi
    {
        [PrimaryKey, AutoIncrement]
        public int LocalId { get; set; }
        [Indexed]
        public int MahasiswaId { get; set; }
        public int? JadwalKonsultasiId { get; set; }
        public string? RingkasanJadwal { get; set; }
        public string Topik { get; set; } = string.Empty;
        public string Deskripsi { get; set; } = string.Empty;
        public DateTime UpdatedAtUtc { get; set; }
        public int? SyncQueueLocalId { get; set; }
    }

    public class SyncQueueItem
    {
        [PrimaryKey, AutoIncrement]
        public int LocalId { get; set; }
        public string EntityType { get; set; } = string.Empty;
        public int EntityId { get; set; }
        [Indexed]
        public int MahasiswaId { get; set; }
        public string Operation { get; set; } = "POST";
        public string PayloadJson { get; set; } = string.Empty;
        public string Ringkasan { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        [Indexed]
        public string SyncStatus { get; set; } = SyncStatusValue.Pending;
        public int RetryCount { get; set; }
        public string? LastError { get; set; }
    }
}
