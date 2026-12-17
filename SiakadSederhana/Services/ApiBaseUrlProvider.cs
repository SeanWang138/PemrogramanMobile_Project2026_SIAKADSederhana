namespace SiakadSederhana.Services
{
    public interface IApiBaseUrlProvider
    {
        event Action? BaseUrlChanged;
        Uri GetDefaultBaseUri();
        Uri GetBaseUri();
        string? GetOverrideUrl();
        bool HasOverride { get; }
        bool TryNormalizeUrl(string? rawUrl, out Uri? uri, out string? errorMessage);
        bool TrySetOverrideUrl(string? rawUrl, out string? errorMessage);
        void ResetOverrideUrl();
        Uri BuildUri(string relativePath);
    }

    public sealed class ApiBaseUrlProvider : IApiBaseUrlProvider
    {
        public const int DefaultPort = 5103;
        public const string OverridePreferenceKey = "ApiBaseUrlOverride";

        public event Action? BaseUrlChanged;

        public bool HasOverride => !string.IsNullOrWhiteSpace(GetOverrideUrl());

        public Uri GetDefaultBaseUri()
        {
#if ANDROID
            // 127.0.0.1 (bukan localhost) dipakai di HP fisik agar bebas ambigu IPv6 ::1 pada adb reverse.
            var url = DeviceInfo.DeviceType == DeviceType.Virtual
                ? $"http://10.0.2.2:{DefaultPort}/"
                : $"http://127.0.0.1:{DefaultPort}/";
#else
            var url = $"http://localhost:{DefaultPort}/";
#endif
            return new Uri(url, UriKind.Absolute);
        }

        public string? GetOverrideUrl()
        {
            var nilai = Preferences.Default.Get(OverridePreferenceKey, string.Empty);
            return string.IsNullOrWhiteSpace(nilai) ? null : nilai.Trim();
        }

        public Uri GetBaseUri()
        {
            var raw = GetOverrideUrl();
            if (!string.IsNullOrWhiteSpace(raw) && TryNormalizeUrl(raw, out var uri, out _) && uri is not null)
                return uri;

            return GetDefaultBaseUri();
        }

        public bool TryNormalizeUrl(string? rawUrl, out Uri? uri, out string? errorMessage)
        {
            uri = null;
            errorMessage = null;

            if (string.IsNullOrWhiteSpace(rawUrl))
            {
                errorMessage = "URL server API tidak boleh kosong.";
                return false;
            }

            var trimmed = rawUrl.Trim();
            if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var rawParsed) ||
                (rawParsed.Scheme != Uri.UriSchemeHttp && rawParsed.Scheme != Uri.UriSchemeHttps))
            {
                errorMessage = "URL harus valid dan diawali http:// atau https://.";
                return false;
            }

            if (!string.IsNullOrEmpty(rawParsed.UserInfo))
            {
                errorMessage = "URL server API tidak boleh menyertakan username atau password.";
                return false;
            }

            if (!string.IsNullOrEmpty(rawParsed.Query) || !string.IsNullOrEmpty(rawParsed.Fragment))
            {
                errorMessage = "URL server API tidak boleh menyertakan query string (?) atau fragment (#).";
                return false;
            }

            if (string.IsNullOrWhiteSpace(rawParsed.Host))
            {
                errorMessage = "Host server API tidak valid.";
                return false;
            }

            var bersih = trimmed.TrimEnd('/') + "/";
            uri = new Uri(bersih, UriKind.Absolute);
            return true;
        }

        public bool TrySetOverrideUrl(string? rawUrl, out string? errorMessage)
        {
            if (string.IsNullOrWhiteSpace(rawUrl))
            {
                ResetOverrideUrl();
                errorMessage = null;
                return true;
            }

            if (!TryNormalizeUrl(rawUrl, out var uri, out errorMessage) || uri is null)
                return false;

            Preferences.Default.Set(OverridePreferenceKey, uri.ToString());
            BaseUrlChanged?.Invoke();
            return true;
        }

        public void ResetOverrideUrl()
        {
            if (!Preferences.Default.ContainsKey(OverridePreferenceKey))
                return;

            Preferences.Default.Remove(OverridePreferenceKey);
            BaseUrlChanged?.Invoke();
        }

        public Uri BuildUri(string relativePath) =>
            new(GetBaseUri(), relativePath.TrimStart('/'));
    }
}
