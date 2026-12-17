using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SiakadSederhana.API.Data;
using SiakadSederhana.API.DTOs;
using SiakadSederhana.API.Models;
using SiakadSederhana.API.Options;

namespace SiakadSederhana.API.Tests
{
    public class KonsultasiControllerTests : IAsyncLifetime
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

        private static DateTimeOffset SekarangWib() =>
            TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, Wib);

        private async Task<JadwalKonsultasiDto> BuatJadwalAsync(
            int dosenId = 1,
            int tambahHari = 2,
            string mulai = "09:00",
            string selesai = "09:45",
            string metode = MetodeKonsultasi.TatapMuka)
        {
            var resp = await _klien.PostAsJsonAsync("api/jadwal-konsultasi", new CreateJadwalKonsultasiDto
            {
                DosenId = dosenId,
                Tanggal = DateOnly.FromDateTime(SekarangWib().DateTime).AddDays(tambahHari),
                JamMulai = TimeOnly.Parse(mulai),
                JamSelesai = TimeOnly.Parse(selesai),
                Metode = metode,
                Lokasi = metode == MetodeKonsultasi.TatapMuka ? "Ruang TI-201" : "https://meet.google.com/test"
            });
            resp.EnsureSuccessStatusCode();
            return (await resp.Content.ReadFromJsonAsync<JadwalKonsultasiDto>())!;
        }

        private async Task<KonsultasiDto> AjukanAsync(int jadwalId, int mahasiswaId = 1, string topik = "Diskusi KRS")
        {
            var resp = await KirimAsync(HttpMethod.Post, "api/konsultasi", mahasiswaId: mahasiswaId, payload: new CreateKonsultasiDto
            {
                JadwalKonsultasiId = jadwalId,
                MahasiswaId = mahasiswaId,
                Topik = topik,
                Deskripsi = "Membahas rencana studi semester depan."
            });
            resp.EnsureSuccessStatusCode();
            return (await resp.Content.ReadFromJsonAsync<KonsultasiDto>())!;
        }

        private async Task<HttpResponseMessage> KirimAsync(
            HttpMethod method, string url, int? dosenId = null, int? mahasiswaId = null, object? payload = null)
        {
            using var req = new HttpRequestMessage(method, url);
            if (dosenId.HasValue) req.Headers.Add("X-Dosen-Id", dosenId.Value.ToString());
            if (mahasiswaId.HasValue) req.Headers.Add("X-Mahasiswa-Id", mahasiswaId.Value.ToString());
            if (payload is not null) req.Content = JsonContent.Create(payload);
            return await _klien.SendAsync(req);
        }

        private static async Task<string> BacaPesan(HttpResponseMessage respons)
        {
            var body = await respons.Content.ReadFromJsonAsync<JsonObject>();
            return body?["message"]?.GetValue<string>() ?? string.Empty;
        }

        [Fact]
        public async Task T13_Create_Valid_Mengembalikan201DiajukanDanMengubahJadwalJadiDipesan()
        {
            var jadwal = await BuatJadwalAsync(dosenId: 1);
            var konsultasi = await AjukanAsync(jadwal.JadwalKonsultasiId, mahasiswaId: 1);

            Assert.Equal(KonsultasiStatus.Diajukan, konsultasi.StatusKonsultasi);
            Assert.Equal("Budi Santoso", konsultasi.NamaMahasiswa);
            Assert.Equal("Dr. Anita Wijaya", konsultasi.NamaDosen);

            var jadwalTerbaru = await _klien.GetFromJsonAsync<JadwalKonsultasiDto>($"api/jadwal-konsultasi/{jadwal.JadwalKonsultasiId}");
            Assert.Equal(JadwalStatus.Dipesan, jadwalTerbaru!.StatusJadwal);
            Assert.True(jadwalTerbaru.AdaRiwayatKonsultasi);

            var daftarMhs = await _klien.GetFromJsonAsync<List<KonsultasiDto>>("api/mahasiswa/1/konsultasi");
            var daftarDsn = await _klien.GetFromJsonAsync<List<KonsultasiDto>>("api/dosen/1/konsultasi");
            Assert.Single(daftarMhs!);
            Assert.Single(daftarDsn!);
        }

        [Fact]
        public async Task T14_Create_DuaMahasiswaPilihJadwalSama_KeduaDitolak409()
        {
            var jadwal = await BuatJadwalAsync(dosenId: 1);
            await AjukanAsync(jadwal.JadwalKonsultasiId, mahasiswaId: 1);

            var kedua = await _klien.PostAsJsonAsync("api/konsultasi", new CreateKonsultasiDto
            {
                JadwalKonsultasiId = jadwal.JadwalKonsultasiId,
                MahasiswaId = 2,
                Topik = "Rebutan slot",
                Deskripsi = "Deskripsi"
            });

            Assert.Equal(HttpStatusCode.Conflict, kedua.StatusCode);
        }

        [Fact]
        public async Task Create_BukanDosenWali_Mengembalikan400_DanHeaderSalah_Mengembalikan403()
        {
            var jadwalDosen2 = await BuatJadwalAsync(dosenId: 2);

            var salahWali = await _klien.PostAsJsonAsync("api/konsultasi", new CreateKonsultasiDto
            {
                JadwalKonsultasiId = jadwalDosen2.JadwalKonsultasiId,
                MahasiswaId = 1, // wali: dosen 1
                Topik = "Salah wali",
                Deskripsi = "Deskripsi"
            });
            Assert.Equal(HttpStatusCode.BadRequest, salahWali.StatusCode);
            Assert.Contains("dosen wali", await BacaPesan(salahWali), StringComparison.OrdinalIgnoreCase);

            var salahHeader = await KirimAsync(HttpMethod.Post, "api/konsultasi", mahasiswaId: 1, payload: new CreateKonsultasiDto
            {
                JadwalKonsultasiId = jadwalDosen2.JadwalKonsultasiId,
                MahasiswaId = 3,
                Topik = "Header beda",
                Deskripsi = "Deskripsi"
            });
            Assert.Equal(HttpStatusCode.Forbidden, salahHeader.StatusCode);
        }

        [Fact]
        public async Task UpdateTopik_SaatDiajukanBerhasil_SetelahDisetujui409()
        {
            var jadwal = await BuatJadwalAsync();
            var k = await AjukanAsync(jadwal.JadwalKonsultasiId);

            var salahMhs = await KirimAsync(HttpMethod.Put, $"api/konsultasi/{k.KonsultasiId}", mahasiswaId: 2,
                payload: new UpdateKonsultasiDto { Topik = "Edit ilegal", Deskripsi = "Desc" });
            Assert.Equal(HttpStatusCode.Forbidden, salahMhs.StatusCode);

            var ok = await KirimAsync(HttpMethod.Put, $"api/konsultasi/{k.KonsultasiId}", mahasiswaId: 1,
                payload: new UpdateKonsultasiDto { Topik = "Topik diperbarui", Deskripsi = "Deskripsi baru" });
            Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
            Assert.Equal("Topik diperbarui", (await ok.Content.ReadFromJsonAsync<KonsultasiDto>())!.Topik);

            await KirimAsync(HttpMethod.Put, $"api/konsultasi/{k.KonsultasiId}/setujui", dosenId: 1);

            var terlambat = await KirimAsync(HttpMethod.Put, $"api/konsultasi/{k.KonsultasiId}", mahasiswaId: 1,
                payload: new UpdateKonsultasiDto { Topik = "Telat", Deskripsi = "Desc" });
            Assert.Equal(HttpStatusCode.Conflict, terlambat.StatusCode);
        }

        [Fact]
        public async Task T15_Dan_T17_AlurSetujuiSelesaikanDanOwnershipDosen()
        {
            var jadwal = await BuatJadwalAsync();
            var k = await AjukanAsync(jadwal.JadwalKonsultasiId);

            Assert.Equal(HttpStatusCode.BadRequest,
                (await KirimAsync(HttpMethod.Put, $"api/konsultasi/{k.KonsultasiId}/setujui")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden,
                (await KirimAsync(HttpMethod.Put, $"api/konsultasi/{k.KonsultasiId}/setujui", dosenId: 2)).StatusCode);

            var disetujui = await KirimAsync(HttpMethod.Put, $"api/konsultasi/{k.KonsultasiId}/setujui", dosenId: 1);
            Assert.Equal(HttpStatusCode.OK, disetujui.StatusCode);
            Assert.Equal(KonsultasiStatus.Disetujui, (await disetujui.Content.ReadFromJsonAsync<KonsultasiDto>())!.StatusKonsultasi);

            var selesai = await KirimAsync(HttpMethod.Put, $"api/konsultasi/{k.KonsultasiId}/selesaikan", dosenId: 1,
                payload: new SelesaikanKonsultasiDto { CatatanDosen = "Lanjut 21 SKS." });
            Assert.Equal(HttpStatusCode.OK, selesai.StatusCode);
            var dto = await selesai.Content.ReadFromJsonAsync<KonsultasiDto>();
            Assert.Equal(KonsultasiStatus.Selesai, dto!.StatusKonsultasi);
            Assert.Equal("Lanjut 21 SKS.", dto.CatatanDosen);

            // Status Selesai bersifat final.
            Assert.Equal(HttpStatusCode.Conflict,
                (await KirimAsync(HttpMethod.Put, $"api/konsultasi/{k.KonsultasiId}/batalkan", mahasiswaId: 1)).StatusCode);
        }

        [Fact]
        public async Task T16_TolakTanpaAlasan400_DenganAlasanBukaKembaliSlotUntukDipesanUlang()
        {
            var jadwal = await BuatJadwalAsync();
            var k = await AjukanAsync(jadwal.JadwalKonsultasiId, mahasiswaId: 1);

            var tanpaAlasan = await KirimAsync(HttpMethod.Put, $"api/konsultasi/{k.KonsultasiId}/tolak", dosenId: 1,
                payload: new TolakKonsultasiDto { AlasanPenolakan = "   " });
            Assert.Equal(HttpStatusCode.BadRequest, tanpaAlasan.StatusCode);

            var ditolak = await KirimAsync(HttpMethod.Put, $"api/konsultasi/{k.KonsultasiId}/tolak", dosenId: 1,
                payload: new TolakKonsultasiDto { AlasanPenolakan = "Bentrok rapat fakultas." });
            Assert.Equal(HttpStatusCode.OK, ditolak.StatusCode);
            Assert.Equal(KonsultasiStatus.Ditolak, (await ditolak.Content.ReadFromJsonAsync<KonsultasiDto>())!.StatusKonsultasi);

            var jadwalLagi = await _klien.GetFromJsonAsync<JadwalKonsultasiDto>($"api/jadwal-konsultasi/{jadwal.JadwalKonsultasiId}");
            Assert.Equal(JadwalStatus.Tersedia, jadwalLagi!.StatusJadwal);

            // Mahasiswa yang sama maupun lain dapat memesan ulang slot yang sudah dibuka kembali.
            var pesanUlang = await AjukanAsync(jadwal.JadwalKonsultasiId, mahasiswaId: 2, topik: "Pesan ulang");
            Assert.Equal(KonsultasiStatus.Diajukan, pesanUlang.StatusKonsultasi);
        }

        [Fact]
        public async Task Batalkan_ValidasiHeaderDanMembukaSlotKembali()
        {
            var jadwal = await BuatJadwalAsync();
            var k = await AjukanAsync(jadwal.JadwalKonsultasiId, mahasiswaId: 1);

            Assert.Equal(HttpStatusCode.BadRequest,
                (await KirimAsync(HttpMethod.Put, $"api/konsultasi/{k.KonsultasiId}/batalkan")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden,
                (await KirimAsync(HttpMethod.Put, $"api/konsultasi/{k.KonsultasiId}/batalkan", mahasiswaId: 2)).StatusCode);

            var batal = await KirimAsync(HttpMethod.Put, $"api/konsultasi/{k.KonsultasiId}/batalkan", mahasiswaId: 1);
            Assert.Equal(HttpStatusCode.OK, batal.StatusCode);
            Assert.Equal(KonsultasiStatus.Dibatalkan, (await batal.Content.ReadFromJsonAsync<KonsultasiDto>())!.StatusKonsultasi);

            var jadwalLagi = await _klien.GetFromJsonAsync<JadwalKonsultasiDto>($"api/jadwal-konsultasi/{jadwal.JadwalKonsultasiId}");
            Assert.Equal(JadwalStatus.Tersedia, jadwalLagi!.StatusJadwal);
        }

        [Fact]
        public async Task Batalkan_DisetujuiSedangBerlangsungAtauSudahBerlalu_Mengembalikan409()
        {
            var nowWib = SekarangWib();
            var hariIni = DateOnly.FromDateTime(nowWib.DateTime);
            // Pastikan jamSekarang WIB berada di dalam [JamMulai, JamSelesai) kapan pun test berjalan.
            var mulaiBerlangsung = nowWib.Hour == 0 && nowWib.Minute < 10
                ? new TimeOnly(0, 0)
                : TimeOnly.FromDateTime(nowWib.AddMinutes(-10).DateTime);
            var selesaiBerlangsung = nowWib.Hour == 23 && nowWib.Minute >= 30
                ? new TimeOnly(23, 59, 59)
                : TimeOnly.FromDateTime(nowWib.AddMinutes(30).DateTime);

            int idBerlangsung, idBerlalu;
            using (var scope = _pabrik.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<SiakadDbContext>();
                var jBerlangsung = new JadwalKonsultasi
                {
                    DosenId = 1,
                    Tanggal = hariIni,
                    JamMulai = mulaiBerlangsung,
                    JamSelesai = selesaiBerlangsung,
                    Metode = MetodeKonsultasi.Online,
                    Lokasi = "https://meet.google.com/berlangsung",
                    StatusJadwal = JadwalStatus.Dipesan
                };
                var jBerlalu = new JadwalKonsultasi
                {
                    DosenId = 1,
                    Tanggal = hariIni.AddDays(-1),
                    JamMulai = new TimeOnly(9, 0),
                    JamSelesai = new TimeOnly(9, 45),
                    Metode = MetodeKonsultasi.TatapMuka,
                    Lokasi = "Ruang TI-201",
                    StatusJadwal = JadwalStatus.Dipesan
                };
                db.JadwalKonsultasi.AddRange(jBerlangsung, jBerlalu);

                var kBerlangsung = new Konsultasi
                {
                    JadwalKonsultasi = jBerlangsung,
                    MahasiswaId = 1,
                    Topik = "Sesi Sedang Jalan",
                    Deskripsi = "Deskripsi",
                    TanggalPengajuan = DateTime.UtcNow.AddDays(-1),
                    StatusKonsultasi = KonsultasiStatus.Disetujui
                };
                var kBerlalu = new Konsultasi
                {
                    JadwalKonsultasi = jBerlalu,
                    MahasiswaId = 2,
                    Topik = "Sesi Sudah Lewat",
                    Deskripsi = "Deskripsi",
                    TanggalPengajuan = DateTime.UtcNow.AddDays(-2),
                    StatusKonsultasi = KonsultasiStatus.Disetujui
                };
                db.Konsultasi.AddRange(kBerlangsung, kBerlalu);
                await db.SaveChangesAsync();

                idBerlangsung = kBerlangsung.KonsultasiId;
                idBerlalu = kBerlalu.KonsultasiId;
            }

            // Baik mahasiswa maupun dosen ditolak 409 saat sesi sedang berlangsung.
            var respMhsBerlangsung = await KirimAsync(HttpMethod.Put, $"api/konsultasi/{idBerlangsung}/batalkan", mahasiswaId: 1);
            Assert.Equal(HttpStatusCode.Conflict, respMhsBerlangsung.StatusCode);
            Assert.Contains("sedang berlangsung", await BacaPesan(respMhsBerlangsung), StringComparison.OrdinalIgnoreCase);

            var respDosenBerlangsung = await KirimAsync(HttpMethod.Put, $"api/konsultasi/{idBerlangsung}/batalkan", dosenId: 1);
            Assert.Equal(HttpStatusCode.Conflict, respDosenBerlangsung.StatusCode);

            // Sesi yang jadwalnya sudah berlalu juga ditolak 409.
            var respBerlalu = await KirimAsync(HttpMethod.Put, $"api/konsultasi/{idBerlalu}/batalkan", mahasiswaId: 2);
            Assert.Equal(HttpStatusCode.Conflict, respBerlalu.StatusCode);
            Assert.Contains("sudah berlalu", await BacaPesan(respBerlalu), StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public async Task Batalkan_DisetujuiBelumDimulai_BerhasilDanMembukaSlotKembali()
        {
            var jadwal = await BuatJadwalAsync(dosenId: 1, tambahHari: 3);
            var k = await AjukanAsync(jadwal.JadwalKonsultasiId, mahasiswaId: 1);
            await KirimAsync(HttpMethod.Put, $"api/konsultasi/{k.KonsultasiId}/setujui", dosenId: 1);

            var batal = await KirimAsync(HttpMethod.Put, $"api/konsultasi/{k.KonsultasiId}/batalkan", dosenId: 1);
            Assert.Equal(HttpStatusCode.OK, batal.StatusCode);
            Assert.Equal(KonsultasiStatus.Dibatalkan, (await batal.Content.ReadFromJsonAsync<KonsultasiDto>())!.StatusKonsultasi);

            var jadwalLagi = await _klien.GetFromJsonAsync<JadwalKonsultasiDto>($"api/jadwal-konsultasi/{jadwal.JadwalKonsultasiId}");
            Assert.Equal(JadwalStatus.Tersedia, jadwalLagi!.StatusJadwal);
        }

        [Fact]
        public async Task T20_CheckIn_ValidasiKetatDanTolakCheckInKedua409()
        {
            var nowWib = SekarangWib();
            var hariIni = DateOnly.FromDateTime(nowWib.DateTime);
            // Geser jam mulai agar nowWib pasti berada di dalam jendela -30..+60 menit kapan pun test dijalankan.
            var mulaiWib = nowWib.Hour == 0 && nowWib.Minute < 15
                ? new TimeOnly(nowWib.Hour, nowWib.Minute)
                : TimeOnly.FromDateTime(nowWib.AddMinutes(-10).DateTime);
            var selesaiWib = mulaiWib.Hour == 23 && mulaiWib.Minute >= 15
                ? new TimeOnly(23, 59)
                : mulaiWib.AddMinutes(45);

            int idTatapMuka, idOnline, idDiajukan;
            using (var scope = _pabrik.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<SiakadDbContext>();
                var j1 = new JadwalKonsultasi { DosenId = 1, Tanggal = hariIni, JamMulai = mulaiWib, JamSelesai = selesaiWib, Metode = MetodeKonsultasi.TatapMuka, Lokasi = "R1", StatusJadwal = JadwalStatus.Dipesan };
                var j2 = new JadwalKonsultasi { DosenId = 1, Tanggal = hariIni, JamMulai = mulaiWib, JamSelesai = selesaiWib, Metode = MetodeKonsultasi.Online, Lokasi = "Meet", StatusJadwal = JadwalStatus.Dipesan };
                var j3 = new JadwalKonsultasi { DosenId = 2, Tanggal = hariIni, JamMulai = mulaiWib, JamSelesai = selesaiWib, Metode = MetodeKonsultasi.TatapMuka, Lokasi = "R2", StatusJadwal = JadwalStatus.Dipesan };
                db.JadwalKonsultasi.AddRange(j1, j2, j3);

                var k1 = new Konsultasi { JadwalKonsultasi = j1, MahasiswaId = 1, Topik = "T1", Deskripsi = "D1", TanggalPengajuan = DateTime.UtcNow.AddDays(-1), StatusKonsultasi = KonsultasiStatus.Disetujui };
                var k2 = new Konsultasi { JadwalKonsultasi = j2, MahasiswaId = 2, Topik = "T2", Deskripsi = "D2", TanggalPengajuan = DateTime.UtcNow.AddDays(-1), StatusKonsultasi = KonsultasiStatus.Disetujui };
                var k3 = new Konsultasi { JadwalKonsultasi = j3, MahasiswaId = 3, Topik = "T3", Deskripsi = "D3", TanggalPengajuan = DateTime.UtcNow.AddDays(-1), StatusKonsultasi = KonsultasiStatus.Diajukan };
                db.Konsultasi.AddRange(k1, k2, k3);
                await db.SaveChangesAsync();

                idTatapMuka = k1.KonsultasiId;
                idOnline = k2.KonsultasiId;
                idDiajukan = k3.KonsultasiId;
            }

            var payloadValid = new CheckInKonsultasiDto
            {
                WaktuCheckIn = DateTimeOffset.UtcNow,
                Latitude = -7.7829,
                Longitude = 110.3671,
                AkurasiLokasi = 15.0
            };

            // Metode Online & status Diajukan ditolak.
            Assert.Equal(HttpStatusCode.BadRequest,
                (await KirimAsync(HttpMethod.Post, $"api/konsultasi/{idOnline}/check-in", mahasiswaId: 2, payload: payloadValid)).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest,
                (await KirimAsync(HttpMethod.Post, $"api/konsultasi/{idDiajukan}/check-in", mahasiswaId: 3, payload: payloadValid)).StatusCode);

            // Koordinat / akurasi / waktu masa depan / beda hari ditolak.
            Assert.Equal(HttpStatusCode.BadRequest,
                (await KirimAsync(HttpMethod.Post, $"api/konsultasi/{idTatapMuka}/check-in", mahasiswaId: 1,
                    payload: new CheckInKonsultasiDto { WaktuCheckIn = DateTimeOffset.UtcNow, Latitude = 95, Longitude = 110, AkurasiLokasi = 10 })).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest,
                (await KirimAsync(HttpMethod.Post, $"api/konsultasi/{idTatapMuka}/check-in", mahasiswaId: 1,
                    payload: new CheckInKonsultasiDto { WaktuCheckIn = DateTimeOffset.UtcNow, Latitude = -7.7, Longitude = 110, AkurasiLokasi = 0 })).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest,
                (await KirimAsync(HttpMethod.Post, $"api/konsultasi/{idTatapMuka}/check-in", mahasiswaId: 1,
                    payload: new CheckInKonsultasiDto { WaktuCheckIn = DateTimeOffset.UtcNow.AddMinutes(15), Latitude = -7.7, Longitude = 110, AkurasiLokasi = 10 })).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest,
                (await KirimAsync(HttpMethod.Post, $"api/konsultasi/{idTatapMuka}/check-in", mahasiswaId: 1,
                    payload: new CheckInKonsultasiDto { WaktuCheckIn = DateTimeOffset.UtcNow.AddDays(-1), Latitude = -7.7, Longitude = 110, AkurasiLokasi = 10 })).StatusCode);

            // Hari sama tetapi di luar jendela -30..+60 menit (jika masih di tanggal hari ini).
            var terlaluAwal = nowWib.AddMinutes(-90);
            if (DateOnly.FromDateTime(terlaluAwal.DateTime) == hariIni)
            {
                var respAwal = await KirimAsync(HttpMethod.Post, $"api/konsultasi/{idTatapMuka}/check-in", mahasiswaId: 1,
                    payload: new CheckInKonsultasiDto { WaktuCheckIn = terlaluAwal, Latitude = -7.7, Longitude = 110, AkurasiLokasi = 10 });
                Assert.Equal(HttpStatusCode.BadRequest, respAwal.StatusCode);
                Assert.Contains("menit sebelum", await BacaPesan(respAwal), StringComparison.OrdinalIgnoreCase);
            }

            // Check-in pertama sukses.
            var pertama = await KirimAsync(HttpMethod.Post, $"api/konsultasi/{idTatapMuka}/check-in", mahasiswaId: 1, payload: payloadValid);
            Assert.Equal(HttpStatusCode.OK, pertama.StatusCode);
            var dto = await pertama.Content.ReadFromJsonAsync<KonsultasiDto>();
            Assert.NotNull(dto!.WaktuCheckIn);
            Assert.Equal(-7.7829, dto.LatitudeCheckIn);

            // T20: check-in kedua ditolak 409, dan pembatalan setelah check-in ditolak 409.
            Assert.Equal(HttpStatusCode.Conflict,
                (await KirimAsync(HttpMethod.Post, $"api/konsultasi/{idTatapMuka}/check-in", mahasiswaId: 1, payload: payloadValid)).StatusCode);
            Assert.Equal(HttpStatusCode.Conflict,
                (await KirimAsync(HttpMethod.Put, $"api/konsultasi/{idTatapMuka}/batalkan", mahasiswaId: 1)).StatusCode);
        }

        [Fact]
        public async Task CheckIn_MenghormatiKonfigurasiNonaktifDiAppSettings()
        {
            var jadwalBesok = await BuatJadwalAsync(dosenId: 1, tambahHari: 3, mulai: "09:00", selesai: "09:45");
            var k = await AjukanAsync(jadwalBesok.JadwalKonsultasiId, mahasiswaId: 1);
            await KirimAsync(HttpMethod.Put, $"api/konsultasi/{k.KonsultasiId}/setujui", dosenId: 1);

            var payload = new CheckInKonsultasiDto
            {
                WaktuCheckIn = DateTimeOffset.UtcNow,
                Latitude = -7.7829,
                Longitude = 110.3671,
                AkurasiLokasi = 12.0
            };

            // Default ketat menolak beda hari.
            Assert.Equal(HttpStatusCode.BadRequest,
                (await KirimAsync(HttpMethod.Post, $"api/konsultasi/{k.KonsultasiId}/check-in", mahasiswaId: 1, payload: payload)).StatusCode);

            using var pabrikLonggar = _pabrik.WithWebHostBuilder(builder =>
            {
                builder.ConfigureAppConfiguration((_, cfg) =>
                {
                    cfg.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["CheckIn:EnforceSameDay"] = "false",
                        ["CheckIn:EnforceTimeWindow"] = "false"
                    });
                });
            });
            using var klienLonggar = pabrikLonggar.CreateClient();
            using var req = new HttpRequestMessage(HttpMethod.Post, $"api/konsultasi/{k.KonsultasiId}/check-in")
            {
                Content = JsonContent.Create(payload)
            };
            req.Headers.Add("X-Mahasiswa-Id", "1");

            var ok = await klienLonggar.SendAsync(req);
            Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        }

        [Fact]
        public async Task MahasiswaController_TolakGantiWaliSaatKonsultasiAktifDanTolakHapusDenganRiwayat()
        {
            var mhsResp = await _klien.PostAsJsonAsync("api/mahasiswa", new CreateMahasiswaDto
            {
                Nim = "72290099",
                NamaMahasiswa = "Mahasiswa Uji Relasi",
                Email = "relasi@student.ac.id",
                Angkatan = 2024,
                DosenId = 1
            });
            var mhs = (await mhsResp.Content.ReadFromJsonAsync<MahasiswaDto>())!;
            var jadwal = await BuatJadwalAsync(dosenId: 1);
            var k = await AjukanAsync(jadwal.JadwalKonsultasiId, mahasiswaId: mhs.MahasiswaId);

            // Ganti wali saat Diajukan ditolak 409.
            var gantiGagal = await _klien.PutAsJsonAsync($"api/mahasiswa/{mhs.MahasiswaId}", new CreateMahasiswaDto
            {
                Nim = mhs.Nim,
                NamaMahasiswa = mhs.NamaMahasiswa,
                Email = mhs.Email,
                Angkatan = mhs.Angkatan,
                DosenId = 2
            });
            Assert.Equal(HttpStatusCode.Conflict, gantiGagal.StatusCode);

            // Setelah dibatalkan, ganti wali diperbolehkan, tetapi hapus tetap ditolak karena ada riwayat.
            await KirimAsync(HttpMethod.Put, $"api/konsultasi/{k.KonsultasiId}/batalkan", mahasiswaId: mhs.MahasiswaId);

            var gantiOk = await _klien.PutAsJsonAsync($"api/mahasiswa/{mhs.MahasiswaId}", new CreateMahasiswaDto
            {
                Nim = mhs.Nim,
                NamaMahasiswa = mhs.NamaMahasiswa,
                Email = mhs.Email,
                Angkatan = mhs.Angkatan,
                DosenId = 2
            });
            Assert.Equal(HttpStatusCode.NoContent, gantiOk.StatusCode);

            var hapusGagal = await _klien.DeleteAsync($"api/mahasiswa/{mhs.MahasiswaId}");
            Assert.Equal(HttpStatusCode.Conflict, hapusGagal.StatusCode);
        }

        [Fact]
        public async Task GetEndpoints_IdTidakAda_Mengembalikan404()
        {
            Assert.Equal(HttpStatusCode.NotFound, (await _klien.GetAsync("api/konsultasi/999")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await _klien.GetAsync("api/mahasiswa/999/konsultasi")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await _klien.GetAsync("api/dosen/999/konsultasi")).StatusCode);
        }
    }
}
