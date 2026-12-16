using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using SiakadSederhana.API.Data;
using SiakadSederhana.API.DTOs;
using SiakadSederhana.API.Models;
using SiakadSederhana.API.Options;

namespace SiakadSederhana.API.Tests
{
    public class JadwalKonsultasiControllerTests : IAsyncLifetime
    {
        private static readonly TimeZoneInfo Wib = new CheckInOptions().ResolveTimeZone();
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

        private static DateOnly HariIniWib() =>
            DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, Wib).DateTime);

        private static CreateJadwalKonsultasiDto JadwalValid(
            int dosenId = 1,
            int tambahHari = 1,
            string mulai = "09:00",
            string selesai = "09:45",
            string metode = MetodeKonsultasi.TatapMuka,
            string lokasi = "Ruang Dosen TI-201") => new()
        {
            DosenId = dosenId,
            Tanggal = HariIniWib().AddDays(tambahHari),
            JamMulai = TimeOnly.Parse(mulai),
            JamSelesai = TimeOnly.Parse(selesai),
            Metode = metode,
            Lokasi = lokasi,
            Keterangan = "Catatan uji"
        };

        private static async Task<string> BacaPesan(HttpResponseMessage respons)
        {
            var body = await respons.Content.ReadFromJsonAsync<JsonObject>();
            return body?["message"]?.GetValue<string>() ?? string.Empty;
        }

        private async Task<HttpResponseMessage> KirimDenganDosenAsync(
            HttpMethod method, string url, int? dosenId, object? payload = null)
        {
            using var req = new HttpRequestMessage(method, url);
            if (dosenId.HasValue)
                req.Headers.Add("X-Dosen-Id", dosenId.Value.ToString());
            if (payload is not null)
                req.Content = JsonContent.Create(payload);
            return await _klien.SendAsync(req);
        }

        [Fact]
        public async Task T10_Create_JadwalValid_Mengembalikan201DanStatusTersedia()
        {
            var respons = await KirimDenganDosenAsync(HttpMethod.Post, "api/jadwal-konsultasi", 1, JadwalValid());

            Assert.Equal(HttpStatusCode.Created, respons.StatusCode);
            var dto = await respons.Content.ReadFromJsonAsync<JadwalKonsultasiDto>();
            Assert.NotNull(dto);
            Assert.Equal(1, dto.DosenId);
            Assert.Equal("Dr. Anita Wijaya", dto.NamaDosen);
            Assert.Equal(JadwalStatus.Tersedia, dto.StatusJadwal);
            Assert.False(dto.AdaRiwayatKonsultasi);
        }

        [Theory]
        [InlineData("10:00", "09:30")]
        [InlineData("10:00", "10:00")]
        public async Task T11_Create_JamSelesaiTidakSetelahJamMulai_Mengembalikan400(string mulai, string selesai)
        {
            var respons = await _klien.PostAsJsonAsync("api/jadwal-konsultasi", JadwalValid(mulai: mulai, selesai: selesai));

            Assert.Equal(HttpStatusCode.BadRequest, respons.StatusCode);
            Assert.Contains("Jam selesai", await BacaPesan(respons), StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public async Task Create_TanggalLampau_Mengembalikan400()
        {
            var respons = await _klien.PostAsJsonAsync("api/jadwal-konsultasi", JadwalValid(tambahHari: -1));

            Assert.Equal(HttpStatusCode.BadRequest, respons.StatusCode);
            Assert.Contains("masa lalu", await BacaPesan(respons), StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public async Task Create_MetodeInvalid_Mengembalikan400()
        {
            var respons = await _klien.PostAsJsonAsync("api/jadwal-konsultasi", JadwalValid(metode: "Hybrid"));

            Assert.Equal(HttpStatusCode.BadRequest, respons.StatusCode);
        }

        [Fact]
        public async Task Create_DosenTidakAda_Mengembalikan400()
        {
            var respons = await _klien.PostAsJsonAsync("api/jadwal-konsultasi", JadwalValid(dosenId: 999));

            Assert.Equal(HttpStatusCode.BadRequest, respons.StatusCode);
        }

        [Fact]
        public async Task Create_HeaderDosenBerbedaDenganBody_Mengembalikan403()
        {
            var respons = await KirimDenganDosenAsync(HttpMethod.Post, "api/jadwal-konsultasi", 2, JadwalValid(dosenId: 1));

            Assert.Equal(HttpStatusCode.Forbidden, respons.StatusCode);
        }

        [Fact]
        public async Task Create_JadwalOverlapDosenSama_Mengembalikan409_TetapiDosenLainDiizinkan()
        {
            var pertama = await _klien.PostAsJsonAsync("api/jadwal-konsultasi", JadwalValid(1, 2, "09:00", "10:00"));
            Assert.Equal(HttpStatusCode.Created, pertama.StatusCode);

            var bentrok = await _klien.PostAsJsonAsync("api/jadwal-konsultasi", JadwalValid(1, 2, "09:30", "10:30"));
            Assert.Equal(HttpStatusCode.Conflict, bentrok.StatusCode);

            var bersebelahan = await _klien.PostAsJsonAsync("api/jadwal-konsultasi", JadwalValid(1, 2, "10:00", "10:45"));
            Assert.Equal(HttpStatusCode.Created, bersebelahan.StatusCode);

            var dosenLain = await _klien.PostAsJsonAsync("api/jadwal-konsultasi", JadwalValid(2, 2, "09:30", "10:30"));
            Assert.Equal(HttpStatusCode.Created, dosenLain.StatusCode);
        }

        [Fact]
        public async Task T12_GetTersediaByDosen_HanyaMengembalikanSlotTersediaBelumLewatMilikDosen()
        {
            using (var scope = _pabrik.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<SiakadDbContext>();
                var hariIni = HariIniWib();
                db.JadwalKonsultasi.AddRange(
                    new JadwalKonsultasi { DosenId = 1, Tanggal = hariIni.AddDays(1), JamMulai = new(9, 0), JamSelesai = new(9, 45), Metode = MetodeKonsultasi.TatapMuka, Lokasi = "R1", StatusJadwal = JadwalStatus.Tersedia },
                    new JadwalKonsultasi { DosenId = 1, Tanggal = hariIni.AddDays(1), JamMulai = new(10, 0), JamSelesai = new(10, 45), Metode = MetodeKonsultasi.Online, Lokasi = "L1", StatusJadwal = JadwalStatus.Dipesan },
                    new JadwalKonsultasi { DosenId = 1, Tanggal = hariIni.AddDays(1), JamMulai = new(11, 0), JamSelesai = new(11, 45), Metode = MetodeKonsultasi.Online, Lokasi = "L2", StatusJadwal = JadwalStatus.Dibatalkan },
                    new JadwalKonsultasi { DosenId = 1, Tanggal = hariIni.AddDays(-1), JamMulai = new(9, 0), JamSelesai = new(9, 45), Metode = MetodeKonsultasi.TatapMuka, Lokasi = "R2", StatusJadwal = JadwalStatus.Tersedia },
                    new JadwalKonsultasi { DosenId = 2, Tanggal = hariIni.AddDays(1), JamMulai = new(9, 0), JamSelesai = new(9, 45), Metode = MetodeKonsultasi.TatapMuka, Lokasi = "R3", StatusJadwal = JadwalStatus.Tersedia });
                await db.SaveChangesAsync();
            }

            var daftar = await _klien.GetFromJsonAsync<List<JadwalKonsultasiDto>>("api/dosen/1/jadwal-konsultasi/tersedia");
            Assert.NotNull(daftar);
            var satu = Assert.Single(daftar);
            Assert.Equal(1, satu.DosenId);
            Assert.Equal("R1", satu.Lokasi);

            var semua = await _klien.GetFromJsonAsync<List<JadwalKonsultasiDto>>("api/jadwal-konsultasi?status=Dipesan");
            Assert.NotNull(semua);
            Assert.Single(semua);
        }

        [Fact]
        public async Task GetByIdDanByDosen_IdTidakAda_Mengembalikan404()
        {
            Assert.Equal(HttpStatusCode.NotFound, (await _klien.GetAsync("api/jadwal-konsultasi/999")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await _klien.GetAsync("api/dosen/999/jadwal-konsultasi")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await _klien.GetAsync("api/dosen/999/jadwal-konsultasi/tersedia")).StatusCode);
        }

        [Fact]
        public async Task Update_ValidasiHeaderOwnershipStatusDanDipesan()
        {
            var created = await (await _klien.PostAsJsonAsync("api/jadwal-konsultasi", JadwalValid()))
                .Content.ReadFromJsonAsync<JadwalKonsultasiDto>();
            Assert.NotNull(created);

            var updateDto = new UpdateJadwalKonsultasiDto
            {
                Tanggal = HariIniWib().AddDays(3),
                JamMulai = new(13, 0),
                JamSelesai = new(13, 45),
                Metode = MetodeKonsultasi.Online,
                Lokasi = "https://meet.google.com/baru",
                StatusJadwal = JadwalStatus.Dibatalkan
            };

            Assert.Equal(HttpStatusCode.BadRequest,
                (await KirimDenganDosenAsync(HttpMethod.Put, $"api/jadwal-konsultasi/{created.JadwalKonsultasiId}", null, updateDto)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden,
                (await KirimDenganDosenAsync(HttpMethod.Put, $"api/jadwal-konsultasi/{created.JadwalKonsultasiId}", 2, updateDto)).StatusCode);

            var ok = await KirimDenganDosenAsync(HttpMethod.Put, $"api/jadwal-konsultasi/{created.JadwalKonsultasiId}", 1, updateDto);
            Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
            var updated = await ok.Content.ReadFromJsonAsync<JadwalKonsultasiDto>();
            Assert.Equal(JadwalStatus.Dibatalkan, updated!.StatusJadwal);

            updateDto.StatusJadwal = JadwalStatus.Dipesan;
            Assert.Equal(HttpStatusCode.BadRequest,
                (await KirimDenganDosenAsync(HttpMethod.Put, $"api/jadwal-konsultasi/{created.JadwalKonsultasiId}", 1, updateDto)).StatusCode);

            // Jadwal yang sudah berstatus Dipesan tidak boleh diubah.
            var dipesan = await (await _klien.PostAsJsonAsync("api/jadwal-konsultasi", JadwalValid(1, 4, "14:00", "14:45")))
                .Content.ReadFromJsonAsync<JadwalKonsultasiDto>();
            var booking = await _klien.PostAsJsonAsync("api/konsultasi", new CreateKonsultasiDto
            {
                JadwalKonsultasiId = dipesan!.JadwalKonsultasiId,
                MahasiswaId = 1,
                Topik = "Kunci slot",
                Deskripsi = "Deskripsi"
            });
            Assert.Equal(HttpStatusCode.Created, booking.StatusCode);

            updateDto.StatusJadwal = JadwalStatus.Tersedia;
            Assert.Equal(HttpStatusCode.Conflict,
                (await KirimDenganDosenAsync(HttpMethod.Put, $"api/jadwal-konsultasi/{dipesan.JadwalKonsultasiId}", 1, updateDto)).StatusCode);
        }

        [Fact]
        public async Task Delete_TanpaRiwayatBerhasil_DenganRiwayatDitolak409()
        {
            var bebas = await (await _klien.PostAsJsonAsync("api/jadwal-konsultasi", JadwalValid(1, 2, "08:00", "08:45")))
                .Content.ReadFromJsonAsync<JadwalKonsultasiDto>();
            var punyaRiwayat = await (await _klien.PostAsJsonAsync("api/jadwal-konsultasi", JadwalValid(1, 2, "09:00", "09:45")))
                .Content.ReadFromJsonAsync<JadwalKonsultasiDto>();

            using (var scope = _pabrik.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<SiakadDbContext>();
                db.Konsultasi.Add(new Konsultasi
                {
                    JadwalKonsultasiId = punyaRiwayat!.JadwalKonsultasiId,
                    MahasiswaId = 1,
                    Topik = "Riwayat ditolak",
                    Deskripsi = "Deskripsi",
                    TanggalPengajuan = DateTime.UtcNow,
                    StatusKonsultasi = KonsultasiStatus.Ditolak,
                    AlasanPenolakan = "Penuh"
                });
                await db.SaveChangesAsync();
            }

            Assert.Equal(HttpStatusCode.BadRequest,
                (await KirimDenganDosenAsync(HttpMethod.Delete, $"api/jadwal-konsultasi/{bebas!.JadwalKonsultasiId}", null)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden,
                (await KirimDenganDosenAsync(HttpMethod.Delete, $"api/jadwal-konsultasi/{bebas.JadwalKonsultasiId}", 2)).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent,
                (await KirimDenganDosenAsync(HttpMethod.Delete, $"api/jadwal-konsultasi/{bebas.JadwalKonsultasiId}", 1)).StatusCode);

            var konflik = await KirimDenganDosenAsync(HttpMethod.Delete, $"api/jadwal-konsultasi/{punyaRiwayat!.JadwalKonsultasiId}", 1);
            Assert.Equal(HttpStatusCode.Conflict, konflik.StatusCode);
        }

        [Fact]
        public async Task DeleteDosen_MasihMemilikiJadwal_Mengembalikan409()
        {
            var dosenResp = await _klien.PostAsJsonAsync("api/dosen", new CreateDosenDto
            {
                Nidn = "0599112233",
                NamaDosen = "Dosen Punya Jadwal",
                Email = "punya.jadwal@kampus.ac.id",
                Prodi = "Sistem Informasi"
            });
            var dosen = await dosenResp.Content.ReadFromJsonAsync<DosenDto>();
            Assert.NotNull(dosen);

            var jadwalResp = await _klien.PostAsJsonAsync("api/jadwal-konsultasi", JadwalValid(dosen.DosenId));
            Assert.Equal(HttpStatusCode.Created, jadwalResp.StatusCode);

            var hapusResp = await _klien.DeleteAsync($"api/dosen/{dosen.DosenId}");
            Assert.Equal(HttpStatusCode.Conflict, hapusResp.StatusCode);
            Assert.Contains("jadwal konsultasi", await BacaPesan(hapusResp), StringComparison.OrdinalIgnoreCase);
        }
    }
}
