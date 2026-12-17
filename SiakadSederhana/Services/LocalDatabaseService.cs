using SiakadSederhana.Models;
using SiakadSederhana.Models.Local;
using SQLite;

namespace SiakadSederhana.Services
{
    public sealed class LocalDatabaseService
    {
        private const string DatabaseFilename = "siakad_local.db3";
        private const SQLiteOpenFlags Flags =
            SQLiteOpenFlags.ReadWrite |
            SQLiteOpenFlags.Create |
            SQLiteOpenFlags.SharedCache;

        private readonly SemaphoreSlim _initLock = new(1, 1);
        private SQLiteAsyncConnection? _db;

        private static string DatabasePath => Path.Combine(FileSystem.AppDataDirectory, DatabaseFilename);

        private async Task<SQLiteAsyncConnection> GetDbAsync()
        {
            if (_db is not null)
                return _db;

            await _initLock.WaitAsync();
            try
            {
                if (_db is not null)
                    return _db;

                SQLitePCL.Batteries_V2.Init();
                var conn = new SQLiteAsyncConnection(DatabasePath, Flags);
                await conn.CreateTableAsync<CachedDosen>();
                await conn.CreateTableAsync<CachedMahasiswa>();
                await conn.CreateTableAsync<CachedJadwal>();
                await conn.CreateTableAsync<CachedKonsultasi>();
                await conn.CreateTableAsync<DraftKonsultasi>();
                await conn.CreateTableAsync<SyncQueueItem>();
                _db = conn;
                return _db;
            }
            finally
            {
                _initLock.Release();
            }
        }

        // ---------- Cache Dosen ----------

        public async Task SimpanDosenAsync(IEnumerable<Dosen> daftar)
        {
            var db = await GetDbAsync();
            var now = DateTime.UtcNow;
            var rows = daftar.Select(d => CachedDosen.FromModel(d, now)).ToList();

            await db.RunInTransactionAsync(conn =>
            {
                conn.DeleteAll<CachedDosen>();
                conn.InsertAll(rows);
            });
        }

        public async Task SimpanSatuDosenAsync(Dosen dosen)
        {
            var db = await GetDbAsync();
            await db.InsertOrReplaceAsync(CachedDosen.FromModel(dosen, DateTime.UtcNow));
        }

        public async Task<List<Dosen>> AmbilSemuaDosenAsync()
        {
            var db = await GetDbAsync();
            var rows = await db.Table<CachedDosen>().ToListAsync();
            return rows.Select(r => r.ToModel()).ToList();
        }

        public async Task<Dosen?> AmbilDosenByIdAsync(int dosenId)
        {
            var db = await GetDbAsync();
            var row = await db.FindAsync<CachedDosen>(dosenId);
            return row?.ToModel();
        }

        // ---------- Cache Mahasiswa ----------

        public async Task SimpanMahasiswaAsync(IEnumerable<Mahasiswa> daftar)
        {
            var db = await GetDbAsync();
            var now = DateTime.UtcNow;
            var rows = daftar.Select(m => CachedMahasiswa.FromModel(m, now)).ToList();

            await db.RunInTransactionAsync(conn =>
            {
                conn.DeleteAll<CachedMahasiswa>();
                conn.InsertAll(rows);
            });
        }

        public async Task SimpanSatuMahasiswaAsync(Mahasiswa mahasiswa)
        {
            var db = await GetDbAsync();
            await db.InsertOrReplaceAsync(CachedMahasiswa.FromModel(mahasiswa, DateTime.UtcNow));
        }

        public async Task<List<Mahasiswa>> AmbilSemuaMahasiswaAsync()
        {
            var db = await GetDbAsync();
            var rows = await db.Table<CachedMahasiswa>().ToListAsync();
            return rows.Select(r => r.ToModel()).ToList();
        }

        public async Task<Mahasiswa?> AmbilMahasiswaByIdAsync(int mahasiswaId)
        {
            var db = await GetDbAsync();
            var row = await db.FindAsync<CachedMahasiswa>(mahasiswaId);
            return row?.ToModel();
        }

        // ---------- Cache Jadwal ----------

        public async Task SimpanJadwalDosenAsync(int dosenId, IEnumerable<JadwalKonsultasi> daftar)
        {
            var db = await GetDbAsync();
            var now = DateTime.UtcNow;
            var rows = daftar.Select(j => CachedJadwal.FromModel(j, now)).ToList();

            await db.RunInTransactionAsync(conn =>
            {
                conn.Execute("DELETE FROM CachedJadwal WHERE DosenId = ?", dosenId);
                conn.InsertAll(rows);
            });
        }

