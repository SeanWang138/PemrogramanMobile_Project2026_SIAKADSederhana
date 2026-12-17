using System.Text.Json;
using SiakadSederhana.Models;
using SiakadSederhana.Models.Local;

namespace SiakadSederhana.Services
{
    public sealed record SyncSummary(
        int TotalDiproses,
        int Berhasil,
        int Gagal,
        int MasihPending,
        bool CacheDiperbarui,
        string Pesan);

    public sealed class SyncService(
        LocalDatabaseService localDb,
        KonsultasiService konsultasiService,
        JadwalService jadwalService,
        MahasiswaService mahasiswaService,
        DosenService dosenService,
        UserSessionService session)
    {
        private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);
        private readonly SemaphoreSlim _syncLock = new(1, 1);

        public event Action? SyncBerubah;

        public bool SedangSinkron { get; private set; }

        public async Task RefreshBadgeAsync(int mahasiswaId)
        {
            if (mahasiswaId <= 0)
            {
                session.SetJumlahSyncPending(0);
                return;
            }

            try
            {
                var (pending, failed) = await localDb.HitungPendingDanGagalAsync(mahasiswaId);
                session.SetJumlahSyncPending(pending + failed);
            }
            catch
            {
                // Abaikan bila DB lokal belum siap; akan diperbarui pada pemanggilan berikutnya.
            }
        }

        public async Task<(bool BaruDitambahkan, SyncQueueItem Item)> AntrekanCheckInAsync(
            int mahasiswaId,
            Konsultasi konsultasi,
            CheckInKonsultasiRequest payload)
        {
            var existing = await localDb.CariPendingAsync(SyncEntityType.CheckIn, konsultasi.KonsultasiId);
            if (existing is not null)
                return (false, existing);

            var item = new SyncQueueItem
            {
                EntityType = SyncEntityType.CheckIn,
                EntityId = konsultasi.KonsultasiId,
                MahasiswaId = mahasiswaId,
                Operation = "POST",
                PayloadJson = JsonSerializer.Serialize(payload, JsonOpts),
                Ringkasan = $"Check-in: {konsultasi.Topik} ({FormatWaktu.TanggalPendek(konsultasi.Tanggal)})",
                CreatedAt = DateTime.UtcNow,
                SyncStatus = SyncStatusValue.Pending,
                RetryCount = 0
            };

            await localDb.TambahAntreanAsync(item);
            await RefreshBadgeAsync(mahasiswaId);
            SyncBerubah?.Invoke();
            return (true, item);
        }

        public async Task<(bool BaruDitambahkan, SyncQueueItem? Item, string? Error)> AntrekanDraftAsync(DraftKonsultasi draft)
        {
            if (!draft.JadwalKonsultasiId.HasValue || draft.JadwalKonsultasiId.Value <= 0)
                return (false, null, "Pilih slot jadwal terlebih dahulu sebelum memasukkan draft ke antrean sinkronisasi.");

            if (string.IsNullOrWhiteSpace(draft.Topik) ||
                string.Equals(draft.Topik.Trim(), "(Tanpa topik)", StringComparison.OrdinalIgnoreCase) ||
                string.IsNullOrWhiteSpace(draft.Deskripsi))
                return (false, null, "Topik dan deskripsi wajib diisi sebelum dimasukkan ke antrean.");

            var existing = await localDb.CariPendingAsync(SyncEntityType.KonsultasiDraft, draft.LocalId);
            if (existing is not null)
                return (false, existing, null);

            var payload = new CreateKonsultasiRequest
            {
                JadwalKonsultasiId = draft.JadwalKonsultasiId.Value,
                MahasiswaId = draft.MahasiswaId,
                Topik = draft.Topik.Trim(),
                Deskripsi = draft.Deskripsi.Trim()
            };

            var item = new SyncQueueItem
            {
                EntityType = SyncEntityType.KonsultasiDraft,
                EntityId = draft.LocalId,
                MahasiswaId = draft.MahasiswaId,
                Operation = "POST",
                PayloadJson = JsonSerializer.Serialize(payload, JsonOpts),
                Ringkasan = $"Pengajuan: {draft.Topik.Trim()}" +
                            (string.IsNullOrWhiteSpace(draft.RingkasanJadwal) ? "" : $" ({draft.RingkasanJadwal})"),
                CreatedAt = DateTime.UtcNow,
                SyncStatus = SyncStatusValue.Pending,
                RetryCount = 0
            };

            var queueId = await localDb.TambahAntreanAsync(item);
            draft.SyncQueueLocalId = queueId;
            await localDb.SimpanDraftAsync(draft);
            await RefreshBadgeAsync(draft.MahasiswaId);
            SyncBerubah?.Invoke();
            return (true, item, null);
        }

