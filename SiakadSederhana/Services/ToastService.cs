namespace SiakadSederhana.Services
{
    public enum ToastJenis { Sukses, Peringatan, Gagal }

    public class ToastItem
    {
        public Guid Id { get; } = Guid.NewGuid();
        public string Pesan { get; init; } = string.Empty;
        public ToastJenis Jenis { get; init; }
    }

    public class ToastService
    {
        public event Action<ToastItem>? AdaToastBaru;

        public void Tampilkan(string pesan, ToastJenis jenis) =>
            AdaToastBaru?.Invoke(new ToastItem { Pesan = pesan, Jenis = jenis });

        public void Sukses(string pesan) => Tampilkan(pesan, ToastJenis.Sukses);

        public void Peringatan(string pesan) => Tampilkan(pesan, ToastJenis.Peringatan);

        public void Gagal(string pesan) => Tampilkan(pesan, ToastJenis.Gagal);
    }
}
