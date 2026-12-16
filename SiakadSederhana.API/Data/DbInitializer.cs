using Microsoft.EntityFrameworkCore;
using SiakadSederhana.API.Models;

namespace SiakadSederhana.API.Data
{
    /// <summary>
    /// Seeder runtime idempotent untuk data demo jadwal dan konsultasi perwalian.
    /// Tidak memakai HasData karena tanggal relatif terhadap hari ini agar skenario
    /// demo (termasuk check-in hari ini) tetap relevan saat database di-reset.
    /// </summary>
    public static class DbInitializer
    {
        public static async Task SeedDemoAsync(
            SiakadDbContext context,
            TimeZoneInfo timeZone,
            CancellationToken cancellationToken = default)
        {
            if (await context.JadwalKonsultasi.AnyAsync(cancellationToken))
                return;

            // Pastikan seluruh seed UTS (3 dosen, 5 mahasiswa) tersedia sebelum insert FK.
            var jumlahDosenWajib = await context.Dosen
                .CountAsync(d => d.DosenId == 1 || d.DosenId == 2 || d.DosenId == 3, cancellationToken);
            var jumlahMahasiswaWajib = await context.Mahasiswa
                .CountAsync(m => m.MahasiswaId >= 1 && m.MahasiswaId <= 5, cancellationToken);

            if (jumlahDosenWajib < 3 || jumlahMahasiswaWajib < 5)
            {
                Console.WriteLine("  Info: Seed demo perwalian dilewati - data master seed UTS tidak lengkap.");
                return;
            }

            var nowUtc = DateTime.UtcNow;
            var nowLokal = TimeZoneInfo.ConvertTime(new DateTimeOffset(nowUtc, TimeSpan.Zero), timeZone);
            var hariIni = DateOnly.FromDateTime(nowLokal.DateTime);

            // Slot demo check-in hari ini: dibulatkan ke kelipatan 5 menit sekitar +10 menit dari sekarang
            // dan dijaga tetap pada tanggal yang sama agar masuk jendela -30..+60 menit.
            var totalMenit = nowLokal.Hour * 60 + nowLokal.Minute;
            var mulaiMenitA = Math.Min(((totalMenit + 10 + 2) / 5) * 5, 23 * 60);
            var selesaiMenitA = Math.Min(mulaiMenitA + 60, 23 * 60 + 55);
            var jamMulaiA = new TimeOnly(mulaiMenitA / 60, mulaiMenitA % 60);
            var jamSelesaiA = new TimeOnly(selesaiMenitA / 60, selesaiMenitA % 60);

            var tanggalLalu = hariIni.AddDays(-2);
            var checkInLokalLalu = tanggalLalu.ToDateTime(new TimeOnly(9, 55));
            var waktuCheckInLalu = new DateTimeOffset(checkInLokalLalu, timeZone.GetUtcOffset(checkInLokalLalu));

            // Dosen 1: Dr. Anita Wijaya (wali Budi Santoso [1] & Citra Dewi [2])
            var jadwalA = new JadwalKonsultasi
            {
                DosenId = 1,
                Tanggal = hariIni,
                JamMulai = jamMulaiA,
                JamSelesai = jamSelesaiA,
                Metode = MetodeKonsultasi.TatapMuka,
                Lokasi = "Ruang Dosen TI-201",
                Keterangan = "Slot hari ini siap untuk uji check-in lokasi.",
                StatusJadwal = JadwalStatus.Dipesan
            };
            var jadwalB = new JadwalKonsultasi
            {
                DosenId = 1,
                Tanggal = hariIni.AddDays(1),
                JamMulai = new TimeOnly(9, 0),
                JamSelesai = new TimeOnly(9, 45),
                Metode = MetodeKonsultasi.TatapMuka,
                Lokasi = "Ruang Dosen TI-201",
                Keterangan = "Bawa transkrip nilai sementara.",
                StatusJadwal = JadwalStatus.Tersedia
            };
            var jadwalC = new JadwalKonsultasi
            {
                DosenId = 1,
                Tanggal = hariIni.AddDays(1),
                JamMulai = new TimeOnly(10, 30),
                JamSelesai = new TimeOnly(11, 15),
                Metode = MetodeKonsultasi.Online,
                Lokasi = "https://meet.google.com/sia-demo-01",
                Keterangan = "Konsultasi daring via Google Meet.",
                StatusJadwal = JadwalStatus.Tersedia
            };
            var jadwalD = new JadwalKonsultasi
            {
                DosenId = 1,
                Tanggal = hariIni.AddDays(2),
                JamMulai = new TimeOnly(13, 0),
                JamSelesai = new TimeOnly(13, 45),
                Metode = MetodeKonsultasi.TatapMuka,
                Lokasi = "Ruang Rapat FTI",
                StatusJadwal = JadwalStatus.Dipesan
            };
            var jadwalE = new JadwalKonsultasi
            {
                DosenId = 1,
                Tanggal = tanggalLalu,
                JamMulai = new TimeOnly(10, 0),
                JamSelesai = new TimeOnly(10, 45),
                Metode = MetodeKonsultasi.TatapMuka,
                Lokasi = "Ruang Dosen TI-201",
                StatusJadwal = JadwalStatus.Dipesan
            };
            var jadwalF = new JadwalKonsultasi
            {
                DosenId = 1,
                Tanggal = hariIni.AddDays(3),
                JamMulai = new TimeOnly(14, 0),
                JamSelesai = new TimeOnly(14, 45),
                Metode = MetodeKonsultasi.Online,
                Lokasi = "https://meet.google.com/sia-demo-02",
                Keterangan = "Slot terbuka kembali setelah permohonan sebelumnya ditolak.",
                StatusJadwal = JadwalStatus.Tersedia
            };

            // Dosen 2: Budi Hartono, M.T. (wali Eko Prasetyo [3] & Fani Kurnia [4])
            var jadwalG = new JadwalKonsultasi
            {
                DosenId = 2,
                Tanggal = hariIni.AddDays(1),
                JamMulai = new TimeOnly(13, 30),
                JamSelesai = new TimeOnly(14, 15),
                Metode = MetodeKonsultasi.TatapMuka,
                Lokasi = "Lab Jaringan Lt. 3",
                StatusJadwal = JadwalStatus.Tersedia
            };
            var jadwalH = new JadwalKonsultasi
            {
                DosenId = 2,
                Tanggal = hariIni.AddDays(2),
                JamMulai = new TimeOnly(9, 0),
                JamSelesai = new TimeOnly(9, 45),
                Metode = MetodeKonsultasi.Online,
                Lokasi = "https://meet.google.com/sia-demo-03",
                StatusJadwal = JadwalStatus.Dipesan
            };
            var jadwalI = new JadwalKonsultasi
            {
                DosenId = 2,
                Tanggal = hariIni.AddDays(4),
                JamMulai = new TimeOnly(15, 0),
                JamSelesai = new TimeOnly(15, 45),
                Metode = MetodeKonsultasi.TatapMuka,
                Lokasi = "Ruang Dosen IF-104",
                StatusJadwal = JadwalStatus.Dipesan
            };

            // Dosen 3: Siti Rahma, M.Kom. (wali Gita Gutawa [5])
            var jadwalJ = new JadwalKonsultasi
            {
                DosenId = 3,
                Tanggal = hariIni.AddDays(2),
                JamMulai = new TimeOnly(11, 0),
                JamSelesai = new TimeOnly(11, 45),
                Metode = MetodeKonsultasi.TatapMuka,
                Lokasi = "Ruang Dosen SI-205",
                Keterangan = "Slot terbuka kembali setelah permohonan sebelumnya dibatalkan.",
                StatusJadwal = JadwalStatus.Tersedia
            };
            var jadwalK = new JadwalKonsultasi
            {
                DosenId = 3,
                Tanggal = hariIni.AddDays(5),
                JamMulai = new TimeOnly(10, 0),
                JamSelesai = new TimeOnly(10, 45),
                Metode = MetodeKonsultasi.Online,
                Lokasi = "https://meet.google.com/sia-demo-04",
                StatusJadwal = JadwalStatus.Dibatalkan
            };

            context.JadwalKonsultasi.AddRange(
                jadwalA, jadwalB, jadwalC, jadwalD, jadwalE, jadwalF,
                jadwalG, jadwalH, jadwalI, jadwalJ, jadwalK);

            context.Konsultasi.AddRange(
                new Konsultasi
                {
                    JadwalKonsultasi = jadwalA,
                    MahasiswaId = 1,
                    Topik = "Rencana pengambilan mata kuliah semester depan",
                    Deskripsi = "Ingin berdiskusi mengenai mata kuliah pilihan dan beban SKS yang sesuai.",
                    TanggalPengajuan = nowUtc.AddDays(-1),
                    StatusKonsultasi = KonsultasiStatus.Disetujui
                },
                new Konsultasi
                {
                    JadwalKonsultasi = jadwalD,
                    MahasiswaId = 2,
                    Topik = "Konsultasi pemilihan topik kerja praktik",
                    Deskripsi = "Membahas dua opsi instansi dan kesesuaian topik dengan minat Sistem Informasi.",
                    TanggalPengajuan = nowUtc.AddHours(-6),
                    StatusKonsultasi = KonsultasiStatus.Diajukan
                },
                new Konsultasi
                {
                    JadwalKonsultasi = jadwalE,
                    MahasiswaId = 1,
                    Topik = "Evaluasi IPS dan strategi studi",
                    Deskripsi = "Meninjau hasil UTS dan rencana perbaikan pada mata kuliah inti.",
                    TanggalPengajuan = nowUtc.AddDays(-5),
                    StatusKonsultasi = KonsultasiStatus.Selesai,
                    CatatanDosen = "Disarankan mengambil 21 SKS pada semester depan dan fokus pada proyek pengembangan mobile.",
                    // Koordinat historis contoh khusus data seed demo (bukan check-in runtime).
                    WaktuCheckIn = waktuCheckInLalu,
                    LatitudeCheckIn = -7.7860,
                    LongitudeCheckIn = 110.3785,
                    AkurasiLokasi = 12.5
                },
                new Konsultasi
                {
                    JadwalKonsultasi = jadwalF,
                    MahasiswaId = 2,
                    Topik = "Diskusi pengajuan beasiswa akademik",
                    Deskripsi = "Meminta rekomendasi dan review berkas transkrip sementara.",
                    TanggalPengajuan = nowUtc.AddDays(-2),
                    StatusKonsultasi = KonsultasiStatus.Ditolak,
                    AlasanPenolakan = "Jadwal bentrok dengan rapat fakultas, silakan pilih slot hari berikutnya."
                },
                new Konsultasi
                {
                    JadwalKonsultasi = jadwalH,
                    MahasiswaId = 3,
                    Topik = "Pemilihan konsentrasi jaringan komputer",
                    Deskripsi = "Menanyakan prasyarat praktikum dan urutan mata kuliah konsentrasi.",
                    TanggalPengajuan = nowUtc.AddDays(-1),
                    StatusKonsultasi = KonsultasiStatus.Disetujui
                },
                new Konsultasi
                {
                    JadwalKonsultasi = jadwalI,
                    MahasiswaId = 4,
                    Topik = "Penyusunan proposal tugas akhir",
                    Deskripsi = "Meminta masukan terkait rumusan masalah dan batasan penelitian.",
                    TanggalPengajuan = nowUtc.AddHours(-4),
                    StatusKonsultasi = KonsultasiStatus.Diajukan
                },
                new Konsultasi
                {
                    JadwalKonsultasi = jadwalJ,
                    MahasiswaId = 5,
                    Topik = "Adaptasi perkuliahan semester awal",
                    Deskripsi = "Diskusi manajemen waktu dan target indeks prestasi.",
                    TanggalPengajuan = nowUtc.AddDays(-1),
                    StatusKonsultasi = KonsultasiStatus.Dibatalkan
                });

            await context.SaveChangesAsync(cancellationToken);
            Console.WriteLine("  OK: Seed demo perwalian ditambahkan (11 jadwal, 7 konsultasi).");
        }
    }
}
