using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SiakadSederhana.API.Data;
using SiakadSederhana.API.Models;
using SiakadSederhana.API.Options;

namespace SiakadSederhana.API.Tests
{
    public class HealthAndSchemaTests : IAsyncLifetime
    {
        private ApiTestFactory _pabrik = null!;
        private HttpClient _klien = null!;

        public Task InitializeAsync()
        {
            _pabrik = new ApiTestFactory();
            _klien = _pabrik.CreateClient();
            return Task.CompletedTask;
        }

        public async Task DisposeAsync()
        {
            _klien.Dispose();
            await _pabrik.DisposeAsync();
        }

        [Fact]
        public async Task GetHealth_MengembalikanOkDenganStatusDanTimeZone()
        {
            var respons = await _klien.GetAsync("api/health");

            Assert.Equal(HttpStatusCode.OK, respons.StatusCode);
            var body = await respons.Content.ReadFromJsonAsync<JsonObject>();
            Assert.NotNull(body);
            Assert.Equal("ok", body["status"]?.GetValue<string>());
            Assert.Equal("Asia/Jakarta", body["timeZone"]?.GetValue<string>());
            Assert.True(DateTimeOffset.TryParse(body["serverTime"]?.GetValue<string>(), out _));
        }

        [Fact]
        public async Task EnvironmentTesting_MelewatiSeedDemoPerwalian()
        {
            using var scope = _pabrik.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<SiakadDbContext>();

            Assert.Equal(3, await db.Dosen.CountAsync());
            Assert.Equal(5, await db.Mahasiswa.CountAsync());
            Assert.Equal(0, await db.JadwalKonsultasi.CountAsync());
            Assert.Equal(0, await db.Konsultasi.CountAsync());
        }

        [Fact]
        public async Task SeedDemoAsync_IdempotentDanMembuatDataSemuaSkenario()
        {
            using var scope = _pabrik.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<SiakadDbContext>();
            var tz = new CheckInOptions().ResolveTimeZone();

            await DbInitializer.SeedDemoAsync(db, tz);
            await DbInitializer.SeedDemoAsync(db, tz);

            Assert.Equal(11, await db.JadwalKonsultasi.CountAsync());
            Assert.Equal(7, await db.Konsultasi.CountAsync());

            var hariIni = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, tz).DateTime);
            var adaSiapCheckIn = await db.Konsultasi
                .Include(k => k.JadwalKonsultasi)
                .AnyAsync(k =>
                    k.StatusKonsultasi == KonsultasiStatus.Disetujui &&
                    k.WaktuCheckIn == null &&
                    k.JadwalKonsultasi != null &&
                    k.JadwalKonsultasi.Metode == MetodeKonsultasi.TatapMuka &&
                    k.JadwalKonsultasi.Tanggal == hariIni);

