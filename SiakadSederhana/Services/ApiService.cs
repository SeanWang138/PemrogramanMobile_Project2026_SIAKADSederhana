using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text.Json;
using SiakadSederhana.Models;

namespace SiakadSederhana.Services
{
    public abstract class ApiService(
        HttpClient http,
        IApiBaseUrlProvider baseUrlProvider,
        NetworkStatusService networkStatus,
        UserSessionService session)
    {
        private static readonly TimeSpan TimeoutGetOnline = TimeSpan.FromSeconds(8);
        private static readonly TimeSpan TimeoutGetOfflineProbe = TimeSpan.FromSeconds(3);
        private static readonly TimeSpan TimeoutMutasiOnline = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan TimeoutMutasiOfflineProbe = TimeSpan.FromSeconds(5);

        protected readonly HttpClient Http = http;
        protected readonly IApiBaseUrlProvider BaseUrlProvider = baseUrlProvider;
        protected readonly NetworkStatusService NetworkStatus = networkStatus;
        protected readonly UserSessionService Session = session;

        protected async Task<ApiResult<T>> DapatkanAsync<T>(string url, CancellationToken ct = default)
        {
            using var timeoutCts = BuatTimeoutCts(isMutasi: false, ct);
            try
            {
                using var request = BuatRequest(HttpMethod.Get, url);
                using var response = await Http.SendAsync(request, timeoutCts.Token);
                NetworkStatus.LaporkanHasilJaringan(false);

                if (!response.IsSuccessStatusCode)
                    return await HasilGagalAsync<T>(response, timeoutCts.Token);

                var data = await response.Content.ReadFromJsonAsync<T>(cancellationToken: timeoutCts.Token);
                if (data is null)
                    return ApiResult<T>.Gagal("API tidak mengembalikan data.");

                return ApiResult<T>.SuksesData(data);
            }
            catch (Exception ex) when (AdalahErrorJaringan(ex, ct))
            {
                var pesan = PesanKoneksi(ex);
                NetworkStatus.LaporkanHasilJaringan(true, pesan);
                return ApiResult<T>.Gagal(pesan, isNetworkError: true);
            }
            catch (JsonException)
            {
                return ApiResult<T>.Gagal("Respons API tidak dapat dibaca.");
            }
        }

        protected async Task<ApiResult> KirimAsync(
            HttpMethod method, string url, object? body = null, CancellationToken ct = default)
        {
            using var timeoutCts = BuatTimeoutCts(isMutasi: true, ct);
            try
            {
                using var request = BuatRequest(method, url, body);
                using var response = await Http.SendAsync(request, timeoutCts.Token);
                NetworkStatus.LaporkanHasilJaringan(false);

                if (!response.IsSuccessStatusCode)
                    return await HasilGagalAsync(response, timeoutCts.Token);

                return ApiResult.Sukses();
            }
            catch (Exception ex) when (AdalahErrorJaringan(ex, ct))
            {
                var pesan = PesanKoneksi(ex);
                NetworkStatus.LaporkanHasilJaringan(true, pesan);
                return ApiResult.Gagal(pesan, isNetworkError: true);
            }
        }

        protected async Task<ApiResult<T>> KirimDanBacaAsync<T>(
            HttpMethod method, string url, object? body = null, CancellationToken ct = default)
        {
            using var timeoutCts = BuatTimeoutCts(isMutasi: true, ct);
            try
            {
                using var request = BuatRequest(method, url, body);
                using var response = await Http.SendAsync(request, timeoutCts.Token);
                NetworkStatus.LaporkanHasilJaringan(false);

                if (!response.IsSuccessStatusCode)
                    return await HasilGagalAsync<T>(response, timeoutCts.Token);

                var data = await response.Content.ReadFromJsonAsync<T>(cancellationToken: timeoutCts.Token);
                if (data is null)
                    return ApiResult<T>.Gagal("API tidak mengembalikan data balasan.");

                return ApiResult<T>.SuksesData(data);
            }
            catch (Exception ex) when (AdalahErrorJaringan(ex, ct))
            {
                var pesan = PesanKoneksi(ex);
                NetworkStatus.LaporkanHasilJaringan(true, pesan);
                return ApiResult<T>.Gagal(pesan, isNetworkError: true);
            }
            catch (JsonException)
            {
                return ApiResult<T>.Gagal("Respons API tidak dapat dibaca.");
            }
        }

        private CancellationTokenSource BuatTimeoutCts(bool isMutasi, CancellationToken callerCt)
        {
            var cts = CancellationTokenSource.CreateLinkedTokenSource(callerCt);
            var durasi = isMutasi
                ? (NetworkStatus.IsOnline ? TimeoutMutasiOnline : TimeoutMutasiOfflineProbe)
                : (NetworkStatus.IsOnline ? TimeoutGetOnline : TimeoutGetOfflineProbe);
            cts.CancelAfter(durasi);
            return cts;
        }

        protected HttpRequestMessage BuatRequest(HttpMethod method, string relativeUrl, object? body = null)
        {
            // Bangun Uri penuh per request agar perubahan override URL langsung berlaku tanpa restart.
            var request = new HttpRequestMessage(method, BaseUrlProvider.BuildUri(relativeUrl));

            if (Session.ActiveUserType == PeranPengguna.Dosen && Session.ActiveDosenId > 0)
                request.Headers.TryAddWithoutValidation("X-Dosen-Id", Session.ActiveDosenId.ToString());
            else if (Session.ActiveUserType == PeranPengguna.Mahasiswa && Session.ActiveMahasiswaId > 0)
                request.Headers.TryAddWithoutValidation("X-Mahasiswa-Id", Session.ActiveMahasiswaId.ToString());

            if (body is not null)
                request.Content = JsonContent.Create(body);

            return request;
        }

        // Menangkap seluruh exception transport lintas platform — termasuk Java.IO.IOException
        // / EOFException dari AndroidMessageHandler saat koneksi adb reverse terputus.
        internal static bool AdalahErrorJaringan(Exception ex, CancellationToken callerCt)
        {
            var antrean = new Queue<Exception>();
            antrean.Enqueue(ex);

            while (antrean.Count > 0)
            {
                var cur = antrean.Dequeue();

                if (cur is HttpRequestException or IOException or SocketException)
                    return true;

                if (cur is OperationCanceledException && !callerCt.IsCancellationRequested)
                    return true;

#if ANDROID
                if (cur is Java.IO.IOException)
                    return true;
#endif

                if (cur is AggregateException agg)
                {
                    foreach (var inner in agg.InnerExceptions)
                        antrean.Enqueue(inner);
                }
                else if (cur.InnerException is not null)
                {
                    antrean.Enqueue(cur.InnerException);
                }
            }

            return false;
        }

        private static bool AdalahTimeout(Exception ex)
        {
            for (var cur = ex; cur is not null; cur = cur.InnerException)
            {
                if (cur is OperationCanceledException)
                    return true;
#if ANDROID
                if (cur is Java.Net.SocketTimeoutException)
                    return true;
#endif
            }
            return false;
        }

        private static async Task<ApiResult<T>> HasilGagalAsync<T>(HttpResponseMessage response, CancellationToken ct) =>
            ApiResult<T>.Gagal(await BacaPesanErrorAsync(response, ct), (int)response.StatusCode);

        private static async Task<ApiResult> HasilGagalAsync(HttpResponseMessage response, CancellationToken ct) =>
            ApiResult.Gagal(await BacaPesanErrorAsync(response, ct), (int)response.StatusCode);

        private string PesanKoneksi(Exception ex)
        {
            var alasan = RingkasAlasanJaringan(ex);
            var alamat = BaseUrlProvider.GetBaseUri().ToString().TrimEnd('/');
            return $"Tidak dapat terhubung ke API di {alamat} ({alasan}). Pastikan layanan API sedang berjalan.";
        }

        internal static string RingkasAlasanJaringan(Exception ex)
        {
            if (AdalahTimeout(ex))
                return "melebihi batas waktu (timeout)";

            var mentah = $"{ex.Message} {ex.InnerException?.Message}";
            if (mentah.Contains("unexpected end of stream", StringComparison.OrdinalIgnoreCase) ||
                mentah.Contains("ECONNREFUSED", StringComparison.OrdinalIgnoreCase) ||
                mentah.Contains("Connection refused", StringComparison.OrdinalIgnoreCase) ||
                mentah.Contains("Failed to connect", StringComparison.OrdinalIgnoreCase))
            {
                return "server belum aktif atau koneksi terputus";
            }

            if (mentah.Contains("Unable to resolve host", StringComparison.OrdinalIgnoreCase) ||
                mentah.Contains("No such host", StringComparison.OrdinalIgnoreCase))
            {
                return "alamat server tidak ditemukan";
            }

            if (string.IsNullOrWhiteSpace(ex.Message))
                return "gangguan jaringan";

            if (ex.InnerException is not null &&
                !string.IsNullOrWhiteSpace(ex.InnerException.Message) &&
                !string.Equals(ex.Message.Trim(), ex.InnerException.Message.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return $"{ex.Message} - {ex.InnerException.Message}";
            }

            return ex.Message;
        }

        private static async Task<string> BacaPesanErrorAsync(HttpResponseMessage response, CancellationToken ct)
        {
            var kode = (int)response.StatusCode;

            try
            {
                var body = await response.Content.ReadAsStringAsync(ct);
                if (!string.IsNullOrWhiteSpace(body))
                {
                    using var doc = JsonDocument.Parse(body);
                    var root = doc.RootElement;

                    if (root.ValueKind == JsonValueKind.Object &&
                        root.TryGetProperty("message", out var pesan) &&
                        pesan.ValueKind == JsonValueKind.String &&
                        !string.IsNullOrWhiteSpace(pesan.GetString()))
                    {
                        return pesan.GetString()!;
                    }

                    if (root.ValueKind == JsonValueKind.Object &&
                        root.TryGetProperty("errors", out var errors) &&
                        errors.ValueKind == JsonValueKind.Object)
                    {
                        var daftar = new List<string>();
                        foreach (var field in errors.EnumerateObject())
                        {
                            if (field.Value.ValueKind != JsonValueKind.Array)
                                continue;

                            var detail = string.Join("; ", field.Value.EnumerateArray()
                                .Where(p => p.ValueKind == JsonValueKind.String)
                                .Select(p => p.GetString())
                                .Where(s => !string.IsNullOrWhiteSpace(s)));
                            if (!string.IsNullOrWhiteSpace(detail))
                                daftar.Add($"{field.Name}: {detail}");
                        }
                        if (daftar.Count > 0)
                            return string.Join(" | ", daftar);
                    }
                }
            }
            catch (JsonException)
            {
                // Body bukan JSON valid -> gunakan pesan default.
            }

            return kode switch
            {
                400 => "Data yang dikirim tidak valid.",
                403 => "Anda tidak memiliki izin untuk melakukan aksi ini.",
                404 => "Data tidak ditemukan.",
                409 => "Terjadi konflik data.",
                >= 500 => "Server mengalami gangguan. Coba lagi nanti.",
                _ => $"Permintaan gagal (HTTP {kode})."
            };
        }
    }
}
