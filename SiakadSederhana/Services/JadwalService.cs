using SiakadSederhana.Models;

namespace SiakadSederhana.Services
{
    public class JadwalService(
        HttpClient http,
        IApiBaseUrlProvider baseUrlProvider,
        NetworkStatusService networkStatus,
        UserSessionService session,
        LocalDatabaseService localDb) : ApiService(http, baseUrlProvider, networkStatus, session)
    {
        private const string Url = "api/jadwal-konsultasi";
        private const string PesanBelumAdaCache = "Data offline belum tersedia. Hubungkan ke server lalu coba lagi.";

        public Task<ApiResult<List<JadwalKonsultasi>>> GetSemuaAsync(string? status = null)
        {
            var endpoint = string.IsNullOrWhiteSpace(status)
                ? Url
                : $"{Url}?status={Uri.EscapeDataString(status.Trim())}";
            return DapatkanAsync<List<JadwalKonsultasi>>(endpoint);
        }

        public Task<ApiResult<JadwalKonsultasi>> GetByIdAsync(int id) =>
            DapatkanAsync<JadwalKonsultasi>($"{Url}/{id}");

        public async Task<ApiResult<List<JadwalKonsultasi>>> GetByDosenAsync(int dosenId, bool gunakanCache = false)
        {
            var hasil = await DapatkanAsync<List<JadwalKonsultasi>>($"api/dosen/{dosenId}/jadwal-konsultasi");
            if (hasil.Berhasil && hasil.Data is not null)
            {
                await localDb.SimpanJadwalDosenAsync(dosenId, hasil.Data);
                Session.CatatSinkronisasi();
                return hasil;
            }

            if (gunakanCache && hasil.IsNetworkError)
            {
                var cache = await localDb.AmbilJadwalDosenAsync(dosenId);
                if (cache.Count > 0)
                    return ApiResult<List<JadwalKonsultasi>>.SuksesCache(cache);

                return ApiResult<List<JadwalKonsultasi>>.Gagal(PesanBelumAdaCache, isNetworkError: true);
            }

            return hasil;
        }

        public async Task<ApiResult<List<JadwalKonsultasi>>> GetTersediaByDosenAsync(int dosenId, bool gunakanCache = false)
        {
            var hasil = await DapatkanAsync<List<JadwalKonsultasi>>($"api/dosen/{dosenId}/jadwal-konsultasi/tersedia");
            if (hasil.Berhasil && hasil.Data is not null)
            {
                await localDb.SimpanJadwalTersediaDosenAsync(dosenId, hasil.Data);
                Session.CatatSinkronisasi();
                return hasil;
            }

            if (gunakanCache && hasil.IsNetworkError)
            {
                var cache = await localDb.AmbilJadwalTersediaDosenAsync(dosenId);
                if (cache.Count > 0)
                    return ApiResult<List<JadwalKonsultasi>>.SuksesCache(cache);

                return ApiResult<List<JadwalKonsultasi>>.Gagal(PesanBelumAdaCache, isNetworkError: true);
            }

            return hasil;
        }

        public Task<ApiResult<JadwalKonsultasi>> TambahAsync(CreateJadwalRequest dto) =>
            KirimDanBacaAsync<JadwalKonsultasi>(HttpMethod.Post, Url, dto);

        public Task<ApiResult<JadwalKonsultasi>> UbahAsync(int id, UpdateJadwalRequest dto) =>
            KirimDanBacaAsync<JadwalKonsultasi>(HttpMethod.Put, $"{Url}/{id}", dto);

        public Task<ApiResult> HapusAsync(int id) =>
            KirimAsync(HttpMethod.Delete, $"{Url}/{id}");
    }
}
