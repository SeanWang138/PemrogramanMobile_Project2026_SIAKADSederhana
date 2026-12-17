namespace SiakadSederhana.Services
{
    public class ApiResult
    {
        public bool Berhasil { get; init; }
        public string? Pesan { get; init; }
        public int? StatusCode { get; init; }
        public bool IsNetworkError { get; init; }

        public static ApiResult Sukses(string? pesan = null) =>
            new() { Berhasil = true, Pesan = pesan };

        public static ApiResult Gagal(string pesan, int? statusCode = null, bool isNetworkError = false) =>
            new() { Berhasil = false, Pesan = pesan, StatusCode = statusCode, IsNetworkError = isNetworkError };
    }

    public sealed class ApiResult<T> : ApiResult
    {
        public T? Data { get; init; }
        public bool DariCache { get; init; }

        public static ApiResult<T> SuksesData(T data, string? pesan = null) =>
            new() { Berhasil = true, Data = data, Pesan = pesan };

        public static ApiResult<T> SuksesCache(T data, string? pesan = null) =>
            new() { Berhasil = true, Data = data, DariCache = true, Pesan = pesan };

        public new static ApiResult<T> Gagal(string pesan, int? statusCode = null, bool isNetworkError = false) =>
            new() { Berhasil = false, Pesan = pesan, StatusCode = statusCode, IsNetworkError = isNetworkError };
    }
}
