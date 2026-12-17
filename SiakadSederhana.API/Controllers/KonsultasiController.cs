using System.Linq.Expressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SiakadSederhana.API.Data;
using SiakadSederhana.API.DTOs;
using SiakadSederhana.API.Models;
using SiakadSederhana.API.Options;

namespace SiakadSederhana.API.Controllers
{
    [ApiController]
    [Route("api/konsultasi")]
    public class KonsultasiController(
        SiakadDbContext context,
        IOptions<CheckInOptions> checkInOptions) : ControllerBase
    {
        private static readonly Expression<Func<Konsultasi, KonsultasiDto>> ProyeksiDto =
            k => new KonsultasiDto(
                k.KonsultasiId,
                k.JadwalKonsultasiId,
                k.MahasiswaId,
                k.Mahasiswa != null ? k.Mahasiswa.Nim : "-",
                k.Mahasiswa != null ? k.Mahasiswa.NamaMahasiswa : "-",
                k.JadwalKonsultasi != null ? k.JadwalKonsultasi.DosenId : 0,
                k.JadwalKonsultasi != null && k.JadwalKonsultasi.Dosen != null
                    ? k.JadwalKonsultasi.Dosen.NamaDosen
                    : "-",
                k.JadwalKonsultasi != null ? k.JadwalKonsultasi.Tanggal : default,
                k.JadwalKonsultasi != null ? k.JadwalKonsultasi.JamMulai : default,
                k.JadwalKonsultasi != null ? k.JadwalKonsultasi.JamSelesai : default,
                k.JadwalKonsultasi != null ? k.JadwalKonsultasi.Metode : "-",
                k.JadwalKonsultasi != null ? k.JadwalKonsultasi.Lokasi : "-",
                k.JadwalKonsultasi != null ? k.JadwalKonsultasi.Keterangan : null,
                k.Topik,
                k.Deskripsi,
                k.TanggalPengajuan,
                k.StatusKonsultasi,
                k.AlasanPenolakan,
                k.CatatanDosen,
                k.WaktuCheckIn,
                k.LatitudeCheckIn,
                k.LongitudeCheckIn,
                k.AkurasiLokasi);

        [HttpGet("{id:int}")]
        public async Task<ActionResult<KonsultasiDto>> GetById(int id)
        {
            var item = await AmbilDtoAsync(id);
            if (item is null)
                return NotFound(new { message = "Konsultasi tidak ditemukan." });

            return item;
        }

        [HttpGet("/api/mahasiswa/{mahasiswaId:int}/konsultasi")]
        public async Task<ActionResult<IEnumerable<KonsultasiDto>>> GetByMahasiswa(int mahasiswaId)
        {
            if (!await context.Mahasiswa.AnyAsync(m => m.MahasiswaId == mahasiswaId))
                return NotFound(new { message = "Mahasiswa tidak ditemukan." });

            return await context.Konsultasi
                .AsNoTracking()
                .Where(k => k.MahasiswaId == mahasiswaId)
                .OrderByDescending(k => k.TanggalPengajuan)
                .ThenByDescending(k => k.KonsultasiId)
                .Select(ProyeksiDto)
                .ToListAsync();
        }

        [HttpGet("/api/dosen/{dosenId:int}/konsultasi")]
        public async Task<ActionResult<IEnumerable<KonsultasiDto>>> GetByDosen(int dosenId)
        {
            if (!await context.Dosen.AnyAsync(d => d.DosenId == dosenId))
                return NotFound(new { message = "Dosen tidak ditemukan." });

            return await context.Konsultasi
                .AsNoTracking()
                .Where(k => k.JadwalKonsultasi != null && k.JadwalKonsultasi.DosenId == dosenId)
                .OrderByDescending(k => k.TanggalPengajuan)
                .ThenByDescending(k => k.KonsultasiId)
                .Select(ProyeksiDto)
                .ToListAsync();
        }

        [HttpPost]
        public async Task<ActionResult<KonsultasiDto>> Create(
            [FromHeader(Name = "X-Mahasiswa-Id")] int? headerMahasiswaId,
            CreateKonsultasiDto dto)
        {
            if (headerMahasiswaId.HasValue && headerMahasiswaId.Value != dto.MahasiswaId)
                return StatusCode(StatusCodes.Status403Forbidden,
                    new { message = "Mahasiswa hanya dapat mengajukan konsultasi atas namanya sendiri." });

            var topik = dto.Topik.Trim();
            var deskripsi = dto.Deskripsi.Trim();
            if (string.IsNullOrWhiteSpace(topik) || string.IsNullOrWhiteSpace(deskripsi))
                return BadRequest(new { message = "Topik dan deskripsi wajib diisi." });

            await using var transaksi = await context.Database.BeginTransactionAsync();

            var mahasiswa = await context.Mahasiswa.AsNoTracking()
                .FirstOrDefaultAsync(m => m.MahasiswaId == dto.MahasiswaId);
            if (mahasiswa is null)
                return NotFound(new { message = "Mahasiswa tidak ditemukan." });

            var jadwal = await context.JadwalKonsultasi
                .FirstOrDefaultAsync(j => j.JadwalKonsultasiId == dto.JadwalKonsultasiId);
            if (jadwal is null)
                return NotFound(new { message = "Jadwal konsultasi tidak ditemukan." });

            if (mahasiswa.DosenId != jadwal.DosenId)
                return BadRequest(new { message = "Mahasiswa hanya dapat memilih jadwal milik dosen walinya." });

            if (jadwal.StatusJadwal != JadwalStatus.Tersedia)
                return Conflict(new { message = "Jadwal konsultasi sudah tidak tersedia." });

            var (hariIni, jamSekarang) = WaktuSekarangLokal();
            if (jadwal.Tanggal < hariIni || (jadwal.Tanggal == hariIni && jadwal.JamMulai <= jamSekarang))
                return BadRequest(new { message = "Jadwal konsultasi sudah melewati waktu mulai." });

            var sudahAdaAktif = await context.Konsultasi
                .AnyAsync(k => k.JadwalKonsultasiId == jadwal.JadwalKonsultasiId &&
                               KonsultasiStatus.Aktif.Contains(k.StatusKonsultasi));
            if (sudahAdaAktif)
                return Conflict(new { message = "Jadwal konsultasi sudah dipesan mahasiswa lain." });

            var konsultasi = new Konsultasi
            {
                JadwalKonsultasiId = jadwal.JadwalKonsultasiId,
                MahasiswaId = mahasiswa.MahasiswaId,
                Topik = topik,
                Deskripsi = deskripsi,
                TanggalPengajuan = DateTime.UtcNow,
                StatusKonsultasi = KonsultasiStatus.Diajukan
            };

            jadwal.StatusJadwal = JadwalStatus.Dipesan;
            context.Konsultasi.Add(konsultasi);

            try
            {
                await context.SaveChangesAsync();
                await transaksi.CommitAsync();
            }
            catch (DbUpdateException ex) when (IsSqliteUniqueViolation(ex))
            {
                await transaksi.RollbackAsync();
                return Conflict(new { message = "Jadwal konsultasi sudah dipesan." });
            }

            var hasil = await AmbilDtoAsync(konsultasi.KonsultasiId);
            return CreatedAtAction(nameof(GetById), new { id = konsultasi.KonsultasiId }, hasil);
        }

        [HttpPut("{id:int}")]
        public async Task<ActionResult<KonsultasiDto>> Update(
            int id,
            [FromHeader(Name = "X-Mahasiswa-Id")] int? headerMahasiswaId,
            UpdateKonsultasiDto dto)
        {
            var konsultasi = await context.Konsultasi.FindAsync(id);
            if (konsultasi is null)
                return NotFound(new { message = "Konsultasi tidak ditemukan." });

            if (headerMahasiswaId.HasValue && headerMahasiswaId.Value != konsultasi.MahasiswaId)
                return StatusCode(StatusCodes.Status403Forbidden,
                    new { message = "Mahasiswa hanya dapat mengubah permohonan miliknya sendiri." });

            if (konsultasi.StatusKonsultasi != KonsultasiStatus.Diajukan)
                return Conflict(new { message = "Topik dan deskripsi hanya dapat diubah saat status masih Diajukan." });

            var topik = dto.Topik.Trim();
            var deskripsi = dto.Deskripsi.Trim();
            if (string.IsNullOrWhiteSpace(topik) || string.IsNullOrWhiteSpace(deskripsi))
                return BadRequest(new { message = "Topik dan deskripsi wajib diisi." });

            konsultasi.Topik = topik;
            konsultasi.Deskripsi = deskripsi;
            await context.SaveChangesAsync();

            return Ok(await AmbilDtoAsync(id));
        }

        [HttpPut("{id:int}/setujui")]
        public async Task<ActionResult<KonsultasiDto>> Setujui(
            int id,
            [FromHeader(Name = "X-Dosen-Id")] int? headerDosenId)
        {
            var (konsultasi, error) = await MuatUntukAksiDosenAsync(id, headerDosenId);
            if (error is not null)
                return error;

            if (konsultasi!.StatusKonsultasi != KonsultasiStatus.Diajukan)
                return Conflict(new { message = "Hanya konsultasi berstatus Diajukan yang dapat disetujui." });

            konsultasi.StatusKonsultasi = KonsultasiStatus.Disetujui;
            await context.SaveChangesAsync();

            return Ok(await AmbilDtoAsync(id));
        }

        [HttpPut("{id:int}/tolak")]
        public async Task<ActionResult<KonsultasiDto>> Tolak(
            int id,
            [FromHeader(Name = "X-Dosen-Id")] int? headerDosenId,
            TolakKonsultasiDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.AlasanPenolakan))
                return BadRequest(new { message = "Alasan penolakan wajib diisi." });

