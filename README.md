# SiAkademik v2.0 — Sistem Perwalian Akademik Mobile

**Proyek Akhir Semester (UAS) Pemrograman Mobile 2026** — `.NET 10 MAUI Blazor Hybrid` & `ASP.NET Core Web API`  
Pengembang: **Sean Alexio Satriawan (`72240691`)** · `ApplicationId`: `com.siakad72240691.siakademik`

SiAkademik v2.0 adalah kelanjutan langsung dari proyek UTS `SiakadSederhana` (mempertahankan solution, proyek, namespace, migrasi awal, dan fitur CRUD master Dosen/Mahasiswa) yang diperluas menjadi aplikasi **Perwalian Akademik Mobile** dengan **check-in Geolocation** serta **Offline Storage & Sinkronisasi**.

```text
┌──────────────────────────────────────────────┐
│         SiakadSederhana (.NET 10 MAUI)       │
│  BlazorWebView (Razor UI + Services)         │
│  ├── MAUI Essentials: Geolocation,           │
│  │   Permissions, Connectivity, Preferences  │
│  └── SQLite lokal (siakad_local.db3)         │
│      Cache baca, Draft offline, SyncQueue    │
└──────────────────────┬───────────────────────┘
                       │ HTTP/JSON (REST API)
                       │ Default Port: 5103 (atau override URL)
                       ▼
┌──────────────────────────────────────────────┐
│    SiakadSederhana.API (ASP.NET Core 10)     │
│  Controllers + DTOs + EF Core + Swagger      │
│  ├── GET /api/health                         │
│  ├── /api/dosen, /api/mahasiswa (UTS)        │
│  ├── /api/jadwal-konsultasi (UAS)            │
│  └── /api/konsultasi (UAS)                   │
└──────────────────────┬───────────────────────┘
                       ▼
               siakad.db (SQLite)
```

> [!IMPORTANT]
> Aplikasi frontend Blazor Hybrid **tidak pernah mengakses database server (`siakad.db`) secara langsung**. Seluruh data utama melalui REST API. Database SQLite lokal (`siakad_local.db3`) di perangkat hanya dipakai untuk cache baca, draft konsultasi offline, dan antrean sinkronisasi.

---

## Ringkasan Proyek

| Proyek | Peran | Teknologi Utama |
|---|---|---|
| `SiakadSederhana.API` | Backend RESTful API (**28 endpoint**) | ASP.NET Core Web API (.NET 10), EF Core SQLite, Swagger |
| `SiakadSederhana` | Frontend lintas platform (**21 halaman**) | .NET 10 MAUI Blazor Hybrid, Bootstrap 5, MAUI Essentials, `sqlite-net-pcl` |
| `SiakadSederhana.API.Tests` | Integration test otomatis (**59 test**) | xUnit, `WebApplicationFactory`, SQLite *in-memory* |

---

## Fitur Utama

### 1. Tiga Mode Pengguna (Tanpa Login/JWT)
Halaman `/pilih-pengguna` menyimpan sesi aktif di `Preferences.Default` (`ActiveUserType`, `ActiveDosenId`, `ActiveMahasiswaId`) dengan guard rute terpusat dan tombol **Ganti Pengguna** kapan saja:
* **Petugas Akademik (`/`):** Dashboard statistik aktual (beban dosen wali & distribusi angkatan 2020–2026) serta CRUD penuh Dosen & Mahasiswa dengan pencarian, sorting, dan pagination.
* **Dosen (`/dosen/dashboard`):** Ringkasan permohonan & jadwal mendatang, CRUD slot jadwal konsultasi miliknya (anti-overlap), tinjau permohonan mahasiswa bimbingan, setujui/tolak (wajib alasan), batalkan sesi, dan isi catatan hasil untuk menyelesaikan konsultasi.
* **Mahasiswa (`/mahasiswa/dashboard`):** Info dosen wali, sesi terdekat & status koneksi, pilih jadwal tersedia khusus dosen wali, ajukan konsultasi, ubah topik/deskripsi sebelum disetujui, batalkan sebelum check-in, check-in lokasi tatap muka, kelola draft offline, dan sinkronisasi antrean.