            Assert.True(adaSiapCheckIn);
        }

        [Fact]
        public async Task FilteredUniqueIndex_MenolakDuaKonsultasiAktifPadaSlotSama()
        {
            using var scope = _pabrik.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<SiakadDbContext>();

            var jadwal = new JadwalKonsultasi
            {
                DosenId = 1,
                Tanggal = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)),
                JamMulai = new TimeOnly(9, 0),
                JamSelesai = new TimeOnly(9, 45),
                Metode = MetodeKonsultasi.TatapMuka,
                Lokasi = "Ruang TI-201",
                StatusJadwal = JadwalStatus.Tersedia
            };
            db.JadwalKonsultasi.Add(jadwal);
            await db.SaveChangesAsync();

            db.Konsultasi.Add(new Konsultasi
            {
                JadwalKonsultasiId = jadwal.JadwalKonsultasiId,
                MahasiswaId = 1,
                Topik = "Topik 1",
                Deskripsi = "Deskripsi 1",
                TanggalPengajuan = DateTime.UtcNow,
                StatusKonsultasi = KonsultasiStatus.Diajukan
            });
            await db.SaveChangesAsync();

            db.Konsultasi.Add(new Konsultasi
            {
                JadwalKonsultasiId = jadwal.JadwalKonsultasiId,
                MahasiswaId = 2,
                Topik = "Topik 2",
                Deskripsi = "Deskripsi 2",
                TanggalPengajuan = DateTime.UtcNow,
                StatusKonsultasi = KonsultasiStatus.Diajukan
            });

            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }

        [Fact]
        public async Task FilteredUniqueIndex_MengizinkanPesanUlangSetelahDitolakAtauDibatalkan()
        {
            using var scope = _pabrik.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<SiakadDbContext>();

            var jadwal = new JadwalKonsultasi
            {
                DosenId = 1,
                Tanggal = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2)),
                JamMulai = new TimeOnly(10, 0),
                JamSelesai = new TimeOnly(10, 45),
                Metode = MetodeKonsultasi.Online,
                Lokasi = "https://meet.google.com/uji-ulang",
                StatusJadwal = JadwalStatus.Tersedia
            };
            db.JadwalKonsultasi.Add(jadwal);
            await db.SaveChangesAsync();

            db.Konsultasi.AddRange(
                new Konsultasi
                {
                    JadwalKonsultasiId = jadwal.JadwalKonsultasiId,
                    MahasiswaId = 1,
                    Topik = "Percobaan ditolak",
                    Deskripsi = "Deskripsi",
                    TanggalPengajuan = DateTime.UtcNow.AddHours(-2),
                    StatusKonsultasi = KonsultasiStatus.Ditolak,
                    AlasanPenolakan = "Bentrok"
                },
                new Konsultasi
                {
                    JadwalKonsultasiId = jadwal.JadwalKonsultasiId,
                    MahasiswaId = 2,
                    Topik = "Percobaan dibatalkan",
                    Deskripsi = "Deskripsi",
                    TanggalPengajuan = DateTime.UtcNow.AddHours(-1),
                    StatusKonsultasi = KonsultasiStatus.Dibatalkan
                },
                new Konsultasi
                {
                    JadwalKonsultasiId = jadwal.JadwalKonsultasiId,
                    MahasiswaId = 1,
                    Topik = "Pengajuan ulang aktif",
                    Deskripsi = "Deskripsi",
                    TanggalPengajuan = DateTime.UtcNow,
                    StatusKonsultasi = KonsultasiStatus.Diajukan
                });

            await db.SaveChangesAsync();

            var total = await db.Konsultasi.CountAsync(k => k.JadwalKonsultasiId == jadwal.JadwalKonsultasiId);
            Assert.Equal(3, total);
        }

        [Fact]
        public async Task DeleteBehaviorRestrict_MenolakHapusDosenDenganJadwalDanMahasiswaDenganKonsultasi()
        {
            using var scope = _pabrik.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<SiakadDbContext>();

            var dosenBaru = new Dosen
            {
                Nidn = "0599887766",
                NamaDosen = "Dosen Uji Restrict",
                Email = "restrict@kampus.ac.id",
                Prodi = "Informatika"
            };
            db.Dosen.Add(dosenBaru);
            await db.SaveChangesAsync();

            var jadwal = new JadwalKonsultasi
            {
                DosenId = dosenBaru.DosenId,
                Tanggal = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3)),
                JamMulai = new TimeOnly(8, 0),
                JamSelesai = new TimeOnly(8, 45),
                Metode = MetodeKonsultasi.TatapMuka,
                Lokasi = "Ruang A",
                StatusJadwal = JadwalStatus.Tersedia
            };
            db.JadwalKonsultasi.Add(jadwal);
            await db.SaveChangesAsync();

            db.ChangeTracker.Clear();
            var dosenTersimpan = await db.Dosen.FindAsync(dosenBaru.DosenId);
            db.Dosen.Remove(dosenTersimpan!);
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());

            db.ChangeTracker.Clear();
            db.Konsultasi.Add(new Konsultasi
            {
                JadwalKonsultasiId = jadwal.JadwalKonsultasiId,
                MahasiswaId = 1,
                Topik = "Uji restrict",
                Deskripsi = "Deskripsi",
                TanggalPengajuan = DateTime.UtcNow,
                StatusKonsultasi = KonsultasiStatus.Diajukan
            });
            await db.SaveChangesAsync();

            db.ChangeTracker.Clear();
            var mhsTersimpan = await db.Mahasiswa.FindAsync(1);
            db.Mahasiswa.Remove(mhsTersimpan!);
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }
    }
}