        public async Task SimpanJadwalTersediaDosenAsync(int dosenId, IEnumerable<JadwalKonsultasi> daftar)
        {
            var db = await GetDbAsync();
            var now = DateTime.UtcNow;
            var rows = daftar.Select(j => CachedJadwal.FromModel(j, now)).ToList();

            await db.RunInTransactionAsync(conn =>
            {
                conn.Execute("DELETE FROM CachedJadwal WHERE DosenId = ? AND StatusJadwal = 'Tersedia'", dosenId);
                foreach (var r in rows)
                    conn.InsertOrReplace(r);
            });
        }

        public async Task<List<JadwalKonsultasi>> AmbilJadwalDosenAsync(int dosenId)
        {
            var db = await GetDbAsync();
            var rows = await db.Table<CachedJadwal>()
                .Where(j => j.DosenId == dosenId)
                .ToListAsync();
            return rows.Select(r => r.ToModel())
                .OrderBy(j => j.Tanggal)
                .ThenBy(j => j.JamMulai)
                .ToList();
        }

        public async Task<List<JadwalKonsultasi>> AmbilJadwalTersediaDosenAsync(int dosenId)
        {
            var semua = await AmbilJadwalDosenAsync(dosenId);
            var sekarang = DateTime.Now;
            var hariIni = DateOnly.FromDateTime(sekarang);
            var jamSekarang = TimeOnly.FromDateTime(sekarang);
            return semua.Where(j => j.StatusJadwal == "Tersedia" &&
                                    (j.Tanggal > hariIni || (j.Tanggal == hariIni && j.JamMulai > jamSekarang)))
                        .ToList();
        }

        // ---------- Cache Konsultasi ----------

        public async Task SimpanKonsultasiMahasiswaAsync(int mahasiswaId, IEnumerable<Konsultasi> daftar)
        {
            var db = await GetDbAsync();
            var now = DateTime.UtcNow;
            var rows = daftar.Select(k => CachedKonsultasi.FromModel(k, now)).ToList();

            await db.RunInTransactionAsync(conn =>
            {
                conn.Execute("DELETE FROM CachedKonsultasi WHERE MahasiswaId = ?", mahasiswaId);
                foreach (var r in rows)
                    conn.InsertOrReplace(r);
            });
        }

        public async Task SimpanKonsultasiDosenAsync(int dosenId, IEnumerable<Konsultasi> daftar)
        {
            var db = await GetDbAsync();
            var now = DateTime.UtcNow;
            var rows = daftar.Select(k => CachedKonsultasi.FromModel(k, now)).ToList();

            await db.RunInTransactionAsync(conn =>
            {
                conn.Execute("DELETE FROM CachedKonsultasi WHERE DosenId = ?", dosenId);
                foreach (var r in rows)
                    conn.InsertOrReplace(r);
            });
        }

        public async Task SimpanSatuKonsultasiAsync(Konsultasi konsultasi)
        {
            var db = await GetDbAsync();
            await db.InsertOrReplaceAsync(CachedKonsultasi.FromModel(konsultasi, DateTime.UtcNow));
        }

        public async Task<List<Konsultasi>> AmbilKonsultasiMahasiswaAsync(int mahasiswaId)
        {
            var db = await GetDbAsync();
            var rows = await db.Table<CachedKonsultasi>()
                .Where(k => k.MahasiswaId == mahasiswaId)
                .ToListAsync();
            return rows.Select(r => r.ToModel())
                .OrderByDescending(k => k.TanggalPengajuan)
                .ThenByDescending(k => k.KonsultasiId)
                .ToList();
        }

        public async Task<List<Konsultasi>> AmbilKonsultasiDosenAsync(int dosenId)
        {
            var db = await GetDbAsync();
            var rows = await db.Table<CachedKonsultasi>()
                .Where(k => k.DosenId == dosenId)
                .ToListAsync();
            return rows.Select(r => r.ToModel())
                .OrderByDescending(k => k.TanggalPengajuan)
                .ThenByDescending(k => k.KonsultasiId)
                .ToList();
        }

        public async Task<Konsultasi?> AmbilKonsultasiByIdAsync(int konsultasiId)
        {
            var db = await GetDbAsync();
            var row = await db.FindAsync<CachedKonsultasi>(konsultasiId);
            return row?.ToModel();
        }