### 2. Geolocation & Check-in Tatap Muka
* Tombol **Ambil Lokasi & Check-in** hanya muncul untuk konsultasi berstatus `Disetujui`, metode `TatapMuka`, dan belum pernah check-in.
* Koordinat diambil **on-demand** melalui `Geolocation.Default.GetLocationAsync` dan `Permissions.LocationWhenInUse` yang dibungkus `MainThread.InvokeOnMainThreadAsync` — **tanpa** input manual, **tanpa** koordinat statis, dan **tanpa** `ACCESS_BACKGROUND_LOCATION`.
* Penanganan lengkap untuk izin ditolak (termasuk penjelasan rationale & tombol *Buka Pengaturan Aplikasi*), GPS nonaktif, perangkat tidak mendukung, dan timeout.
* Backend memvalidasi rentang koordinat, akurasi `> 0`, check-in tunggal (`409 Conflict`), batas waktu masa depan (`MaxFutureSkewMinutes`), hari yang sama, dan jendela waktu `-30` s/d `+60` menit dari `JamMulai` (WIB).

### 3. Offline Storage & Sinkronisasi (Bonus +10 Poin)
* **Read-through Cache:** Data dosen, mahasiswa, jadwal, dan konsultasi disimpan di `siakad_local.db3` (`FileSystem.AppDataDirectory`). Saat server tidak terjangkau, data cache tampil bersama `CacheNoticeBanner`; jika cache kosong tampil pesan ramah *"Data offline belum tersedia. Hubungkan ke server lalu coba lagi."*
* **Draft Offline Persisten (`/mahasiswa/draft`):** Mahasiswa dapat membuat, mengedit, dan menghapus draft saat offline (termasuk saat cache jadwal kosong); draft tetap tersimpan setelah aplikasi ditutup dan dibuka ulang.
* **Antrean & Sinkronisasi (`/mahasiswa/sinkronisasi`):** Check-in atau draft yang gagal kirim karena jaringan otomatis masuk `SyncQueueItem` berstatus `Pending` (anti-duplikasi). Tombol **Sinkronkan Sekarang** memproses antrean secara berurutan (`SemaphoreSlim`), memperbarui status menjadi `Synced` atau `Failed` (dengan pesan error dari API), mendukung **Coba Ulang**, **Hapus Item**, **Bersihkan Tersinkron**, **Tes Koneksi**, dan pengaturan **Server API**.
* **Konektivitas:** `NetworkStatusService` menggabungkan `Connectivity.Current` dan status keterjangkauan API dari request terakhir (agar tetap akurat saat `adb reverse` aktif atau saat API di PC dimatikan).

### 4. Tampilan Mobile-First (.NET 10)
* Palet warna konsisten: `#F9F7F7` (latar), `#DBE2EF` (permukaan sekunder/border), `#3F72AF` (aksi utama), dan `#112D4E` (navy header/sidebar/teks), disertai ikon & splash screen topi akademik.
* Bottom navigation bar pada layar mobile (`<= 640.98px`) dan sidebar sticky pada desktop (`>= 641px`), `SafeAreaEdges="All"` pada `MainPage.xaml`, touch target `44px` pada perangkat sentuh, serta penanganan tombol **Back** Android.

---

## Prasyarat & Teknologi

| Komponen | Keterangan |
|---|---|
| **.NET 10 SDK** | Wajib (kompatibel juga dengan SDK lebih baru seperti .NET 11 yang menargetkan `net10.0`). |
| **Workload MAUI** | Wajib untuk frontend. Instal: `dotnet workload install maui`. |
| **Visual Studio 2026** *(opsional)* | Dengan workload *.NET Multi-platform App UI development* untuk F5/debug. |
| **Android SDK + Emulator / HP** *(opsional)* | Diperlukan untuk menjalankan target Android. |
| **Database** | SQLite — tidak perlu instalasi terpisah. |

