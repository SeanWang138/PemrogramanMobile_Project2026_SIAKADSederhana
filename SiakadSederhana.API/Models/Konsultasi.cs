using System.ComponentModel.DataAnnotations;

namespace SiakadSederhana.API.Models
{
    public class Konsultasi
    {
        public int KonsultasiId { get; set; }

        [Required]
        public int JadwalKonsultasiId { get; set; }

        [Required]
        public int MahasiswaId { get; set; }

        [Required, StringLength(150)]
        public string Topik { get; set; } = string.Empty;

        [Required, StringLength(1000)]
        public string Deskripsi { get; set; } = string.Empty;

        public DateTime TanggalPengajuan { get; set; }

        [Required, StringLength(20)]
        public string StatusKonsultasi { get; set; } = KonsultasiStatus.Diajukan;

        [StringLength(500)]
        public string? AlasanPenolakan { get; set; }

        [StringLength(2000)]
        public string? CatatanDosen { get; set; }

        public DateTimeOffset? WaktuCheckIn { get; set; }

        [Range(-90, 90)]
        public double? LatitudeCheckIn { get; set; }

        [Range(-180, 180)]
        public double? LongitudeCheckIn { get; set; }

        public double? AkurasiLokasi { get; set; }

        public JadwalKonsultasi? JadwalKonsultasi { get; set; }

        public Mahasiswa? Mahasiswa { get; set; }
    }
}
