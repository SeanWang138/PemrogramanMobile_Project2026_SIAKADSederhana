using System.ComponentModel.DataAnnotations;

namespace SiakadSederhana.API.Models
{
    public class JadwalKonsultasi
    {
        public int JadwalKonsultasiId { get; set; }

        [Required]
        public int DosenId { get; set; }

        [Required]
        public DateOnly Tanggal { get; set; }

        [Required]
        public TimeOnly JamMulai { get; set; }

        [Required]
        public TimeOnly JamSelesai { get; set; }

        [Required, StringLength(20)]
        public string Metode { get; set; } = string.Empty;

        [Required, StringLength(200)]
        public string Lokasi { get; set; } = string.Empty;

        [StringLength(300)]
        public string? Keterangan { get; set; }

        [Required, StringLength(20)]
        public string StatusJadwal { get; set; } = JadwalStatus.Tersedia;

        public Dosen? Dosen { get; set; }

        public ICollection<Konsultasi> DaftarKonsultasi { get; set; } = new List<Konsultasi>();
    }
}