**Paket NuGet utama:**
* **Backend:** `Microsoft.AspNetCore.OpenApi`, `Microsoft.EntityFrameworkCore.Sqlite`, `Microsoft.EntityFrameworkCore.Tools`, `Swashbuckle.AspNetCore`
* **Frontend:** `Microsoft.Maui.Controls`, `Microsoft.AspNetCore.Components.WebView.Maui`, `sqlite-net-pcl`, `SQLitePCLRaw.bundle_green`
* **Test:** `Microsoft.AspNetCore.Mvc.Testing`, `Microsoft.EntityFrameworkCore.Sqlite`, `xunit`, `xunit.runner.visualstudio`, `coverlet.collector`

---

## Cara Menjalankan

### 1. Clone Repositori

```bash
git clone https://github.com/SeanWang138/PemrogramanMobile_Project2026_SIAKADSederhana.git
cd PemrogramanMobile_Project2026_SIAKADSederhana
```

### 2. Jalankan Backend API

Untuk **Windows Desktop, Android Emulator (AVD), dan HP Android via USB**:

```powershell
dotnet run --project SiakadSederhana.API --launch-profile http
```

Untuk **HP Android lewat Wi-Fi LAN** (bind ke semua antarmuka jaringan `0.0.0.0:5103`):

```powershell
dotnet run --project SiakadSederhana.API --launch-profile http-lan
```

Saat API pertama kali dijalankan:
* Migrasi EF Core (`InitialCreate` dan `AddPerwalianKonsultasi`) dijalankan otomatis dan membuat `SiakadSederhana.API/siakad.db`.
* Data seed demo dibuat otomatis secara idempotent: **3 dosen**, **5 mahasiswa**, **11 jadwal**, dan **7 konsultasi** dengan tanggal relatif terhadap hari ini (WIB) — termasuk **1 sesi `Disetujui` + `TatapMuka` hari ini** milik Budi Santoso yang siap langsung diuji untuk check-in Geolocation.
* Swagger UI tersedia di `http://localhost:5103/swagger` dan health check di `http://localhost:5103/api/health`.
* Jika HP Android terhubung via USB (USB debugging aktif), `UsbForwarding.cs` otomatis menjalankan `adb reverse tcp:5103 tcp:5103`.

### 3. Jalankan Frontend MAUI Blazor Hybrid

**Lewat Visual Studio:** buka `SiakadSederhana.slnx`, pilih startup project `SiakadSederhana`, pilih target **Windows Machine** atau **Android**, lalu tekan **F5**.

**Lewat terminal (Windows Desktop):**

```powershell
dotnet run --project SiakadSederhana/SiakadSederhana.csproj -f net10.0-windows10.0.19041.0
```

**Build target Android:**

```powershell
dotnet build SiakadSederhana/SiakadSederhana.csproj -f net10.0-android
```

---

## Penyesuaian Perangkat, Port & Konfigurasi

### Base URL 2 Lapis (Tanpa Rebuild/Restart)
`ApiBaseUrlProvider.cs` menentukan alamat API secara otomatis jika tidak ada override:

| Perangkat | Base URL Default | Catatan |
|---|---|---|
| **Windows Desktop** | `http://localhost:5103` | Langsung siap pakai. |
| **Android Emulator (AVD)** | `http://10.0.2.2:5103` | Alias host PC dari dalam emulator. |
| **HP Android fisik (USB)** | `http://127.0.0.1:5103` | Memakai `adb reverse tcp:5103 tcp:5103` otomatis saat API berjalan dan saat build Android. |
| **HP Android fisik (Wi-Fi LAN / Dev Tunnel)** | Override runtime | Jalankan API dengan `--launch-profile http-lan`, cek IPv4 PC (`ipconfig`), lalu ubah URL lewat tombol **Server API** di halaman *Pilih Pengguna*, *Sinkronisasi*, atau top bar/sidebar (dilengkapi **Tes Koneksi** & **Reset Default**). |

