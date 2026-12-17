namespace SiakadSederhana.Services
{
    /// <summary>
    /// Menjembatani tombol Back Android (sinkron di MainPage) dengan riwayat rute Blazor
    /// dan dialog modal yang sedang terbuka agar aplikasi tidak langsung tertutup.
    /// </summary>
    public sealed class AppNavigationService
    {
        private static readonly HashSet<string> RuteRoot = new(StringComparer.OrdinalIgnoreCase)
        {
            "",
            "pilih-pengguna",
            "mahasiswa/dashboard",
            "dosen/dashboard"
        };

        private readonly Stack<string> _riwayat = new();
        private readonly List<(Guid Id, Func<bool> CobaTutup)> _modalTerbuka = new();
        private readonly object _kunci = new();
        private string? _ruteSaatIni;
        private Func<string>? _ambilBeranda;

        public event Action<string>? NavigasiDiminta;

        public void SetPengambilBeranda(Func<string> ambilBeranda)
        {
            lock (_kunci)
                _ambilBeranda = ambilBeranda;
        }

        public void CatatRute(string relativePath)
        {
            var path = Normalisasi(relativePath);
            lock (_kunci)
            {
                if (string.Equals(_ruteSaatIni, path, StringComparison.OrdinalIgnoreCase))
                    return;

                if (RuteRoot.Contains(path))
                {
                    _riwayat.Clear();
                }
                else if (_ruteSaatIni is not null)
                {
                    _riwayat.Push(_ruteSaatIni);
                }

                _ruteSaatIni = path;
            }
        }

        public Guid DaftarModal(Func<bool> cobaTutup)
        {
            var id = Guid.NewGuid();
            lock (_kunci)
                _modalTerbuka.Add((id, cobaTutup));
            return id;
        }

        public void HapusModal(Guid id)
        {
            lock (_kunci)
                _modalTerbuka.RemoveAll(m => m.Id == id);
        }

        public bool CobaKembali()
        {
            (Guid Id, Func<bool> CobaTutup)? modal = null;
            string? tujuan = null;

            lock (_kunci)
            {
                if (_modalTerbuka.Count > 0)
                {
                    modal = _modalTerbuka[^1];
                }
                else if (_riwayat.Count > 0)
                {
                    tujuan = _riwayat.Pop();
                    _ruteSaatIni = tujuan;
                }
                else if (_ruteSaatIni is not null && !RuteRoot.Contains(_ruteSaatIni))
                {
                    tujuan = Normalisasi(_ambilBeranda?.Invoke() ?? string.Empty);
                    _ruteSaatIni = tujuan;
                }
            }

            if (modal.HasValue)
            {
                if (modal.Value.CobaTutup())
                    HapusModal(modal.Value.Id);
                return true;
            }

            if (tujuan is not null)
            {
                NavigasiDiminta?.Invoke(tujuan);
                return true;
            }

            return false;
        }

        private static string Normalisasi(string path)
        {
            var bersih = path.Split('?', '#')[0].Trim('/');
            return bersih;
        }
    }
}
