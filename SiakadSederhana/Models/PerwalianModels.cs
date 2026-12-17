using System.ComponentModel.DataAnnotations;
using System.Globalization;

namespace SiakadSederhana.Models
{
    public class JadwalKonsultasi
    {
        public int JadwalKonsultasiId { get; set; }
        public int DosenId { get; set; }
        public string NamaDosen { get; set; } = "-";
        public DateOnly Tanggal { get; set; }
        public TimeOnly JamMulai { get; set; }
        public TimeOnly JamSelesai { get; set; }
        public string Metode { get; set; } = string.Empty;
        public string Lokasi { get; set; } = string.Empty;
        public string? Keterangan { get; set; }
        public string StatusJadwal { get; set; } = "Tersedia";
        public bool AdaRiwayatKonsultasi { get; set; }
    }

    public class Konsultasi
    {
        public int KonsultasiId { get; set; }
        public int JadwalKonsultasiId { get; set; }
        public int MahasiswaId { get; set; }
        public string Nim { get; set; } = "-";
        public string NamaMahasiswa { get; set; } = "-";
        public int DosenId { get; set; }
        public string NamaDosen { get; set; } = "-";
        public DateOnly Tanggal { get; set; }
        public TimeOnly JamMulai { get; set; }
        public TimeOnly JamSelesai { get; set; }
        public string Metode { get; set; } = "-";
        public string Lokasi { get; set; } = "-";
        public string? KeteranganJadwal { get; set; }
        public string Topik { get; set; } = string.Empty;
        public string Deskripsi { get; set; } = string.Empty;
        public DateTime TanggalPengajuan { get; set; }
        public string StatusKonsultasi { get; set; } = "Diajukan";
        public string? AlasanPenolakan { get; set; }
        public string? CatatanDosen { get; set; }
        public DateTimeOffset? WaktuCheckIn { get; set; }
        public double? LatitudeCheckIn { get; set; }
        public double? LongitudeCheckIn { get; set; }
        public double? AkurasiLokasi { get; set; }

        public bool BisaCheckIn =>
            StatusKonsultasi == "Disetujui" &&
            Metode == "TatapMuka" &&
            !WaktuCheckIn.HasValue;

        public bool SudahMulaiBerlangsung =>
            DateTime.Now >= Tanggal.ToDateTime(JamMulai);

        public bool BisaDibatalkan =>
            StatusKonsultasi == "Diajukan" ||
            (StatusKonsultasi == "Disetujui" && !WaktuCheckIn.HasValue && !SudahMulaiBerlangsung);
    }

    public class JadwalFormModel
    {
        public DateOnly Tanggal { get; set; } = DateOnly.FromDateTime(DateTime.Today.AddDays(1));
        public TimeOnly JamMulai { get; set; } = new(9, 0);
        public TimeOnly JamSelesai { get; set; } = new(9, 45);

        [Required(ErrorMessage = "Metode konsultasi wajib dipilih.")]
        public string Metode { get; set; } = "TatapMuka";

        [Required(ErrorMessage = "Lokasi atau tautan wajib diisi.")]
        [StringLength(200, ErrorMessage = "Lokasi maksimal 200 karakter.")]
        public string Lokasi { get; set; } = string.Empty;

        [StringLength(300, ErrorMessage = "Keterangan maksimal 300 karakter.")]
        public string? Keterangan { get; set; }

        public string StatusJadwal { get; set; } = "Tersedia";
    }

    public class CreateJadwalRequest
    {
        public int DosenId { get; set; }
        public DateOnly Tanggal { get; set; }
        public TimeOnly JamMulai { get; set; }
        public TimeOnly JamSelesai { get; set; }
        public string Metode { get; set; } = string.Empty;
        public string Lokasi { get; set; } = string.Empty;
        public string? Keterangan { get; set; }
    }

    public class UpdateJadwalRequest
    {
        public DateOnly Tanggal { get; set; }
        public TimeOnly JamMulai { get; set; }
        public TimeOnly JamSelesai { get; set; }
        public string Metode { get; set; } = string.Empty;
        public string Lokasi { get; set; } = string.Empty;
        public string? Keterangan { get; set; }
        public string StatusJadwal { get; set; } = "Tersedia";
    }

    public class AjukanFormModel
    {
        [Range(1, int.MaxValue, ErrorMessage = "Jadwal konsultasi wajib dipilih.")]
        public int JadwalKonsultasiId { get; set; }

        [Required(ErrorMessage = "Topik konsultasi wajib diisi.")]
        [StringLength(150, ErrorMessage = "Topik maksimal 150 karakter.")]
        public string Topik { get; set; } = string.Empty;