> [!NOTE]
> `app.UseHttpsRedirection()` sengaja **tidak** dipasang di `Program.cs` karena redirect ke port HTTPS `7005` akan memutus jalur `adb reverse` pada port `5103`. Android memakai `Platforms/Android/Resources/xml/network_security_config.xml` untuk mengizinkan HTTP lokal selama pengembangan/demo.

### Sinkronisasi Port `5103`
Jika port default perlu diubah, perbarui 4 lokasi berikut agar tetap sinkron:
1. `SiakadSederhana.API/Properties/launchSettings.json` (`http` dan `http-lan`)
2. `SiakadSederhana.API/UsbForwarding.cs` (membaca `ASPNETCORE_URLS` / `ApiOptions:Port`, default `5103`)
3. `SiakadSederhana/SiakadSederhana.csproj` (`<SiakadApiPort>5103</SiakadApiPort>`)
4. `SiakadSederhana/Services/ApiBaseUrlProvider.cs` (`DefaultPort = 5103`)

### Konfigurasi Check-in (`SiakadSederhana.API/appsettings.json`)

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Data Source=siakad.db"
  },
  "CheckIn": {
    "EnforceSameDay": true,
    "EnforceTimeWindow": true,
    "MinutesBefore": 30,
    "MinutesAfter": 60,
    "MaxFutureSkewMinutes": 5,
    "TimeZoneId": "Asia/Jakarta"
  }
}
```

> [!TIP]
> Saat demo check-in di luar jam slot, ubah `EnforceSameDay` atau `EnforceTimeWindow` menjadi `false` sementara (lalu restart API), atau reset database `siakad.db` agar seed demo membuat ulang slot hari ini.

---

## Struktur Proyek

```text
SiakadSederhana/
├── SiakadSederhana.slnx
├── SiakadSederhana.API/
│   ├── Controllers/
│   │   ├── DosenController.cs               # CRUD Dosen + proteksi relasi wali/jadwal
│   │   ├── MahasiswaController.cs           # CRUD Mahasiswa + proteksi konsultasi aktif
│   │   ├── HealthController.cs              # GET /api/health
│   │   ├── JadwalKonsultasiController.cs    # 7 endpoint jadwal konsultasi
│   │   └── KonsultasiController.cs          # 10 endpoint konsultasi & check-in
│   ├── Data/
│   │   ├── SiakadDbContext.cs               # Relasi Restrict + filtered unique index
│   │   ├── DbInitializer.cs                 # Runtime demo seeder idempotent
│   │   └── Migrations/                      # InitialCreate & AddPerwalianKonsultasi
│   ├── DTOs/                                # AkademikDtos, PerwalianDtos
│   ├── Models/                              # Dosen, Mahasiswa, JadwalKonsultasi, Konsultasi, PerwalianConstants
│   ├── Options/CheckInOptions.cs            # Opsi jendela waktu & zona waktu WIB
│   ├── Properties/launchSettings.json       # Profile http, http-lan, https
│   ├── UsbForwarding.cs                     # Auto adb reverse (skip di Environment=Testing)
│   ├── appsettings.json
│   └── Program.cs
│
├── SiakadSederhana/
│   ├── Components/
│   │   ├── Layout/                          # MainLayout, EmptyLayout, NavMenu
│   │   ├── Pages/
│   │   │   ├── PilihPengguna.razor          # Pemilih peran & akun (fallback cache)
│   │   │   ├── Home.razor                   # Dashboard Petugas Akademik (UTS)
│   │   │   ├── NotFound.razor
│   │   │   ├── Dosen/                       # DosenList, DosenForm, DashboardDosen, JadwalSaya,
│   │   │   │                                # JadwalForm, PermohonanKonsultasi, DetailPermohonan, HasilKonsultasi
│   │   │   └── Mahasiswa/                   # MahasiswaList, MahasiswaForm, DashboardMahasiswa, PilihJadwal,
│   │   │                                    # AjukanKonsultasi, KonsultasiSaya, DetailKonsultasi,
│   │   │                                    # CheckIn, DraftOffline, Sinkronisasi
│   │   └── Shared/                          # StatusBadge, ConnectivityBanner, CacheNoticeBanner,
│   │                                        # ApiSettingsDialog, ConfirmDialog, ToastHost,
│   │                                        # LoadingSpinner, ErrorAlert, EmptyState
│   ├── Models/                              # Dosen, Mahasiswa, PerwalianModels, AppEnums, Local/LocalEntities
│   ├── Services/                            # ApiService, ApiResult, ApiBaseUrlProvider, NetworkStatusService,
│   │                                        # UserSessionService, AppNavigationService, LocationService,
│   │                                        # LocalDatabaseService, SyncService, ToastService,
│   │                                        # DosenService, MahasiswaService, JadwalService, KonsultasiService
│   ├── Platforms/                           # AndroidManifest, network_security_config, colors.xml, iOS, Windows
│   ├── Resources/                           # AppIcon & Splash SVG
│   └── wwwroot/                             # index.html, app.css, js/siakad.js
│
└── SiakadSederhana.API.Tests/
    ├── ApiTestFactory.cs                    # WebApplicationFactory + SQLite in-memory (Testing)
    ├── HealthAndSchemaTests.cs              # 6 test health, Restrict, filtered unique index, seeder
    ├── DosenControllerTests.cs              # 14 test UTS dosen
    ├── MahasiswaControllerTests.cs          # 15 test UTS mahasiswa
    ├── JadwalKonsultasiControllerTests.cs   # 13 test jadwal konsultasi
    └── KonsultasiControllerTests.cs         # 11 test konsultasi, state machine, check-in, proteksi relasi
