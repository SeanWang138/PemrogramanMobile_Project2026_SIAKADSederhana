using SiakadSederhana.Models;

namespace SiakadSederhana.Services
{
    public class MahasiswaService(
        HttpClient http,
        IApiBaseUrlProvider baseUrlProvider,
        NetworkStatusService networkStatus,
        UserSessionService session,
        LocalDatabaseService localDb) : ApiService(http, baseUrlProvider, networkStatus, session)
    {
        private const string Url = "api/mahasiswa";

        public async Task<ApiResult<List<Mahasiswa>>> GetSemuaAsync(bool gunakanCache = false)
        {
            var hasil = await DapatkanAsync<List<Mahasiswa>>(Url);
            if (hasil.Berhasil && hasil.Data is not null)
            {
                await localDb.SimpanMahasiswaAsync(hasil.Data);
                return hasil;
            }

            if (gunakanCache && hasil.IsNetworkError)
            {
                var cache = await localDb.AmbilSemuaMahasiswaAsync();
                if (cache.Count > 0)
                    return ApiResult<List<Mahasiswa>>.SuksesCache(cache);

                return ApiResult<List<Mahasiswa>>.Gagal(
                    "Data offline belum tersedia. Hubungkan ke server lalu coba lagi.", isNetworkError: true);
            }

            return hasil;
        }

        public async Task<ApiResult<Mahasiswa>> GetByIdAsync(int id, bool gunakanCache = false)
        {
            var hasil = await DapatkanAsync<Mahasiswa>($"{Url}/{id}");
            if (hasil.Berhasil && hasil.Data is not null)
            {
                await localDb.SimpanSatuMahasiswaAsync(hasil.Data);
                return hasil;
            }

            if (gunakanCache && hasil.IsNetworkError)
            {
                var cache = await localDb.AmbilMahasiswaByIdAsync(id);
                if (cache is not null)
                    return ApiResult<Mahasiswa>.SuksesCache(cache);

                return ApiResult<Mahasiswa>.Gagal(
                    "Data offline belum tersedia. Hubungkan ke server lalu coba lagi.", isNetworkError: true);
            }

            return hasil;
        }

        public Task<ApiResult> TambahAsync(CreateMahasiswaDto dto) =>
            KirimAsync(HttpMethod.Post, Url, dto);

        public Task<ApiResult> UbahAsync(int id, CreateMahasiswaDto dto) =>
            KirimAsync(HttpMethod.Put, $"{Url}/{id}", dto);

        public Task<ApiResult> HapusAsync(int id) =>
            KirimAsync(HttpMethod.Delete, $"{Url}/{id}");
    }
}
