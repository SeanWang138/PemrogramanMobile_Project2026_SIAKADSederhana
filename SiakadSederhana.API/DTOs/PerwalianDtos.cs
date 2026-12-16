using System.ComponentModel.DataAnnotations;

namespace SiakadSederhana.API.DTOs
{
    public record JadwalKonsultasiDto(
        int JadwalKonsultasiId,
        int DosenId,
        string NamaDosen,
        DateOnly Tanggal,
        TimeOnly JamMulai,
        TimeOnly JamSelesai,
        string Metode,
        string Lokasi,
        string? Keterangan,
        string StatusJadwal,
        bool AdaRiwayatKonsultasi
    );

    public class CreateJadwalKonsultasiDto
    {
        [Required(ErrorMessage = "Dosen wajib diisi.")]
        [Range(1, int.MaxValue, ErrorMessage = "DosenId tidak valid.")]
        public int DosenId { get; set; }

        [Required(ErrorMessage = "Tanggal jadwal wajib diisi.")]
        public DateOnly? Tanggal { get; set; }

        [Required(ErrorMessage = "Jam mulai wajib diisi.")]
        public TimeOnly? JamMulai { get; set; }

        [Required(ErrorMessage = "Jam selesai wajib diisi.")]
        public TimeOnly? JamSelesai { get; set; }

        [Required(ErrorMessage = "Metode konsultasi wajib diisi.")]
        [StringLength(20, ErrorMessage = "Metode maksimal 20 karakter.")]
        public string Metode { get; set; } = string.Empty;

        [Required(ErrorMessage = "Lokasi atau tautan wajib diisi.")]
        [StringLength(200, ErrorMessage = "Lokasi maksimal 200 karakter.")]
        public string Lokasi { get; set; } = string.Empty;

        [StringLength(300, ErrorMessage = "Keterangan maksimal 300 karakter.")]
        public string? Keterangan { get; set; }
    }

    public class UpdateJadwalKonsultasiDto
    {
        [Required(ErrorMessage = "Tanggal jadwal wajib diisi.")]
        public DateOnly? Tanggal { get; set; }

        [Required(ErrorMessage = "Jam mulai wajib diisi.")]
        public TimeOnly? JamMulai { get; set; }

        [Required(ErrorMessage = "Jam selesai wajib diisi.")]
        public TimeOnly? JamSelesai { get; set; }

        [Required(ErrorMessage = "Metode konsultasi wajib diisi.")]
        [StringLength(20, ErrorMessage = "Metode maksimal 20 karakter.")]
        public string Metode { get; set; } = string.Empty;

        [Required(ErrorMessage = "Lokasi atau tautan wajib diisi.")]
        [StringLength(200, ErrorMessage = "Lokasi maksimal 200 karakter.")]
        public string Lokasi { get; set; } = string.Empty;

        [StringLength(300, ErrorMessage = "Keterangan maksimal 300 karakter.")]
        public string? Keterangan { get; set; }

        [StringLength(20, ErrorMessage = "Status jadwal maksimal 20 karakter.")]
        public string? StatusJadwal { get; set; }
    }

    public record KonsultasiDto(
        int KonsultasiId,
        int JadwalKonsultasiId,
        int MahasiswaId,
        string Nim,
        string NamaMahasiswa,
        int DosenId,
        string NamaDosen,
        DateOnly Tanggal,
        TimeOnly JamMulai,
        TimeOnly JamSelesai,
        string Metode,
        string Lokasi,
        string? KeteranganJadwal,
        string Topik,
        string Deskripsi,
        DateTime TanggalPengajuan,
        string StatusKonsultasi,
        string? AlasanPenolakan,
        string? CatatanDosen,
        DateTimeOffset? WaktuCheckIn,
        double? LatitudeCheckIn,
        double? LongitudeCheckIn,
        double? AkurasiLokasi
    );

    public class CreateKonsultasiDto
    {
        [Required(ErrorMessage = "Jadwal konsultasi wajib dipilih.")]
        [Range(1, int.MaxValue, ErrorMessage = "JadwalKonsultasiId tidak valid.")]
        public int JadwalKonsultasiId { get; set; }

        [Required(ErrorMessage = "Mahasiswa wajib diisi.")]
        [Range(1, int.MaxValue, ErrorMessage = "MahasiswaId tidak valid.")]
        public int MahasiswaId { get; set; }

        [Required(ErrorMessage = "Topik konsultasi wajib diisi.")]
        [StringLength(150, ErrorMessage = "Topik maksimal 150 karakter.")]
        public string Topik { get; set; } = string.Empty;

        [Required(ErrorMessage = "Deskripsi permasalahan wajib diisi.")]
        [StringLength(1000, ErrorMessage = "Deskripsi maksimal 1.000 karakter.")]
        public string Deskripsi { get; set; } = string.Empty;
    }

    public class UpdateKonsultasiDto
    {
        [Required(ErrorMessage = "Topik konsultasi wajib diisi.")]
        [StringLength(150, ErrorMessage = "Topik maksimal 150 karakter.")]
        public string Topik { get; set; } = string.Empty;

        [Required(ErrorMessage = "Deskripsi permasalahan wajib diisi.")]
        [StringLength(1000, ErrorMessage = "Deskripsi maksimal 1.000 karakter.")]
        public string Deskripsi { get; set; } = string.Empty;
    }

    public class TolakKonsultasiDto
    {
        [Required(ErrorMessage = "Alasan penolakan wajib diisi.")]
        [StringLength(500, ErrorMessage = "Alasan penolakan maksimal 500 karakter.")]
        public string AlasanPenolakan { get; set; } = string.Empty;
    }

    public class SelesaikanKonsultasiDto
    {
        [StringLength(2000, ErrorMessage = "Catatan dosen maksimal 2.000 karakter.")]
        public string? CatatanDosen { get; set; }
    }

    public class CheckInKonsultasiDto
    {
        [Required(ErrorMessage = "Waktu check-in wajib diisi.")]
        public DateTimeOffset? WaktuCheckIn { get; set; }

        [Required(ErrorMessage = "Latitude wajib diisi.")]
        [Range(-90, 90, ErrorMessage = "Latitude harus berada di antara -90 dan 90.")]
        public double? Latitude { get; set; }

        [Required(ErrorMessage = "Longitude wajib diisi.")]
        [Range(-180, 180, ErrorMessage = "Longitude harus berada di antara -180 dan 180.")]
        public double? Longitude { get; set; }

        public double? AkurasiLokasi { get; set; }
    }
}