```

---

## Spesifikasi API (28 Endpoint)

Base URL: `http://localhost:5103` · Dokumentasi interaktif: `http://localhost:5103/swagger`  
Seluruh respons menggunakan DTO (tanpa circular JSON). Respons error memakai `{ "message": "..." }` atau `ValidationProblemDetails`.

### Health & Data Master (UTS) — 11 Endpoint
* `GET /api/health` → `200 OK`
* `/api/dosen`: `GET`, `GET /{id:int}`, `POST`, `PUT /{id:int}`, `DELETE /{id:int}` *(tolak `409` jika masih jadi wali atau punya jadwal)*
* `/api/mahasiswa`: `GET`, `GET /{id:int}`, `POST`, `PUT /{id:int}` *(tolak `409` ganti dosen wali saat ada konsultasi aktif)*, `DELETE /{id:int}` *(tolak `409` jika punya riwayat konsultasi)*

### Jadwal Konsultasi — 7 Endpoint

| Method | Endpoint | Header | Status |
|---|---|---|---|
| `GET` | `/api/jadwal-konsultasi` *(opsional `?status=`)* | — | `200` |
| `GET` | `/api/jadwal-konsultasi/{id:int}` | — | `200`, `404` |
| `GET` | `/api/dosen/{dosenId:int}/jadwal-konsultasi` | — | `200`, `404` |
| `GET` | `/api/dosen/{dosenId:int}/jadwal-konsultasi/tersedia` | — | `200`, `404` |
| `POST` | `/api/jadwal-konsultasi` | `X-Dosen-Id` *(opsional)* | `201`, `400`, `403`, `409` |
| `PUT` | `/api/jadwal-konsultasi/{id:int}` | `X-Dosen-Id` *(wajib)* | `200`, `400`, `403`, `404`, `409` |
| `DELETE` | `/api/jadwal-konsultasi/{id:int}` | `X-Dosen-Id` *(wajib)* | `204`, `400`, `403`, `404`, `409` |