        // ---------- Draft Konsultasi ----------

        public async Task<List<DraftKonsultasi>> AmbilDraftMahasiswaAsync(int mahasiswaId)
        {
            var db = await GetDbAsync();
            return await db.Table<DraftKonsultasi>()
                .Where(d => d.MahasiswaId == mahasiswaId)
                .OrderByDescending(d => d.UpdatedAtUtc)
                .ToListAsync();
        }

        public async Task<DraftKonsultasi?> AmbilDraftByIdAsync(int localId)
        {
            var db = await GetDbAsync();
            return await db.FindAsync<DraftKonsultasi>(localId);
        }

        public async Task<int> SimpanDraftAsync(DraftKonsultasi draft)
        {
            var db = await GetDbAsync();
            draft.UpdatedAtUtc = DateTime.UtcNow;
            if (draft.LocalId == 0)
            {
                await db.InsertAsync(draft);
                return draft.LocalId;
            }

            await db.UpdateAsync(draft);
            return draft.LocalId;
        }

        public async Task HapusDraftAsync(int localId)
        {
            var db = await GetDbAsync();
            await db.DeleteAsync<DraftKonsultasi>(localId);
        }

        // ---------- Antrean Sinkronisasi ----------

        public async Task<List<SyncQueueItem>> AmbilAntreanMahasiswaAsync(int mahasiswaId)
        {
            var db = await GetDbAsync();
            return await db.Table<SyncQueueItem>()
                .Where(s => s.MahasiswaId == mahasiswaId)
                .OrderByDescending(s => s.CreatedAt)
                .ToListAsync();
        }

        public async Task<List<SyncQueueItem>> AmbilPendingAsync(int mahasiswaId)
        {
            var db = await GetDbAsync();
            return await db.Table<SyncQueueItem>()
                .Where(s => s.MahasiswaId == mahasiswaId && s.SyncStatus == SyncStatusValue.Pending)
                .OrderBy(s => s.CreatedAt)
                .ToListAsync();
        }

        public async Task<SyncQueueItem?> AmbilAntreanByIdAsync(int localId)
        {
            var db = await GetDbAsync();
            return await db.FindAsync<SyncQueueItem>(localId);
        }

        public async Task<(int Pending, int Failed)> HitungPendingDanGagalAsync(int mahasiswaId)
        {
            var db = await GetDbAsync();
            var pending = await db.Table<SyncQueueItem>()
                .CountAsync(s => s.MahasiswaId == mahasiswaId && s.SyncStatus == SyncStatusValue.Pending);
            var failed = await db.Table<SyncQueueItem>()
                .CountAsync(s => s.MahasiswaId == mahasiswaId && s.SyncStatus == SyncStatusValue.Failed);
            return (pending, failed);
        }

        public async Task<HashSet<int>> AmbilIdKonsultasiCheckInPendingAsync(int mahasiswaId)
        {
            var db = await GetDbAsync();
            var rows = await db.Table<SyncQueueItem>()
                .Where(s => s.MahasiswaId == mahasiswaId &&
                            s.EntityType == SyncEntityType.CheckIn &&
                            s.SyncStatus == SyncStatusValue.Pending)
                .ToListAsync();
            return rows.Select(r => r.EntityId).ToHashSet();
        }

        public async Task<SyncQueueItem?> CariPendingAsync(string entityType, int entityId)
        {
            var db = await GetDbAsync();
            return await db.Table<SyncQueueItem>()
                .FirstOrDefaultAsync(s => s.EntityType == entityType &&
                                          s.EntityId == entityId &&
                                          s.SyncStatus == SyncStatusValue.Pending);
        }

        public async Task<int> TambahAntreanAsync(SyncQueueItem item)
        {
            var db = await GetDbAsync();
            await db.InsertAsync(item);
            return item.LocalId;
        }

        public async Task PerbaruiAntreanAsync(SyncQueueItem item)
        {
            var db = await GetDbAsync();
            await db.UpdateAsync(item);
        }

        public async Task HapusAntreanAsync(int localId)
        {
            var db = await GetDbAsync();
            await db.DeleteAsync<SyncQueueItem>(localId);
        }

        public async Task<int> BersihkanSyncedAsync(int mahasiswaId)
        {
            var db = await GetDbAsync();
            return await db.ExecuteAsync(
                "DELETE FROM SyncQueueItem WHERE MahasiswaId = ? AND SyncStatus = ?",
                mahasiswaId, SyncStatusValue.Synced);
        }
    }
}
