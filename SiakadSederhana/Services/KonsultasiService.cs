using SiakadSederhana.Models;

namespace SiakadSederhana.Services
{
    public class KonsultasiService(
        HttpClient http,
        IApiBaseUrlProvider baseUrlProvider,
        NetworkStatusService networkStatus,
        UserSessionService session,
        LocalDatabaseService localDb) : ApiService(http, baseUrlProvider, networkStatus, session)
    {
        private const string Url = "api/konsultasi";
        private const string PesanBelumAdaCache = "Data offline belum tersedia. Hubungkan ke server lalu coba lagi.";

        public async Task<ApiResult<Konsultasi>> GetByIdAsync(int id, bool gunakanCache = false)
        {
            var hasil = await DapatkanAsync<Konsultasi>($"{Url}/{id}");
            if (hasil.Berhasil && hasil.Data is not null)
            {
                await localDb.SimpanSatuKonsultasiAsync(hasil.Data);
                return hasil;
            }

            if (gunakanCache && hasil.IsNetworkError)
            {
                var cache = await localDb.AmbilKonsultasiByIdAsync(id);
                if (cache is not null)
                    return ApiResult<Konsultasi>.SuksesCache(cache);

                return ApiResult<Konsultasi>.Gagal(PesanBelumAdaCache, isNetworkError: true);
            }

            return hasil;
        }

        public async Task<ApiResult<List<Konsultasi>>> GetByMahasiswaAsync(int mahasiswaId, bool gunakanCache = false)
        {
            var hasil = await DapatkanAsync<List<Konsultasi>>($"api/mahasiswa/{mahasiswaId}/konsultasi");
            if (hasil.Berhasil && hasil.Data is not null)
            {
                await localDb.SimpanKonsultasiMahasiswaAsync(mahasiswaId, hasil.Data);
                Session.CatatSinkronisasi();
                return hasil;
            }

            if (gunakanCache && hasil.IsNetworkError)
            {
                var cache = await localDb.AmbilKonsultasiMahasiswaAsync(mahasiswaId);
                if (cache.Count > 0)
                    return ApiResult<List<Konsultasi>>.SuksesCache(cache);

                return ApiResult<List<Konsultasi>>.Gagal(PesanBelumAdaCache, isNetworkError: true);
            }

            return hasil;
        }

        public async Task<ApiResult<List<Konsultasi>>> GetByDosenAsync(int dosenId, bool gunakanCache = false)
        {
            var hasil = await DapatkanAsync<List<Konsultasi>>($"api/dosen/{dosenId}/konsultasi");
            if (hasil.Berhasil && hasil.Data is not null)
            {
                await localDb.SimpanKonsultasiDosenAsync(dosenId, hasil.Data);
                Session.CatatSinkronisasi();
                return hasil;
            }

            if (gunakanCache && hasil.IsNetworkError)
            {
                var cache = await localDb.AmbilKonsultasiDosenAsync(dosenId);
                if (cache.Count > 0)
                    return ApiResult<List<Konsultasi>>.SuksesCache(cache);

                return ApiResult<List<Konsultasi>>.Gagal(PesanBelumAdaCache, isNetworkError: true);
            }

            return hasil;
        }

        public async Task<ApiResult<Konsultasi>> AjukanAsync(CreateKonsultasiRequest dto)
        {
            var hasil = await KirimDanBacaAsync<Konsultasi>(HttpMethod.Post, Url, dto);
            if (hasil.Berhasil && hasil.Data is not null)
                await localDb.SimpanSatuKonsultasiAsync(hasil.Data);
            return hasil;
        }

        public async Task<ApiResult<Konsultasi>> UbahTopikAsync(int id, UpdateTopikFormModel dto)
        {
            var hasil = await KirimDanBacaAsync<Konsultasi>(HttpMethod.Put, $"{Url}/{id}", dto);
            if (hasil.Berhasil && hasil.Data is not null)
                await localDb.SimpanSatuKonsultasiAsync(hasil.Data);
            return hasil;
        }

        public async Task<ApiResult<Konsultasi>> SetujuiAsync(int id)
        {
            var hasil = await KirimDanBacaAsync<Konsultasi>(HttpMethod.Put, $"{Url}/{id}/setujui");
            if (hasil.Berhasil && hasil.Data is not null)
                await localDb.SimpanSatuKonsultasiAsync(hasil.Data);
            return hasil;
        }

        public async Task<ApiResult<Konsultasi>> TolakAsync(int id, string alasanPenolakan)
        {
            var hasil = await KirimDanBacaAsync<Konsultasi>(HttpMethod.Put, $"{Url}/{id}/tolak", new { alasanPenolakan });
            if (hasil.Berhasil && hasil.Data is not null)
                await localDb.SimpanSatuKonsultasiAsync(hasil.Data);
            return hasil;
        }

        public async Task<ApiResult<Konsultasi>> SelesaikanAsync(int id, string? catatanDosen)
        {
            var hasil = await KirimDanBacaAsync<Konsultasi>(HttpMethod.Put, $"{Url}/{id}/selesaikan", new { catatanDosen });
            if (hasil.Berhasil && hasil.Data is not null)
                await localDb.SimpanSatuKonsultasiAsync(hasil.Data);
            return hasil;
        }

        public async Task<ApiResult<Konsultasi>> BatalkanAsync(int id)
        {
            var hasil = await KirimDanBacaAsync<Konsultasi>(HttpMethod.Put, $"{Url}/{id}/batalkan");
            if (hasil.Berhasil && hasil.Data is not null)
                await localDb.SimpanSatuKonsultasiAsync(hasil.Data);
            return hasil;
        }

        public async Task<ApiResult<Konsultasi>> CheckInAsync(int id, CheckInKonsultasiRequest dto)
        {
            var hasil = await KirimDanBacaAsync<Konsultasi>(HttpMethod.Post, $"{Url}/{id}/check-in", dto);
            if (hasil.Berhasil && hasil.Data is not null)
                await localDb.SimpanSatuKonsultasiAsync(hasil.Data);
            return hasil;
        }
    }
}
