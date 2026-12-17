namespace SiakadSederhana.API.Models
{
    public static class MetodeKonsultasi
    {
        public const string TatapMuka = "TatapMuka";
        public const string Online = "Online";
    }

    public static class JadwalStatus
    {
        public const string Tersedia = "Tersedia";
        public const string Dipesan = "Dipesan";
        public const string Dibatalkan = "Dibatalkan";
    }

    public static class KonsultasiStatus
    {
        public const string Diajukan = "Diajukan";
        public const string Disetujui = "Disetujui";
        public const string Ditolak = "Ditolak";
        public const string Selesai = "Selesai";
        public const string Dibatalkan = "Dibatalkan";

        public static readonly string[] Aktif = [Diajukan, Disetujui, Selesai];
        public static readonly string[] Berjalan = [Diajukan, Disetujui];
    }
}
