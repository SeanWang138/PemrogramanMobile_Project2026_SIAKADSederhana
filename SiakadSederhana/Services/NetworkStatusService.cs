using System.Text.Json;

namespace SiakadSederhana.Services
{
    public sealed class NetworkStatusService : IDisposable
    {
        private readonly HttpClient _http;
        private readonly IApiBaseUrlProvider _baseUrlProvider;

        public event Action? StatusBerubah;

        public bool IsDeviceConnected { get; private set; }
        public bool IsApiReachable { get; private set; } = true;
        public bool IsChecking { get; private set; }
        public string? LastError { get; private set; }
        public DateTime? LastCheckedAtUtc { get; private set; }

        public bool IsOnline => IsDeviceConnected && IsApiReachable;

        public NetworkStatusService(HttpClient http, IApiBaseUrlProvider baseUrlProvider)
        {
            _http = http;
            _baseUrlProvider = baseUrlProvider;

            IsDeviceConnected = ApakahTerhubung(Connectivity.Current.NetworkAccess);
            Connectivity.Current.ConnectivityChanged += OnConnectivityChanged;
            _baseUrlProvider.BaseUrlChanged += OnBaseUrlChanged;
        }

        public void LaporkanHasilJaringan(bool isNetworkError, string? pesan = null)
        {
            var deviceNow = ApakahTerhubung(Connectivity.Current.NetworkAccess);
            var apiNow = !isNetworkError;
            var errorNow = isNetworkError ? pesan : null;

            var berubah = IsDeviceConnected != deviceNow ||
                          IsApiReachable != apiNow ||
                          !string.Equals(LastError, errorNow, StringComparison.Ordinal);

            IsDeviceConnected = deviceNow;
            IsApiReachable = apiNow;
            LastError = errorNow;
            LastCheckedAtUtc = DateTime.UtcNow;

            if (berubah)
                StatusBerubah?.Invoke();
        }

        public async Task<ApiResult<string>> CekKoneksiAsync(Uri? overrideBaseUri = null)
        {
            var cekAktif = overrideBaseUri is null;
            var targetBase = overrideBaseUri ?? _baseUrlProvider.GetBaseUri();
            var targetUri = new Uri(targetBase, "api/health");

            if (cekAktif)
            {
                IsChecking = true;
                StatusBerubah?.Invoke();
            }

            try
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                using var request = new HttpRequestMessage(HttpMethod.Get, targetUri);
                using var response = await _http.SendAsync(request, cts.Token);

                if (!response.IsSuccessStatusCode)
                {
                    var pesan = $"Server merespons HTTP {(int)response.StatusCode} pada {targetBase}.";
                    if (cekAktif) LaporkanHasilJaringan(true, pesan);
                    return ApiResult<string>.Gagal(pesan, (int)response.StatusCode, isNetworkError: false);
                }

                var info = $"Terhubung ke {targetBase.ToString().TrimEnd('/')}";
                try
                {
                    var body = await response.Content.ReadAsStringAsync(cts.Token);
                    using var doc = JsonDocument.Parse(body);
                    if (doc.RootElement.ValueKind == JsonValueKind.Object &&
                        doc.RootElement.TryGetProperty("timeZone", out var tz) &&
                        tz.ValueKind == JsonValueKind.String &&
                        !string.IsNullOrWhiteSpace(tz.GetString()))
                    {
                        info += $" ({tz.GetString()})";
                    }
                }
                catch (JsonException)
                {
                    // Respons 200 tetap valid walau tanpa field timeZone.
                }

                if (cekAktif) LaporkanHasilJaringan(false);
                return ApiResult<string>.SuksesData(info, info);
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
            {
                var alasan = ex is TaskCanceledException ? "timeout" : ex.Message;
                var pesan = $"Tidak dapat terhubung ke {targetBase.ToString().TrimEnd('/')} ({alasan}).";
                if (cekAktif) LaporkanHasilJaringan(true, pesan);
                return ApiResult<string>.Gagal(pesan, isNetworkError: true);
            }
            finally
            {
                if (cekAktif)
                {
                    IsChecking = false;
                    StatusBerubah?.Invoke();
                }
            }
        }

        private void OnConnectivityChanged(object? sender, ConnectivityChangedEventArgs e)
        {
            var deviceNow = ApakahTerhubung(e.NetworkAccess);
            if (IsDeviceConnected == deviceNow)
                return;

            IsDeviceConnected = deviceNow;
            if (deviceNow)
            {
                IsApiReachable = true;
                LastError = null;
            }
            else
            {
                LastError = "Perangkat sedang tidak terhubung ke jaringan.";
            }

            StatusBerubah?.Invoke();
        }

        private void OnBaseUrlChanged()
        {
            IsApiReachable = true;
            LastError = null;
            StatusBerubah?.Invoke();
        }

        private static bool ApakahTerhubung(NetworkAccess access) =>
            access is NetworkAccess.Internet or NetworkAccess.Local or NetworkAccess.ConstrainedInternet;

        public void Dispose()
        {
            Connectivity.Current.ConnectivityChanged -= OnConnectivityChanged;
            _baseUrlProvider.BaseUrlChanged -= OnBaseUrlChanged;
        }
    }
}
