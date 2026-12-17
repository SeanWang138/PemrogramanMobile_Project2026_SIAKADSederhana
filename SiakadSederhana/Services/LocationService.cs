namespace SiakadSederhana.Services
{
    public enum LocationErrorKind
    {
        None,
        PermissionDenied,
        PermissionDeniedPermanently,
        ServiceDisabled,
        NotSupported,
        Timeout,
        Unavailable,
        Unknown
    }

    public sealed class LocationResult
    {
        public bool Berhasil { get; init; }
        public double? Latitude { get; init; }
        public double? Longitude { get; init; }
        public double? AkurasiMeter { get; init; }
        public DateTimeOffset? WaktuDiambil { get; init; }
        public LocationErrorKind ErrorKind { get; init; }
        public string? Pesan { get; init; }
        public bool TampilkanTombolPengaturan { get; init; }
        public bool PerluPenjelasanIzin { get; init; }

        public static LocationResult Sukses(double lat, double lng, double? akurasi, DateTimeOffset waktu) => new()
        {
            Berhasil = true,
            Latitude = lat,
            Longitude = lng,
            AkurasiMeter = akurasi,
            WaktuDiambil = waktu,
            ErrorKind = LocationErrorKind.None
        };

        public static LocationResult Gagal(
            LocationErrorKind kind,
            string pesan,
            bool tampilkanPengaturan = false,
            bool perluPenjelasan = false) => new()
        {
            Berhasil = false,
            ErrorKind = kind,
            Pesan = pesan,
            TampilkanTombolPengaturan = tampilkanPengaturan,
            PerluPenjelasanIzin = perluPenjelasan
        };
    }

    public sealed class LocationService
    {
        private static readonly TimeSpan TimeoutGps = TimeSpan.FromSeconds(15);

        public Task<bool> PerluTampilkanAlasanIzinAsync()
        {
            return MainThread.InvokeOnMainThreadAsync(async () =>
            {
                try
                {
                    var status = await Permissions.CheckStatusAsync<Permissions.LocationWhenInUse>();
                    return status != PermissionStatus.Granted &&
                           Permissions.ShouldShowRationale<Permissions.LocationWhenInUse>();
                }
                catch
                {
                    return false;
                }
            });
        }

        public Task<LocationResult> AmbilLokasiSaatIniAsync(CancellationToken externalCt = default)
        {
            // Pemanggilan Permissions & Geolocation wajib di main thread saat dipicu dari BlazorWebView.
            return MainThread.InvokeOnMainThreadAsync(async () =>
            {
                try
                {
                    var status = await Permissions.CheckStatusAsync<Permissions.LocationWhenInUse>();

                    if (status != PermissionStatus.Granted)
                    {
                        if (status == PermissionStatus.Denied && DeviceInfo.Platform == DevicePlatform.iOS)
                        {
                            return LocationResult.Gagal(
                                LocationErrorKind.PermissionDeniedPermanently,
                                "Izin lokasi sebelumnya ditolak. Aktifkan akses lokasi untuk SiAkademik melalui Pengaturan perangkat.",
                                tampilkanPengaturan: true);
                        }

                        status = await Permissions.RequestAsync<Permissions.LocationWhenInUse>();
                    }

                    if (status != PermissionStatus.Granted)
                    {
                        var bisaTanyaLagi = Permissions.ShouldShowRationale<Permissions.LocationWhenInUse>();
                        var permanenAndroid = DeviceInfo.Platform == DevicePlatform.Android && !bisaTanyaLagi;
                        var tampilPengaturan = permanenAndroid ||
                                               DeviceInfo.Platform == DevicePlatform.WinUI ||
                                               DeviceInfo.Platform == DevicePlatform.iOS;

                        return permanenAndroid
                            ? LocationResult.Gagal(
                                LocationErrorKind.PermissionDeniedPermanently,
                                "Izin lokasi ditolak secara permanen. Buka Pengaturan aplikasi lalu izinkan akses lokasi saat digunakan.",
                                tampilkanPengaturan: true)
                            : LocationResult.Gagal(
                                LocationErrorKind.PermissionDenied,
                                "Izin lokasi diperlukan untuk mencatat koordinat check-in konsultasi tatap muka. Silakan tekan Coba Lagi dan pilih Izinkan.",
                                tampilkanPengaturan: tampilPengaturan,
                                perluPenjelasan: bisaTanyaLagi);
                    }

                    using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(externalCt);
                    linkedCts.CancelAfter(TimeoutGps.Add(TimeSpan.FromSeconds(3)));

                    var request = new GeolocationRequest(GeolocationAccuracy.Medium, TimeoutGps);
                    var lokasi = await Geolocation.Default.GetLocationAsync(request, linkedCts.Token);

                    if (lokasi is null)
                    {
                        return LocationResult.Gagal(
                            LocationErrorKind.Unavailable,
                            "Koordinat lokasi belum dapat diperoleh. Pastikan sinyal GPS atau jaringan aktif, pindah ke area lebih terbuka, lalu coba lagi.");
                    }

                    if (!double.IsFinite(lokasi.Latitude) || lokasi.Latitude is < -90 or > 90 ||
                        !double.IsFinite(lokasi.Longitude) || lokasi.Longitude is < -180 or > 180)
                    {
                        return LocationResult.Gagal(
                            LocationErrorKind.Unavailable,
                            "Perangkat mengembalikan koordinat yang tidak valid. Silakan coba lagi.");
                    }

                    // Backend menolak akurasi <= 0; kirim null bila sensor tidak melaporkan akurasi positif.
                    double? akurasi = lokasi.Accuracy.HasValue &&
                                      double.IsFinite(lokasi.Accuracy.Value) &&
                                      lokasi.Accuracy.Value > 0
                        ? Math.Round(lokasi.Accuracy.Value, 2)
                        : null;

                    return LocationResult.Sukses(lokasi.Latitude, lokasi.Longitude, akurasi, DateTimeOffset.Now);
                }
                catch (FeatureNotSupportedException)
                {
                    return LocationResult.Gagal(
                        LocationErrorKind.NotSupported,
                        "Perangkat ini tidak mendukung layanan lokasi (GPS).");
                }
                catch (FeatureNotEnabledException)
                {
                    return LocationResult.Gagal(
                        LocationErrorKind.ServiceDisabled,
                        "Layanan lokasi (GPS) pada perangkat sedang nonaktif. Aktifkan terlebih dahulu lalu coba lagi.",
                        tampilkanPengaturan: true);
                }
                catch (PermissionException)
                {
                    return LocationResult.Gagal(
                        LocationErrorKind.PermissionDenied,
                        "Akses lokasi ditolak oleh sistem. Izinkan akses lokasi untuk SiAkademik di Pengaturan perangkat.",
                        tampilkanPengaturan: true);
                }
                catch (OperationCanceledException) when (!externalCt.IsCancellationRequested)
                {
                    return LocationResult.Gagal(
                        LocationErrorKind.Timeout,
                        "Pengambilan lokasi melebihi batas waktu (15 detik). Pindah ke area dengan sinyal GPS lebih baik lalu coba lagi.");
                }
                catch (OperationCanceledException)
                {
                    return LocationResult.Gagal(LocationErrorKind.Timeout, "Pengambilan lokasi dibatalkan.");
                }
                catch (Exception ex)
                {
                    return LocationResult.Gagal(
                        LocationErrorKind.Unknown,
                        $"Gagal memperoleh lokasi: {ex.Message}");
                }
            });
        }

        public void BukaPengaturanAplikasi()
        {
            try
            {
                MainThread.BeginInvokeOnMainThread(() => AppInfo.Current.ShowSettingsUI());
            }
            catch
            {
                // Abaikan bila platform tidak mendukung pembukaan halaman pengaturan langsung.
            }
        }
    }
}