### Konsultasi — 10 Endpoint

| Method | Endpoint | Header | Status |
|---|---|---|---|
| `GET` | `/api/konsultasi/{id:int}` | — | `200`, `404` |
| `GET` | `/api/mahasiswa/{mahasiswaId:int}/konsultasi` | — | `200`, `404` |
| `GET` | `/api/dosen/{dosenId:int}/konsultasi` | — | `200`, `404` |
| `POST` | `/api/konsultasi` | `X-Mahasiswa-Id` *(opsional)* | `201`, `400`, `403`, `404`, `409` |
| `PUT` | `/api/konsultasi/{id:int}` | `X-Mahasiswa-Id` *(opsional)* | `200`, `400`, `403`, `404`, `409` |
| `PUT` | `/api/konsultasi/{id:int}/setujui` | `X-Dosen-Id` *(wajib)* | `200`, `400`, `403`, `404`, `409` |
| `PUT` | `/api/konsultasi/{id:int}/tolak` | `X-Dosen-Id` *(wajib)* | `200`, `400`, `403`, `404`, `409` |
| `PUT` | `/api/konsultasi/{id:int}/selesaikan` | `X-Dosen-Id` *(wajib)* | `200`, `400`, `403`, `404`, `409` |
| `PUT` | `/api/konsultasi/{id:int}/batalkan` | `X-Mahasiswa-Id` / `X-Dosen-Id` | `200`, `400`, `403`, `404`, `409` |
| `POST` | `/api/konsultasi/{id:int}/check-in` | `X-Mahasiswa-Id` *(opsional)* | `200`, `400`, `403`, `404`, `409` |

**Aturan bisnis utama (otoritatif di server):**
* Mahasiswa hanya boleh memesan slot milik **dosen walinya**.
* **Filtered unique index** SQLite pada status aktif (`Diajukan`, `Disetujui`, `Selesai`) menjamin maksimal 1 konsultasi aktif per slot sekaligus memungkinkan slot kembali `Tersedia` dan dipesan ulang saat konsultasi `Ditolak` atau `Dibatalkan` (jika waktu jadwal belum lewat; jika sudah lewat menjadi `Dibatalkan`).
* `Selesai`, `Ditolak`, dan `Dibatalkan` bersifat **final** (`409 Conflict`).
* Jadwal yang pernah memiliki riwayat konsultasi apa pun tidak dapat dihapus (`409 Conflict`).

---

## Pengujian

### Integration Test Otomatis (59 Test)

```powershell
dotnet test SiakadSederhana.API.Tests/SiakadSederhana.API.Tests.csproj
```

* Berjalan *in-process* menggunakan `WebApplicationFactory` dan SQLite *in-memory* (tidak perlu menyalakan API dan tidak menyentuh `siakad.db`).
* Hasil terakhir: **59/59 lulus, 0 gagal** (29 regresi UTS + 6 health/skema/seeder + 13 jadwal konsultasi + 11 konsultasi & check-in).

### Matriks Skenario (T01–T26)

