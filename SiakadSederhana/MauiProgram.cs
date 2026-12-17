using Microsoft.Extensions.Logging;
using SiakadSederhana.Services;

namespace SiakadSederhana
{
    public static class MauiProgram
    {
        public static MauiApp CreateMauiApp()
        {
            var builder = MauiApp.CreateBuilder();
            builder
                .UseMauiApp<App>()
                .ConfigureFonts(fonts =>
                {
                    fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                });

            builder.Services.AddMauiBlazorWebView();

#if DEBUG
            builder.Services.AddBlazorWebViewDeveloperTools();
            builder.Logging.AddDebug();
#endif

            // BaseAddress sengaja tidak di-set; ApiService membangun Uri penuh per request
            // dari IApiBaseUrlProvider agar override URL di Preferences langsung berlaku.
            builder.Services.AddSingleton(_ => new HttpClient
            {
                Timeout = TimeSpan.FromSeconds(10)
            });

            builder.Services.AddSingleton<IApiBaseUrlProvider, ApiBaseUrlProvider>();
            builder.Services.AddSingleton<UserSessionService>();
            builder.Services.AddSingleton<NetworkStatusService>();
            builder.Services.AddSingleton<AppNavigationService>();
            builder.Services.AddSingleton<ToastService>();
            builder.Services.AddSingleton<LocalDatabaseService>();
            builder.Services.AddSingleton<DosenService>();
            builder.Services.AddSingleton<MahasiswaService>();
            builder.Services.AddSingleton<JadwalService>();
            builder.Services.AddSingleton<KonsultasiService>();
            builder.Services.AddSingleton<LocationService>();
            builder.Services.AddSingleton<SyncService>();

            return builder.Build();
        }
    }
}