            var (konsultasi, error) = await MuatUntukAksiDosenAsync(id, headerDosenId);
            if (error is not null)
                return error;

            if (konsultasi!.StatusKonsultasi != KonsultasiStatus.Diajukan)
                return Conflict(new { message = "Hanya konsultasi berstatus Diajukan yang dapat ditolak." });

            konsultasi.StatusKonsultasi = KonsultasiStatus.Ditolak;
            konsultasi.AlasanPenolakan = dto.AlasanPenolakan.Trim();
            KembalikanStatusJadwal(konsultasi.JadwalKonsultasi!);

            await context.SaveChangesAsync();

            return Ok(await AmbilDtoAsync(id));
        }

        [HttpPut("{id:int}/selesaikan")]
        public async Task<ActionResult<KonsultasiDto>> Selesaikan(
            int id,
            [FromHeader(Name = "X-Dosen-Id")] int? headerDosenId,
            SelesaikanKonsultasiDto? dto)
        {
            var (konsultasi, error) = await MuatUntukAksiDosenAsync(id, headerDosenId);
            if (error is not null)
                return error;

            if (konsultasi!.StatusKonsultasi != KonsultasiStatus.Disetujui)
                return Conflict(new { message = "Hanya konsultasi berstatus Disetujui yang dapat diselesaikan." });

            konsultasi.CatatanDosen = string.IsNullOrWhiteSpace(dto?.CatatanDosen)
                ? null
                : dto!.CatatanDosen.Trim();
            konsultasi.StatusKonsultasi = KonsultasiStatus.Selesai;

            await context.SaveChangesAsync();

            return Ok(await AmbilDtoAsync(id));
        }

        [HttpPut("{id:int}/batalkan")]
        public async Task<ActionResult<KonsultasiDto>> Batalkan(
            int id,
            [FromHeader(Name = "X-Mahasiswa-Id")] int? headerMahasiswaId,
            [FromHeader(Name = "X-Dosen-Id")] int? headerDosenId)
        {
            if (!headerMahasiswaId.HasValue && !headerDosenId.HasValue)
                return BadRequest(new { message = "Header X-Mahasiswa-Id atau X-Dosen-Id wajib diisi." });

            if ((headerMahasiswaId.HasValue && headerMahasiswaId.Value <= 0) ||
                (headerDosenId.HasValue && headerDosenId.Value <= 0))
            {
                return BadRequest(new { message = "Nilai header identitas pengguna tidak valid." });
            }

            var konsultasi = await context.Konsultasi
                .Include(k => k.JadwalKonsultasi)
                .Include(k => k.Mahasiswa)
                .FirstOrDefaultAsync(k => k.KonsultasiId == id);
            if (konsultasi is null)
                return NotFound(new { message = "Konsultasi tidak ditemukan." });

            if (headerMahasiswaId.HasValue && headerMahasiswaId.Value != konsultasi.MahasiswaId)
                return StatusCode(StatusCodes.Status403Forbidden,
                    new { message = "Anda tidak memiliki izin untuk membatalkan konsultasi ini." });

            if (headerDosenId.HasValue &&
                (konsultasi.JadwalKonsultasi!.DosenId != headerDosenId.Value ||
                 konsultasi.Mahasiswa!.DosenId != headerDosenId.Value))
            {
                return StatusCode(StatusCodes.Status403Forbidden,
                    new { message = "Dosen hanya dapat membatalkan konsultasi mahasiswa bimbingannya." });
            }

            if (!KonsultasiStatus.Berjalan.Contains(konsultasi.StatusKonsultasi))
                return Conflict(new { message = "Konsultasi dengan status saat ini tidak dapat dibatalkan." });

            if (konsultasi.WaktuCheckIn.HasValue)
                return Conflict(new { message = "Konsultasi yang sudah di-check-in tidak dapat dibatalkan." });

            if (konsultasi.StatusKonsultasi == KonsultasiStatus.Disetujui)
            {
                var jadwal = konsultasi.JadwalKonsultasi!;
                var (hariIni, jamSekarang) = WaktuSekarangLokal();
                var sedangBerlangsung = jadwal.Tanggal == hariIni &&
                                        jamSekarang >= jadwal.JamMulai &&
                                        jamSekarang < jadwal.JamSelesai;
                var sudahBerlalu = jadwal.Tanggal < hariIni ||
                                   (jadwal.Tanggal == hariIni && jamSekarang >= jadwal.JamSelesai);

                if (sedangBerlangsung)
                    return Conflict(new { message = "Konsultasi yang sedang berlangsung tidak dapat dibatalkan." });

                if (sudahBerlalu)
                    return Conflict(new { message = "Konsultasi yang jadwalnya sudah berlalu tidak dapat dibatalkan." });
            }

            konsultasi.StatusKonsultasi = KonsultasiStatus.Dibatalkan;
            KembalikanStatusJadwal(konsultasi.JadwalKonsultasi!);

            await context.SaveChangesAsync();

            return Ok(await AmbilDtoAsync(id));
        }

        [HttpPost("{id:int}/check-in")]
        public async Task<ActionResult<KonsultasiDto>> CheckIn(
            int id,
            [FromHeader(Name = "X-Mahasiswa-Id")] int? headerMahasiswaId,
            CheckInKonsultasiDto dto)
        {
            var konsultasi = await context.Konsultasi
                .Include(k => k.JadwalKonsultasi)
                .FirstOrDefaultAsync(k => k.KonsultasiId == id);
            if (konsultasi is null)
                return NotFound(new { message = "Konsultasi tidak ditemukan." });

            if (headerMahasiswaId.HasValue && headerMahasiswaId.Value != konsultasi.MahasiswaId)
                return StatusCode(StatusCodes.Status403Forbidden,
                    new { message = "Mahasiswa hanya dapat melakukan check-in pada konsultasinya sendiri." });

            if (konsultasi.StatusKonsultasi != KonsultasiStatus.Disetujui)
                return BadRequest(new { message = "Check-in hanya diperbolehkan untuk konsultasi yang sudah disetujui." });

            var jadwal = konsultasi.JadwalKonsultasi!;
            if (jadwal.Metode != MetodeKonsultasi.TatapMuka)
                return BadRequest(new { message = "Check-in lokasi hanya berlaku untuk konsultasi tatap muka." });

            if (konsultasi.WaktuCheckIn.HasValue)
                return Conflict(new { message = "Check-in sudah pernah dilakukan untuk konsultasi ini." });

            var lat = dto.Latitude!.Value;
            var lng = dto.Longitude!.Value;
            if (!double.IsFinite(lat) || lat < -90 || lat > 90)
                return BadRequest(new { message = "Latitude harus berada di antara -90 dan 90." });

            if (!double.IsFinite(lng) || lng < -180 || lng > 180)
                return BadRequest(new { message = "Longitude harus berada di antara -180 dan 180." });

            if (dto.AkurasiLokasi.HasValue &&
                (!double.IsFinite(dto.AkurasiLokasi.Value) || dto.AkurasiLokasi.Value <= 0))
            {
                return BadRequest(new { message = "Akurasi lokasi harus lebih besar dari 0." });
            }

            var opts = checkInOptions.Value;
            var waktuCheckIn = dto.WaktuCheckIn!.Value;

            if (waktuCheckIn.ToUniversalTime() > DateTimeOffset.UtcNow.AddMinutes(opts.MaxFutureSkewMinutes))
                return BadRequest(new { message = "Waktu check-in tidak valid karena mendahului waktu server." });

            var tz = opts.ResolveTimeZone();
            var checkInLokal = TimeZoneInfo.ConvertTime(waktuCheckIn, tz);

            if (opts.EnforceSameDay && DateOnly.FromDateTime(checkInLokal.DateTime) != jadwal.Tanggal)
                return BadRequest(new { message = "Check-in hanya dapat dilakukan pada hari konsultasi." });

            if (opts.EnforceTimeWindow)
            {
                var mulaiDateTime = jadwal.Tanggal.ToDateTime(jadwal.JamMulai);
                var mulaiLokal = new DateTimeOffset(mulaiDateTime, tz.GetUtcOffset(mulaiDateTime));
                var batasAwal = mulaiLokal.AddMinutes(-opts.MinutesBefore);
                var batasAkhir = mulaiLokal.AddMinutes(opts.MinutesAfter);

                if (checkInLokal < batasAwal || checkInLokal > batasAkhir)
                {
                    return BadRequest(new
                    {
                        message = $"Check-in hanya dapat dilakukan antara {batasAwal:HH:mm} sampai {batasAkhir:HH:mm} " +
                                  $"({opts.MinutesBefore} menit sebelum hingga {opts.MinutesAfter} menit sesudah jam mulai)."
                    });
                }
            }

            konsultasi.WaktuCheckIn = checkInLokal;
            konsultasi.LatitudeCheckIn = lat;
            konsultasi.LongitudeCheckIn = lng;
            konsultasi.AkurasiLokasi = dto.AkurasiLokasi;

            await context.SaveChangesAsync();

            return Ok(await AmbilDtoAsync(id));
        }

        private async Task<(Konsultasi? Konsultasi, ActionResult? Error)> MuatUntukAksiDosenAsync(
            int id, int? headerDosenId)
        {
            if (!headerDosenId.HasValue || headerDosenId.Value <= 0)
                return (null, BadRequest(new { message = "Header X-Dosen-Id wajib diisi." }));

            var konsultasi = await context.Konsultasi
                .Include(k => k.JadwalKonsultasi)
                .Include(k => k.Mahasiswa)
                .FirstOrDefaultAsync(k => k.KonsultasiId == id);
            if (konsultasi is null)
                return (null, NotFound(new { message = "Konsultasi tidak ditemukan." }));

            if (konsultasi.JadwalKonsultasi!.DosenId != headerDosenId.Value ||
                konsultasi.Mahasiswa!.DosenId != headerDosenId.Value)
            {
                return (null, StatusCode(StatusCodes.Status403Forbidden,
                    new { message = "Dosen hanya dapat memproses konsultasi mahasiswa bimbingannya." }));
            }

            return (konsultasi, null);
        }

        private void KembalikanStatusJadwal(JadwalKonsultasi jadwal)
        {
            var (hariIni, jamSekarang) = WaktuSekarangLokal();
            var belumLewat = jadwal.Tanggal > hariIni ||
                             (jadwal.Tanggal == hariIni && jadwal.JamMulai > jamSekarang);
            jadwal.StatusJadwal = belumLewat ? JadwalStatus.Tersedia : JadwalStatus.Dibatalkan;
        }

        private Task<KonsultasiDto?> AmbilDtoAsync(int id) =>
            context.Konsultasi
                .AsNoTracking()
                .Where(k => k.KonsultasiId == id)
                .Select(ProyeksiDto)
                .FirstOrDefaultAsync();

        private (DateOnly HariIni, TimeOnly JamSekarang) WaktuSekarangLokal()
        {
            var tz = checkInOptions.Value.ResolveTimeZone();
            var lokal = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, tz);
            return (DateOnly.FromDateTime(lokal.DateTime), TimeOnly.FromDateTime(lokal.DateTime));
        }

        private static bool IsSqliteUniqueViolation(DbUpdateException ex) =>
            ex.InnerException is SqliteException sqliteEx &&
            sqliteEx.SqliteErrorCode == 19 &&
            (sqliteEx.SqliteExtendedErrorCode is 2067 or 1555 ||
             sqliteEx.Message.Contains("UNIQUE", StringComparison.OrdinalIgnoreCase));
    }
}