        [Required(ErrorMessage = "Deskripsi permasalahan wajib diisi.")]
        [StringLength(1000, ErrorMessage = "Deskripsi maksimal 1.000 karakter.")]
        public string Deskripsi { get; set; } = string.Empty;
    }

    public class UpdateTopikFormModel
    {
        [Required(ErrorMessage = "Topik konsultasi wajib diisi.")]
        [StringLength(150, ErrorMessage = "Topik maksimal 150 karakter.")]
        public string Topik { get; set; } = string.Empty;

        [Required(ErrorMessage = "Deskripsi permasalahan wajib diisi.")]
        [StringLength(1000, ErrorMessage = "Deskripsi maksimal 1.000 karakter.")]
        public string Deskripsi { get; set; } = string.Empty;
    }

    public class CreateKonsultasiRequest
    {
        public int JadwalKonsultasiId { get; set; }
        public int MahasiswaId { get; set; }
        public string Topik { get; set; } = string.Empty;
        public string Deskripsi { get; set; } = string.Empty;
    }

    public class TolakFormModel
    {
        [Required(ErrorMessage = "Alasan penolakan wajib diisi.")]
        [StringLength(500, ErrorMessage = "Alasan penolakan maksimal 500 karakter.")]
        public string AlasanPenolakan { get; set; } = string.Empty;
    }

    public class SelesaikanFormModel
    {
        [StringLength(2000, ErrorMessage = "Catatan dosen maksimal 2.000 karakter.")]
        public string? CatatanDosen { get; set; }
    }

    public class CheckInKonsultasiRequest
    {
        public DateTimeOffset WaktuCheckIn { get; set; }
        public double Latitude { get; set; }
        public double Longitude { get; set; }
        public double? AkurasiLokasi { get; set; }
    }

    public static class FormatWaktu
    {
        private static readonly CultureInfo Id = new("id-ID");

        public static string Tanggal(DateOnly tgl) =>
            tgl.ToString("dddd, dd MMM yyyy", Id);

        public static string TanggalPendek(DateOnly tgl) =>
            tgl.ToString("dd MMM yyyy", Id);

        public static string RentangJam(TimeOnly mulai, TimeOnly selesai) =>
            $"{mulai.ToString("HH:mm", CultureInfo.InvariantCulture)} – {selesai.ToString("HH:mm", CultureInfo.InvariantCulture)}";

        public static string TanggalWaktuUtc(DateTime utc)
        {
            var lokal = DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime();
            return lokal.ToString("dd MMM yyyy, ", Id) + lokal.ToString("HH:mm", CultureInfo.InvariantCulture);
        }

        public static string TanggalWaktuOffset(DateTimeOffset dto)
        {
            var lokal = dto.ToLocalTime();
            return lokal.ToString("dd MMM yyyy, ", Id) + lokal.ToString("HH:mm", CultureInfo.InvariantCulture);
        }

        public static string Koordinat(double? lat, double? lng) =>
            lat.HasValue && lng.HasValue
                ? $"{lat.Value.ToString("F6", CultureInfo.InvariantCulture)}, {lng.Value.ToString("F6", CultureInfo.InvariantCulture)}"
                : "-";

        public static bool AdalahTautanHttp(string? teks) =>
            Uri.TryCreate(teks?.Trim(), UriKind.Absolute, out var uri) &&
            (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

        private static readonly HashSet<string> GelarDepan = new(StringComparer.OrdinalIgnoreCase)
        {
            "Dr", "Prof", "Ir", "H", "Hj", "Drs", "Dra", "Ns", "Apt", "KH"
        };

        private static List<string> BagianNama(string? nama)
        {
            if (string.IsNullOrWhiteSpace(nama)) return [];
            var tanpaGelarBelakang = nama.Split(',')[0].Trim();
            var tokens = tanpaGelarBelakang
                .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .ToList();

            while (tokens.Count > 1 && GelarDepan.Contains(tokens[0].TrimEnd('.')))
                tokens.RemoveAt(0);

            return tokens;
        }

        public static string Inisial(string? nama)
        {
            var tokens = BagianNama(nama);
            if (tokens.Count == 0) return "?";
            if (tokens.Count == 1) return tokens[0][0].ToString().ToUpperInvariant();
            return $"{tokens[0][0]}{tokens[^1][0]}".ToUpperInvariant();
        }

        public static string NamaDepan(string? nama, string cadangan = "Pengguna")
        {
            var tokens = BagianNama(nama);
            return tokens.Count == 0 ? cadangan : tokens[0];
        }
    }
}
