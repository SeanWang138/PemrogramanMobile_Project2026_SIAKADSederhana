using SiakadSederhana.Models;

namespace SiakadSederhana.Services
{
    public class DosenService(
        HttpClient http,
        IApiBaseUrlProvider baseUrlProvider,
        NetworkStatusService networkStatus,
        UserSessionService session,
        LocalDatabaseService localDb) : ApiService(http, baseUrlProvider, networkStatus, session)
    {
        private const string Url = "api/dosen";

        public async Task<ApiResult<List<Dosen>>> GetSemuaAsync(bool gunakanCache = false)
        {
            var hasil = await DapatkanAsync<List<Dosen>>(Url);
            if (hasil.Berhasil && hasil.Data is not null)
            {
                await localDb.SimpanDosenAsync(hasil.Data);
                return hasil;
            }

            if (gunakanCache && hasil.IsNetworkError)
            {
                var cache = await localDb.AmbilSemuaDosenAsync();
                if (cache.Count > 0)
                    return ApiResult<List<Dosen>>.SuksesCache(cache);

                return ApiResult<List<Dosen>>.Gagal(
                    "Data offline belum tersedia. Hubungkan ke server lalu coba lagi.", isNetworkError: true);
            }

            return hasil;
        }

        public async Task<ApiResult<Dosen>> GetByIdAsync(int id, bool gunakanCache = false)
        {
            var hasil = await DapatkanAsync<Dosen>($"{Url}/{id}");
            if (hasil.Berhasil && hasil.Data is not null)
            {
                await localDb.SimpanSatuDosenAsync(hasil.Data);
                return hasil;
            }

            if (gunakanCache && hasil.IsNetworkError)
            {
                var cache = await localDb.AmbilDosenByIdAsync(id);
                if (cache is not null)
                    return ApiResult<Dosen>.SuksesCache(cache);

                return ApiResult<Dosen>.Gagal(
                    "Data offline belum tersedia. Hubungkan ke server lalu coba lagi.", isNetworkError: true);
            }

            return hasil;
        }

        public Task<ApiResult> TambahAsync(CreateDosenDto dto) =>
            KirimAsync(HttpMethod.Post, Url, dto);

        public Task<ApiResult> UbahAsync(int id, CreateDosenDto dto) =>
            KirimAsync(HttpMethod.Put, $"{Url}/{id}", dto);

        public Task<ApiResult> HapusAsync(int id) =>
            KirimAsync(HttpMethod.Delete, $"{Url}/{id}");
    }
}