        public async Task<SyncSummary> SinkronkanAsync(int mahasiswaId)
        {
            if (mahasiswaId <= 0)
                return new(0, 0, 0, 0, false, "Pilih akun mahasiswa terlebih dahulu.");

            if (!await _syncLock.WaitAsync(0))
                return new(0, 0, 0, 0, false, "Sinkronisasi sedang berlangsung.");

            SedangSinkron = true;
            SyncBerubah?.Invoke();

            var berhasil = 0;
            var gagal = 0;
            var masihPending = 0;
            var terputusJaringan = false;
            var cacheDiperbarui = false;

            try
            {
                var antrean = await localDb.AmbilPendingAsync(mahasiswaId);
                for (var i = 0; i < antrean.Count; i++)
                {
                    var item = antrean[i];
                    var hasil = await ProsesSatuItemAsync(item);

                    if (hasil.Sukses)
                    {
                        item.SyncStatus = SyncStatusValue.Synced;
                        item.LastError = null;
                        await localDb.PerbaruiAntreanAsync(item);

                        if (item.EntityType == SyncEntityType.KonsultasiDraft)
                            await localDb.HapusDraftAsync(item.EntityId);

                        berhasil++;
                    }
                    else if (hasil.IsNetworkError)
                    {
                        item.RetryCount++;
                        item.LastError = hasil.Pesan;
                        await localDb.PerbaruiAntreanAsync(item);
                        masihPending = antrean.Count - i;
                        terputusJaringan = true;
                        break;
                    }
                    else
                    {
                        item.SyncStatus = SyncStatusValue.Failed;
                        item.RetryCount++;
                        item.LastError = hasil.Pesan;
                        await localDb.PerbaruiAntreanAsync(item);

                        if (item.EntityType == SyncEntityType.KonsultasiDraft)
                        {
                            var draft = await localDb.AmbilDraftByIdAsync(item.EntityId);
                            if (draft is not null && draft.SyncQueueLocalId == item.LocalId)
                            {
                                draft.SyncQueueLocalId = null;
                                await localDb.SimpanDraftAsync(draft);
                            }
                        }

                        gagal++;
                    }

                    SyncBerubah?.Invoke();
                }

                if (!terputusJaringan)
                {
                    cacheDiperbarui = await SegarkanCacheMahasiswaAsync(mahasiswaId);
                }

                await RefreshBadgeAsync(mahasiswaId);

                var pesan = BuatRingkasanPesan(antrean.Count, berhasil, gagal, masihPending, terputusJaringan, cacheDiperbarui);
                return new(antrean.Count, berhasil, gagal, masihPending, cacheDiperbarui, pesan);
            }
            finally
            {
                SedangSinkron = false;
                _syncLock.Release();
                SyncBerubah?.Invoke();
            }
        }

        public async Task<SyncSummary> CobaUlangItemAsync(int localId, int mahasiswaId)
        {
            var item = await localDb.AmbilAntreanByIdAsync(localId);
            if (item is not null && item.MahasiswaId == mahasiswaId && item.SyncStatus == SyncStatusValue.Failed)
            {
                if (item.EntityType == SyncEntityType.KonsultasiDraft)
                {
                    var sudahPending = await localDb.CariPendingAsync(SyncEntityType.KonsultasiDraft, item.EntityId);
                    if (sudahPending is not null)
                    {
                        await localDb.HapusAntreanAsync(item.LocalId);
                        await RefreshBadgeAsync(mahasiswaId);
                        SyncBerubah?.Invoke();
                        return await SinkronkanAsync(mahasiswaId);
                    }

                    var draft = await localDb.AmbilDraftByIdAsync(item.EntityId);
                    if (draft is not null && draft.MahasiswaId == mahasiswaId)
                    {
                        if (!draft.JadwalKonsultasiId.HasValue || draft.JadwalKonsultasiId.Value <= 0 ||
                            string.IsNullOrWhiteSpace(draft.Topik) ||
                            string.Equals(draft.Topik.Trim(), "(Tanpa topik)", StringComparison.OrdinalIgnoreCase) ||
                            string.IsNullOrWhiteSpace(draft.Deskripsi))
                        {
                            return new(0, 0, 1, 0, false, "Lengkapi jadwal, topik, dan deskripsi draft terlebih dahulu sebelum mencoba ulang.");
                        }

                        var payload = new CreateKonsultasiRequest
                        {
                            JadwalKonsultasiId = draft.JadwalKonsultasiId.Value,
                            MahasiswaId = draft.MahasiswaId,
                            Topik = draft.Topik.Trim(),
                            Deskripsi = draft.Deskripsi.Trim()
                        };
                        item.PayloadJson = JsonSerializer.Serialize(payload, JsonOpts);
                        item.Ringkasan = $"Pengajuan: {draft.Topik.Trim()}" +
                                         (string.IsNullOrWhiteSpace(draft.RingkasanJadwal) ? "" : $" ({draft.RingkasanJadwal})");
                        draft.SyncQueueLocalId = item.LocalId;
                        await localDb.SimpanDraftAsync(draft);
                    }
                }

                item.SyncStatus = SyncStatusValue.Pending;
                item.LastError = null;
                await localDb.PerbaruiAntreanAsync(item);
                await RefreshBadgeAsync(mahasiswaId);
                SyncBerubah?.Invoke();
            }

            return await SinkronkanAsync(mahasiswaId);
        }

