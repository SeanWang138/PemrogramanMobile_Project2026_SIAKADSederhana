using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SiakadSederhana.API.Data;
using SiakadSederhana.API.DTOs;
using SiakadSederhana.API.Models;

namespace SiakadSederhana.API.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class MahasiswaController(SiakadDbContext context) : ControllerBase
    {
        [HttpGet]
        public async Task<ActionResult<IEnumerable<MahasiswaDto>>> GetAll()
        {
            return await context.Mahasiswa
                .Include(m => m.DosenWali)
                .Select(m => new MahasiswaDto(
                    m.MahasiswaId, m.Nim, m.NamaMahasiswa, m.Email, m.Angkatan, m.DosenId,
                    m.DosenWali != null ? m.DosenWali.NamaDosen : "-"
                )).ToListAsync();
        }

        [HttpGet("{id:int}")]
        public async Task<ActionResult<MahasiswaDto>> GetById(int id)
        {
            var m = await context.Mahasiswa.Include(x => x.DosenWali).FirstOrDefaultAsync(x => x.MahasiswaId == id);
            if (m == null) return NotFound(new { message = "Mahasiswa tidak ditemukan." });
            return new MahasiswaDto(m.MahasiswaId, m.Nim, m.NamaMahasiswa, m.Email, m.Angkatan, m.DosenId, m.DosenWali?.NamaDosen ?? "-");
        }

        [HttpPost]
        public async Task<ActionResult> Create(CreateMahasiswaDto dto)
        {
            var nim = dto.Nim.Trim();
            if (await context.Mahasiswa.AnyAsync(m => m.Nim.ToLower() == nim.ToLower()))
                return Conflict(new { message = "NIM sudah terdaftar." });

            var dosen = await context.Dosen.FindAsync(dto.DosenId);
            if (dosen == null)
                return BadRequest(new { message = "Dosen wali dengan ID tersebut tidak ditemukan. Silakan pilih dosen yang tersedia." });

            var mhs = new Mahasiswa
            {
                Nim = nim,
                NamaMahasiswa = dto.NamaMahasiswa.Trim(),
                Email = dto.Email.Trim(),
                Angkatan = dto.Angkatan,
                DosenId = dosen.DosenId
            };
            context.Mahasiswa.Add(mhs);
            await context.SaveChangesAsync();

            var result = new MahasiswaDto(mhs.MahasiswaId, mhs.Nim, mhs.NamaMahasiswa, mhs.Email, mhs.Angkatan, mhs.DosenId, dosen.NamaDosen);
            return CreatedAtAction(nameof(GetById), new { id = mhs.MahasiswaId }, result);
        }

        [HttpPut("{id:int}")]
        public async Task<IActionResult> Update(int id, CreateMahasiswaDto dto)
        {
            var m = await context.Mahasiswa.FindAsync(id);
            if (m == null) return NotFound(new { message = "Mahasiswa tidak ditemukan." });

            var nim = dto.Nim.Trim();
            if (await context.Mahasiswa.AnyAsync(x => x.Nim.ToLower() == nim.ToLower() && x.MahasiswaId != id))
                return Conflict(new { message = "NIM sudah digunakan mahasiswa lain." });

            if (!await context.Dosen.AnyAsync(d => d.DosenId == dto.DosenId))
                return BadRequest(new { message = "Dosen wali dengan ID tersebut tidak ditemukan. Silakan pilih dosen yang tersedia." });

            if (m.DosenId != dto.DosenId &&
                await context.Konsultasi.AnyAsync(k => k.MahasiswaId == id && KonsultasiStatus.Berjalan.Contains(k.StatusKonsultasi)))
            {
                return Conflict(new { message = "Dosen wali tidak dapat diubah karena mahasiswa masih memiliki konsultasi aktif." });
            }

            m.Nim = nim;
            m.NamaMahasiswa = dto.NamaMahasiswa.Trim();
            m.Email = dto.Email.Trim();
            m.Angkatan = dto.Angkatan;
            m.DosenId = dto.DosenId;
            await context.SaveChangesAsync();
            return NoContent();
        }

        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete(int id)
        {
            var m = await context.Mahasiswa.FindAsync(id);
            if (m == null) return NotFound(new { message = "Mahasiswa tidak ditemukan." });

            if (await context.Konsultasi.AnyAsync(k => k.MahasiswaId == id))
                return Conflict(new { message = "Mahasiswa tidak dapat dihapus karena masih memiliki riwayat konsultasi." });

            context.Mahasiswa.Remove(m);
            await context.SaveChangesAsync();
            return NoContent();
        }
    }
}