| ID | Skenario | Status |
|---|---|---|
| **T01–T08** | Regresi CRUD Dosen & Mahasiswa (valid, email invalid, duplikat, ganti wali, hapus, proteksi `409`, `404`) | ✅ Pass (xUnit + manual UTS) |
| **T09** | Backend offline saat aplikasi dibuka (tidak crash) | ⏳ Perlu uji ulang manual v2.0 *(pass di UTS)* |
| **T10–T11** | Dosen buat jadwal valid (`201`) & tolak jam selesai `<=` jam mulai (`400`) | ✅ API Pass (xUnit) · ⏳ Uji manual UI |
| **T12** | Mahasiswa hanya melihat jadwal `Tersedia` milik dosen wali | ✅ API Pass (xUnit) · ⏳ Uji manual UI |
| **T13–T14** | Mahasiswa ajukan konsultasi (`Dipesan`) & dua mahasiswa pilih slot sama (`409`) | ✅ API Pass (xUnit) · ⏳ Uji manual UI |
| **T15–T17** | Dosen setujui, tolak tanpa alasan (`400`), dan selesaikan konsultasi (`Selesai`) | ✅ API Pass (xUnit) · ⏳ Uji manual UI |
| **T18–T19** | Permission lokasi Android diberikan & ditolak (tidak crash) | ⏳ Belum diuji *(manual Android)* |
| **T20** | Check-in dua kali ditolak (`409 Conflict`) | ✅ API Pass (xUnit) · ⏳ Uji manual UI |
| **T21–T22** | Buka app offline (cache + banner) & buat draft offline persisten setelah restart | ⏳ Belum diuji *(manual Android/Windows)* |
| **T23–T24** | Check-in offline masuk `Pending` & sinkronkan kembali menjadi `Synced` | ⏳ Belum diuji *(manual Android)* |
| **T25** | Cache belum ada saat offline tampil pesan ramah | ⏳ Belum diuji *(manual Android/Windows)* |
| **T26** | Pesan error validasi API ditampilkan ramah di UI | ✅ API Pass (xUnit) · ⏳ Uji manual UI |

---

## Troubleshooting

| Gejala | Solusi |
|---|---|
| Status selalu **Offline** / gagal terhubung ke API | Pastikan terminal API menampilkan `Now listening on: http://localhost:5103`. Untuk HP via Wi-Fi, gunakan `--launch-profile http-lan` dan atur `http://<IPv4-PC>:5103` lewat tombol **Server API**. |
| HP via USB tidak bisa akses API | Jalankan manual `adb reverse tcp:5103 tcp:5103` (pastikan USB debugging aktif) atau restart API saat kabel USB sudah terpasang. |
| Check-in ditolak karena di luar jam | Gunakan slot demo hari ini yang dibuat seeder, atau ubah `CheckIn:EnforceTimeWindow` / `EnforceSameDay` ke `false` di `appsettings.json` sementara. |
| Izin lokasi ditolak permanen di Android | Tekan tombol **Buka Pengaturan Aplikasi** pada halaman Check-in lalu aktifkan izin lokasi *Saat aplikasi digunakan*. |
| `error MSB3027` saat rebuild Windows | Tutup jendela aplikasi **SiAkademik** yang masih berjalan, lalu build ulang. |
| Reset data server | Tutup API, hapus `SiakadSederhana.API/siakad.db*`, lalu jalankan ulang API. |
| Reset cache/draft lokal | Di Android: *App info → Storage → Clear storage*. Di Windows: hapus `siakad_local.db3` di folder `AppDataDirectory` aplikasi. |

---

## Tautan Deliverable

* **Source code:** <https://github.com/SeanWang138/PemrogramanMobile_Project2026_SIAKADSederhana>
* **Laporan dokumentasi (PDF/DOCX):** *(ditambahkan setelah pengujian manual & screenshot selesai)*
* **Video demo:** *(ditambahkan setelah perekaman demo selesai)*

---

## Deklarasi Penggunaan Alat AI & Integritas Akademik

Sesuai ketentuan integritas akademik mata kuliah Pemrograman Mobile, alat bantu AI digunakan selama pengembangan proyek (UTS & UAS) untuk:
* **ChatGPT:** *Brainstorming* arsitektur *client-server*, perancangan skema database/DTO, dan penyusunan draf dokumentasi awal.
* **Gemini / Antigravity / OpenCode:** Asisten pemrograman untuk perancangan spesifikasi teknis, penulisan kode C# / ASP.NET Core / Razor Blazor / CSS, perancangan integration test, audit kualitas kode/UI/keamanan, serta debugging.

*Seluruh kode, aturan bisnis, dan pengujian aplikasi telah ditinjau, dipahami, dan diverifikasi secara mandiri.*
