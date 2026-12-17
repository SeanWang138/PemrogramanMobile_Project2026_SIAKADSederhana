using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SiakadSederhana.API.Data;
using SiakadSederhana.API.Options;

namespace SiakadSederhana.API
{
    public class Program
    {
        public static async Task Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            builder.Services.AddControllers();
            builder.Services.AddEndpointsApiExplorer();
            builder.Services.AddSwaggerGen();
            builder.Services.Configure<CheckInOptions>(
                builder.Configuration.GetSection(CheckInOptions.SectionName));

            var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
                ?? "Data Source=siakad.db";
            builder.Services.AddDbContext<SiakadDbContext>(options =>
                options.UseSqlite(connectionString));

            var app = builder.Build();

            if (app.Environment.IsDevelopment())
            {
                app.UseSwagger();
                app.UseSwaggerUI();
            }

            // UseHttpsRedirection sengaja TIDAK dipasang: semua klien proyek ini
            // (app MAUI di Windows, emulator Android, dan HP via "adb reverse")
            // memakai http://localhost:5103. Redirect ke HTTPS (port 7005) akan
            // merusak jalur adb reverse yang hanya meneruskan port 5103.
            app.UseAuthorization();
            app.MapControllers();

            // Lewati migrasi, seed, dan adb reverse saat tooling design-time (dotnet ef) dijalankan.
            if (!EF.IsDesignTime)
            {
                var isTesting = app.Environment.IsEnvironment("Testing");

                using (var scope = app.Services.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<SiakadDbContext>();
                    await db.Database.MigrateAsync();

                    if (!isTesting)
                    {
                        var checkInOptions = scope.ServiceProvider
                            .GetRequiredService<IOptions<CheckInOptions>>().Value;
                        await DbInitializer.SeedDemoAsync(db, checkInOptions.ResolveTimeZone());
                    }
                }

                // USB forwarding otomatis dilewati saat Testing agar xUnit tidak memanggil adb.exe.
                if (!isTesting)
                {
                    UsbForwarding.CobaAktifkan(app.Configuration);
                }
            }

            await app.RunAsync();
        }
    }
}
