using System.Linq.Expressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SiakadSederhana.API.Data;
using SiakadSederhana.API.DTOs;
using SiakadSederhana.API.Models;
using SiakadSederhana.API.Options;

namespace SiakadSederhana.API.Controllers
{
    [ApiController]
    [Route("api/jadwal-konsultasi")]
    public class JadwalKonsultasiController(
        SiakadDbContext context,
        IOptions<CheckInOptions> checkInOptions) : ControllerBase
    {
        private static readonly Expression<Func<JadwalKonsultasi, JadwalKonsultasiDto>> ProyeksiDto =
            j => new JadwalKonsultasiDto(
                j.JadwalKonsultasiId,
                j.DosenId,
                j.Dosen != null ? j.Dosen.NamaDosen : "-",
                j.Tanggal,
                j.JamMulai,
                j.JamSelesai,
                j.Metode,
                j.Lokasi,
                j.Keterangan,
                j.StatusJadwal,
                j.DaftarKonsultasi.Any());

        [HttpGet]
        public async Task<ActionResult<IEnumerable<JadwalKonsultasiDto>>> GetAll([FromQuery] string? status = null)
        {
            var query = context.JadwalKonsultasi.AsNoTracking();

            if (!string.IsNullOrWhiteSpace(status))
            {
                var statusBersih = status.Trim();
                query = query.Where(j => j.StatusJadwal == statusBersih);
            }

            return await query
                .OrderBy(j => j.Tanggal)
                .ThenBy(j => j.JamMulai)
                .Select(ProyeksiDto)
                .ToListAsync();
        }

        [HttpGet("{id:int}")]
        public async Task<ActionResult<JadwalKonsultasiDto>> GetById(int id)
        {
            var jadwal = await context.JadwalKonsultasi
                .AsNoTracking()
                .Where(j => j.JadwalKonsultasiId == id)
                .Select(ProyeksiDto)
                .FirstOrDefaultAsync();

            if (jadwal is null)
                return NotFound(new { message = "Jadwal konsultasi tidak ditemukan." });

            return jadwal;
        }

        [HttpGet("/api/dosen/{dosenId:int}/jadwal-konsultasi")]
        public async Task<ActionResult<IEnumerable<JadwalKonsultasiDto>>> GetByDosen(int dosenId)
        {
            if (!await context.Dosen.AnyAsync(d => d.DosenId == dosenId))
                return NotFound(new { message = "Dosen tidak ditemukan." });

            return await context.JadwalKonsultasi
                .AsNoTracking()
                .Where(j => j.DosenId == dosenId)
                .OrderBy(j => j.Tanggal)
                .ThenBy(j => j.JamMulai)
                .Select(ProyeksiDto)
                .ToListAsync();
        }

        [HttpGet("/api/dosen/{dosenId:int}/jadwal-konsultasi/tersedia")]
        public async Task<ActionResult<IEnumerable<JadwalKonsultasiDto>>> GetTersediaByDosen(int dosenId)
        {
            if (!await context.Dosen.AnyAsync(d => d.DosenId == dosenId))
                return NotFound(new { message = "Dosen tidak ditemukan." });

            var (hariIni, jamSekarang) = WaktuSekarangLokal();

            var kandidat = await context.JadwalKonsultasi
                .AsNoTracking()
                .Where(j => j.DosenId == dosenId &&
                            j.StatusJadwal == JadwalStatus.Tersedia &&
                            j.Tanggal >= hariIni)
                .OrderBy(j => j.Tanggal)
                .ThenBy(j => j.JamMulai)
                .Select(ProyeksiDto)
                .ToListAsync();

            // Filter TimeOnly di memori agar tidak bergantung pada perbandingan teks pecahan detik SQLite.
            return kandidat
                .Where(j => j.Tanggal > hariIni || j.JamMulai > jamSekarang)
                .ToList();
        }

        [HttpPost]
        public async Task<ActionResult<JadwalKonsultasiDto>> Create(
            [FromHeader(Name = "X-Dosen-Id")] int? headerDosenId,
            CreateJadwalKonsultasiDto dto)
        {
            if (headerDosenId.HasValue && headerDosenId.Value != dto.DosenId)
                return StatusCode(StatusCodes.Status403Forbidden,
                    new { message = "Dosen hanya dapat membuat jadwal untuk dirinya sendiri." });

            var dosen = await context.Dosen.AsNoTracking().FirstOrDefaultAsync(d => d.DosenId == dto.DosenId);
            if (dosen is null)
                return BadRequest(new { message = "Dosen dengan ID tersebut tidak ditemukan." });

            var tanggal = dto.Tanggal!.Value;
            var jamMulai = dto.JamMulai!.Value;
            var jamSelesai = dto.JamSelesai!.Value;
            var metode = dto.Metode.Trim();
            var lokasi = dto.Lokasi.Trim();

            var error = await ValidasiJadwalAsync(
                dto.DosenId, tanggal, jamMulai, jamSelesai, metode, lokasi,
                cekWaktuMasaDepan: true, cekOverlap: true, kecualiJadwalId: null);
            if (error is not null)
                return error;

            var jadwal = new JadwalKonsultasi
            {
                DosenId = dto.DosenId,
                Tanggal = tanggal,
                JamMulai = jamMulai,
                JamSelesai = jamSelesai,
                Metode = metode,
                Lokasi = lokasi,
                Keterangan = string.IsNullOrWhiteSpace(dto.Keterangan) ? null : dto.Keterangan.Trim(),
                StatusJadwal = JadwalStatus.Tersedia
            };

            context.JadwalKonsultasi.Add(jadwal);
            await context.SaveChangesAsync();

            var hasil = new JadwalKonsultasiDto(
                jadwal.JadwalKonsultasiId,
                jadwal.DosenId,
                dosen.NamaDosen,
                jadwal.Tanggal,
                jadwal.JamMulai,
                jadwal.JamSelesai,
                jadwal.Metode,
                jadwal.Lokasi,
                jadwal.Keterangan,
                jadwal.StatusJadwal,
                false);

            return CreatedAtAction(nameof(GetById), new { id = jadwal.JadwalKonsultasiId }, hasil);
        }

        [HttpPut("{id:int}")]
        public async Task<ActionResult<JadwalKonsultasiDto>> Update(
            int id,
            [FromHeader(Name = "X-Dosen-Id")] int? headerDosenId,
            UpdateJadwalKonsultasiDto dto)
        {
            if (!headerDosenId.HasValue || headerDosenId.Value <= 0)
                return BadRequest(new { message = "Header X-Dosen-Id wajib diisi." });

            var jadwal = await context.JadwalKonsultasi.FindAsync(id);
            if (jadwal is null)
                return NotFound(new { message = "Jadwal konsultasi tidak ditemukan." });

            if (jadwal.DosenId != headerDosenId.Value)
                return StatusCode(StatusCodes.Status403Forbidden,
                    new { message = "Dosen hanya dapat mengubah jadwal miliknya sendiri." });

            var punyaKonsultasiAktif = await context.Konsultasi
                .AnyAsync(k => k.JadwalKonsultasiId == id && KonsultasiStatus.Aktif.Contains(k.StatusKonsultasi));
            if (jadwal.StatusJadwal == JadwalStatus.Dipesan || punyaKonsultasiAktif)
                return Conflict(new { message = "Jadwal yang sudah dipesan tidak dapat diubah." });

            var targetStatus = string.IsNullOrWhiteSpace(dto.StatusJadwal)
                ? jadwal.StatusJadwal
                : dto.StatusJadwal.Trim();

            if (targetStatus != JadwalStatus.Tersedia && targetStatus != JadwalStatus.Dibatalkan)
                return BadRequest(new { message = "Status jadwal hanya dapat diubah menjadi Tersedia atau Dibatalkan." });

            var tanggal = dto.Tanggal!.Value;
            var jamMulai = dto.JamMulai!.Value;
            var jamSelesai = dto.JamSelesai!.Value;
            var metode = dto.Metode.Trim();
            var lokasi = dto.Lokasi.Trim();

            var sedangDibuka = targetStatus == JadwalStatus.Tersedia;
            var error = await ValidasiJadwalAsync(
                jadwal.DosenId, tanggal, jamMulai, jamSelesai, metode, lokasi,
                cekWaktuMasaDepan: sedangDibuka, cekOverlap: sedangDibuka, kecualiJadwalId: id);
            if (error is not null)
                return error;

            jadwal.Tanggal = tanggal;
            jadwal.JamMulai = jamMulai;
            jadwal.JamSelesai = jamSelesai;
            jadwal.Metode = metode;
            jadwal.Lokasi = lokasi;
            jadwal.Keterangan = string.IsNullOrWhiteSpace(dto.Keterangan) ? null : dto.Keterangan.Trim();
            jadwal.StatusJadwal = targetStatus;

            await context.SaveChangesAsync();

            var hasil = await context.JadwalKonsultasi
                .AsNoTracking()
                .Where(j => j.JadwalKonsultasiId == id)
                .Select(ProyeksiDto)
                .FirstAsync();

            return Ok(hasil);
        }

        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete(
            int id,
            [FromHeader(Name = "X-Dosen-Id")] int? headerDosenId)
        {
            if (!headerDosenId.HasValue || headerDosenId.Value <= 0)
                return BadRequest(new { message = "Header X-Dosen-Id wajib diisi." });

            var jadwal = await context.JadwalKonsultasi.FindAsync(id);
            if (jadwal is null)
                return NotFound(new { message = "Jadwal konsultasi tidak ditemukan." });

            if (jadwal.DosenId != headerDosenId.Value)
                return StatusCode(StatusCodes.Status403Forbidden,
                    new { message = "Dosen hanya dapat menghapus jadwal miliknya sendiri." });

            if (await context.Konsultasi.AnyAsync(k => k.JadwalKonsultasiId == id))
                return Conflict(new { message = "Jadwal tidak dapat dihapus karena sudah memiliki riwayat konsultasi." });

            context.JadwalKonsultasi.Remove(jadwal);
            await context.SaveChangesAsync();
            return NoContent();
        }

        private async Task<ActionResult?> ValidasiJadwalAsync(
            int dosenId,
            DateOnly tanggal,
            TimeOnly jamMulai,
            TimeOnly jamSelesai,
            string metode,
            string lokasi,
            bool cekWaktuMasaDepan,
            bool cekOverlap,
            int? kecualiJadwalId)
        {
            if (metode != MetodeKonsultasi.TatapMuka && metode != MetodeKonsultasi.Online)
                return BadRequest(new { message = "Metode konsultasi harus TatapMuka atau Online." });

            if (string.IsNullOrWhiteSpace(lokasi))
                return BadRequest(new { message = "Lokasi atau tautan wajib diisi." });

            if (jamSelesai <= jamMulai)
                return BadRequest(new { message = "Jam selesai harus lebih akhir dari jam mulai." });

            if (cekWaktuMasaDepan)
            {
                var (hariIni, jamSekarang) = WaktuSekarangLokal();
                if (tanggal < hariIni)
                    return BadRequest(new { message = "Tanggal jadwal tidak boleh di masa lalu." });

                if (tanggal == hariIni && jamMulai <= jamSekarang)
                    return BadRequest(new { message = "Jam mulai jadwal hari ini harus lebih akhir dari waktu sekarang." });
            }

            if (cekOverlap)
            {
                var slotHariSama = await context.JadwalKonsultasi
                    .AsNoTracking()
                    .Where(j => j.DosenId == dosenId &&
                                j.Tanggal == tanggal &&
                                j.StatusJadwal != JadwalStatus.Dibatalkan &&
                                (!kecualiJadwalId.HasValue || j.JadwalKonsultasiId != kecualiJadwalId.Value))
                    .Select(j => new { j.JamMulai, j.JamSelesai })
                    .ToListAsync();

                if (slotHariSama.Any(s => jamMulai < s.JamSelesai && jamSelesai > s.JamMulai))
                    return Conflict(new { message = "Jadwal bentrok dengan slot jadwal lain pada tanggal dan jam tersebut." });
            }

            return null;
        }

        private (DateOnly HariIni, TimeOnly JamSekarang) WaktuSekarangLokal()
        {
            var tz = checkInOptions.Value.ResolveTimeZone();
            var lokal = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, tz);
            return (DateOnly.FromDateTime(lokal.DateTime), TimeOnly.FromDateTime(lokal.DateTime));
        }
    }
}