        public async Task HapusItemAsync(int localId, int mahasiswaId)
        {
            var item = await localDb.AmbilAntreanByIdAsync(localId);
            if (item is null || item.MahasiswaId != mahasiswaId)
                return;

            if (item.EntityType == SyncEntityType.KonsultasiDraft)
            {
                var draft = await localDb.AmbilDraftByIdAsync(item.EntityId);
                if (draft is not null && draft.MahasiswaId == mahasiswaId && draft.SyncQueueLocalId == localId)
                {
                    draft.SyncQueueLocalId = null;
                    await localDb.SimpanDraftAsync(draft);
                }
            }

            await localDb.HapusAntreanAsync(localId);
            await RefreshBadgeAsync(mahasiswaId);
            SyncBerubah?.Invoke();
        }

        public async Task<int> BersihkanSyncedAsync(int mahasiswaId)
        {
            var jumlah = await localDb.BersihkanSyncedAsync(mahasiswaId);
            SyncBerubah?.Invoke();
            return jumlah;
        }

        private async Task<(bool Sukses, bool IsNetworkError, string? Pesan)> ProsesSatuItemAsync(SyncQueueItem item)
        {
            try
            {
                if (item.EntityType == SyncEntityType.CheckIn)
                {
                    var req = JsonSerializer.Deserialize<CheckInKonsultasiRequest>(item.PayloadJson, JsonOpts);
                    if (req is null)
                        return (false, false, "Payload check-in lokal tidak valid.");

                    var hasil = await konsultasiService.CheckInAsync(item.EntityId, req);
                    if (hasil.Berhasil && hasil.Data is not null)
                    {
                        await localDb.SimpanSatuKonsultasiAsync(hasil.Data);
                        return (true, false, null);
                    }

                    return (false, hasil.IsNetworkError, hasil.Pesan ?? "Check-in gagal dikirim.");
                }

                if (item.EntityType == SyncEntityType.KonsultasiDraft)
                {
                    var req = JsonSerializer.Deserialize<CreateKonsultasiRequest>(item.PayloadJson, JsonOpts);
                    if (req is null)
                        return (false, false, "Payload draft pengajuan lokal tidak valid.");

                    var hasil = await konsultasiService.AjukanAsync(req);
                    if (hasil.Berhasil && hasil.Data is not null)
                    {
                        await localDb.SimpanSatuKonsultasiAsync(hasil.Data);
                        return (true, false, null);
                    }

                    return (false, hasil.IsNetworkError, hasil.Pesan ?? "Pengajuan konsultasi gagal dikirim.");
                }

                return (false, false, $"Jenis antrean tidak dikenal: {item.EntityType}");
            }
            catch (JsonException)
            {
                return (false, false, "Data JSON pada antrean lokal rusak.");
            }
        }

        private async Task<bool> SegarkanCacheMahasiswaAsync(int mahasiswaId)
        {
            var mhsHasil = await mahasiswaService.GetByIdAsync(mahasiswaId);
            if (!mhsHasil.Berhasil || mhsHasil.Data is null || mhsHasil.DariCache)
                return false;

            var tDosen = dosenService.GetByIdAsync(mhsHasil.Data.DosenId);
            var tJadwal = jadwalService.GetTersediaByDosenAsync(mhsHasil.Data.DosenId);
            var tKonsultasi = konsultasiService.GetByMahasiswaAsync(mahasiswaId);
            await Task.WhenAll(tDosen, tJadwal, tKonsultasi);

            if (!tKonsultasi.Result.IsNetworkError)
            {
                session.CatatSinkronisasi();
                return true;
            }

            return false;
        }

        private static string BuatRingkasanPesan(
            int total, int berhasil, int gagal, int masihPending, bool terputus, bool cacheOk)
        {
            if (terputus)
                return $"Sinkronisasi terhenti karena gangguan koneksi. {berhasil} terkirim, {masihPending} masih menunggu.";

            if (total == 0)
                return cacheOk
                    ? "Tidak ada antrean tertunda. Data cache berhasil diperbarui."
                    : "Tidak ada antrean tertunda, tetapi server API belum dapat dijangkau.";

            if (gagal == 0)
                return $"Sinkronisasi selesai: {berhasil} item berhasil dikirim dan cache diperbarui.";

            return $"Sinkronisasi selesai dengan catatan: {berhasil} berhasil, {gagal} gagal (periksa pesan error pada item).";
        }
    }
}
