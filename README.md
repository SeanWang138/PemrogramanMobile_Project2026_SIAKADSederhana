<p align="center">
  <img src="docs/images/siakademik-banner.png" alt="SiAkademik v2.0 — Sistem Perwalian Akademik Mobile" width="100%" />
</p>

<p align="center">
  <img src="https://img.shields.io/badge/.NET-10.0-112D4E?style=flat-square&logo=dotnet&logoColor=white" alt=".NET 10" />
  <img src="https://img.shields.io/badge/MAUI-Blazor%20Hybrid-3F72AF?style=flat-square&logo=blazor&logoColor=white" alt="MAUI Blazor Hybrid" />
  <img src="https://img.shields.io/badge/API-ASP.NET%20Core%2010-112D4E?style=flat-square" alt="ASP.NET Core 10" />
  <img src="https://img.shields.io/badge/Database-EF%20Core%20SQLite%20%2B%20Local%20SQLite-3F72AF?style=flat-square&logo=sqlite&logoColor=white" alt="SQLite" />
  <img src="https://img.shields.io/badge/Tests-61%2F61%20xUnit%20Passed-15803D?style=flat-square" alt="61/61 xUnit Passed" />
</p>

**SiAkademik v2.0** adalah **Sistem Perwalian Akademik Mobile** berbasis `.NET 10 MAUI Blazor Hybrid` dan `ASP.NET Core Web API` untuk Proyek Akhir Semester (UAS) Pemrograman Mobile 2026.

Aplikasi ini melanjutkan langsung fondasi proyek UTS `SiakadSederhana` — mempertahankan solution, proyek, namespace, migrasi awal, serta seluruh fitur CRUD master Dosen & Mahasiswa — lalu memperluasnya dengan **penjadwalan konsultasi dosen wali**, **siklus pengajuan–persetujuan–penyelesaian konsultasi**, **check-in Geolocation tatap muka**, dan **Offline Storage & Sinkronisasi (Bonus)**.

> [!IMPORTANT]
> Aplikasi frontend Blazor Hybrid **tidak pernah mengakses database server (`siakad.db`) secara langsung**. Seluruh pertukaran data utama berjalan lewat REST API. Database SQLite lokal (`siakad_local.db3`) di perangkat semata-mata digunakan untuk *read-through cache*, draft konsultasi offline, dan antrean sinkronisasi (`SyncQueueItem`).

---

## Navigasi Cepat

[Arsitektur & ERD](#arsitektur--model-data) · [Fitur Utama](#fitur-utama) · [Design System](#design-system--identitas-visual) · [Cara Menjalankan](#cara-menjalankan) · [Konfigurasi Perangkat & Port](#konfigurasi-perangkat-port--check-in) · [Kontrak REST API](#spesifikasi-rest-api-28-endpoint) · [Struktur Proyek](#struktur-proyek) · [Pengujian](#pengujian) · [Troubleshooting](#troubleshooting)

---

## Ringkasan Solusi

| Proyek | Peran | Cakupan & Teknologi Utama |
|---|---|---|
| `SiakadSederhana.API` | Backend RESTful API | **28 endpoint**, ASP.NET Core 10, EF Core SQLite, DTO tanpa circular JSON, Swagger |
| `SiakadSederhana` | Frontend Lintas Platform | **21 halaman**, .NET 10 MAUI Blazor Hybrid, Bootstrap 5, MAUI Essentials, `sqlite-net-pcl` |
| `SiakadSederhana.API.Tests` | Integration Test Otomatis | **61 test xUnit**, `WebApplicationFactory`, SQLite *in-memory* |

| Identitas | Nilai |
|---|---|
| **Pengembang** | Sean Alexio Satriawan (`72240691`) |
| **Nama Aplikasi & Versi** | `SiAkademik` · v`2.0` (`ApplicationVersion: 2`) |
| **Application ID** | `com.siakad72240691.siakademik` |
| **Target Platform** | Android (HP fisik USB / Wi-Fi LAN & Emulator AVD), Windows Desktop |

---

## Arsitektur & Model Data

### Arsitektur Client–Server & Offline Sync

```mermaid
flowchart LR
    subgraph Mobile["SiakadSederhana (.NET 10 MAUI Blazor Hybrid)"]
        UI["21 Halaman Razor + Shared UI"]
        Ess["MAUI Essentials<br/>Geolocation · Permissions<br/>Connectivity · Preferences"]
        LocalDB[("siakad_local.db3<br/>Cache · Draft · SyncQueue")]
        Sync["SyncService<br/>(SemaphoreSlim)"]
        UI --> Ess
        UI --> LocalDB
        Sync --> LocalDB
    end

    subgraph Server["SiakadSederhana.API (ASP.NET Core 10)"]
        API["5 Controllers · 28 Endpoints<br/>DTO Projection · Validation"]
        EF["EF Core + Filtered Unique Index"]
        ServerDB[("siakad.db<br/>SQLite Server")]
        API --> EF --> ServerDB
    end

    UI -- "HTTP/JSON :5103<br/>(X-Dosen-Id / X-Mahasiswa-Id)" --> API
    Sync -- "Manual Sync<br/>POST Draft & Check-in" --> API
```

### Entity Relationship Diagram (ERD)

```mermaid
erDiagram
    DOSEN ||--o{ MAHASISWA : "membimbing (Restrict)"
    DOSEN ||--o{ JADWAL_KONSULTASI : "menyediakan (Restrict)"
    JADWAL_KONSULTASI ||--o{ KONSULTASI : "maks 1 aktif via Filtered Unique Index"
    MAHASISWA ||--o{ KONSULTASI : "mengajukan (Restrict)"

    DOSEN {
        int DosenId PK
        string Nidn UK
        string NamaDosen
        string Email
        string Prodi
    }
    MAHASISWA {
        int MahasiswaId PK
        string Nim UK
        string NamaMahasiswa
        string Email
        int Angkatan
        int DosenId FK
    }
    JADWAL_KONSULTASI {
        int JadwalKonsultasiId PK
        int DosenId FK
        date Tanggal
        time JamMulai
        time JamSelesai
        string Metode
        string Lokasi
        string StatusJadwal
    }
    KONSULTASI {
        int KonsultasiId PK
        int JadwalKonsultasiId FK
        int MahasiswaId FK
        string Topik
        string Deskripsi
        string StatusKonsultasi
        string AlasanPenolakan
        string CatatanDosen
        datetime WaktuCheckIn
        double LatitudeCheckIn
        double LongitudeCheckIn
        double AkurasiLokasi
    }
```

### State Machine Status Konsultasi

```mermaid
stateDiagram-v2
    [*] --> Diajukan : Mahasiswa mengajukan slot Tersedia<br/>(Jadwal -> Dipesan)
    Diajukan --> Disetujui : Dosen setujui
    Diajukan --> Ditolak : Dosen tolak + wajib alasan<br/>(Slot kembali Tersedia*)
    Diajukan --> Dibatalkan : Mahasiswa/Dosen batal<br/>(Slot kembali Tersedia*)
    Disetujui --> Selesai : Dosen isi catatan & selesaikan
    Disetujui --> Dibatalkan : Batal sebelum sesi dimulai & belum check-in<br/>(Slot kembali Tersedia*)
    Ditolak --> [*] : Final (409)
    Selesai --> [*] : Final (409)
    Dibatalkan --> [*] : Final (409)
```

> [!NOTE]
> `*` Saat konsultasi ditolak atau dibatalkan, slot jadwal dikembalikan menjadi `Tersedia` jika waktu jadwal belum lewat (atau menjadi `Dibatalkan` jika jadwal sudah berlalu). Pembatalan untuk sesi `Disetujui` ditolak (`409 Conflict`) apabila mahasiswa sudah check-in, sesi sedang berlangsung, atau jadwal sudah berlalu.

---

## Fitur Utama

### 1. Tiga Mode Pengguna (Mode Demo Tanpa Login/JWT)
Halaman `/pilih-pengguna` menyimpan identitas aktif pada `Preferences.Default` (`ActiveUserType`, `ActiveDosenId`, `ActiveMahasiswaId`) dengan guard rute terpusat di `MainLayout` dan tombol **Ganti Pengguna** kapan saja:
* **Petugas Akademik (`/`):** Dashboard statistik aktual (beban dosen wali & distribusi angkatan 2020–2026) serta CRUD penuh Dosen dan Mahasiswa (pencarian, sorting, pagination, proteksi relasi `409`).
* **Dosen Wali (`/dosen/dashboard`):** Ringkasan permohonan menunggu & jadwal mendatang, CRUD slot `JadwalKonsultasi` miliknya (validasi waktu lampau & anti-overlap), meninjau permohonan mahasiswa bimbingan, menyetujui/menolak (wajib alasan), membatalkan sesi sebelum dimulai, serta mengisi catatan hasil untuk menyelesaikan sesi.
* **Mahasiswa (`/mahasiswa/dashboard`):** Informasi dosen wali, konsultasi terdekat & status koneksi, melihat jadwal `Tersedia` khusus milik dosen walinya, mengajukan konsultasi, mengubah topik/deskripsi sebelum disetujui, membatalkan sebelum sesi dimulai, check-in lokasi tatap muka, mengelola draft offline, dan menyinkronkan antrean lokal.

### 2. Geolocation & Check-in Tatap Muka
* Tombol **Ambil Lokasi & Check-in** hanya tampil ketika status `Disetujui`, metode `TatapMuka`, belum pernah check-in, dan tidak ada item check-in `Pending` di antrean lokal.
* Koordinat diambil *on-demand* melalui `Permissions.LocationWhenInUse` dan `Geolocation.Default.GetLocationAsync(...)` di dalam `MainThread.InvokeOnMainThreadAsync(...)` — **tanpa** input manual, **tanpa** koordinat statis, dan **tanpa** `ACCESS_BACKGROUND_LOCATION`.
* Menangani seluruh skenario galat: izin ditolak (termasuk penjelasan rationale & pintasan *Buka Pengaturan Aplikasi*), GPS nonaktif (`FeatureNotEnabledException`), perangkat tidak mendukung, timeout, dan API offline.
* Backend memvalidasi ulang secara otoritatif: rentang `Latitude [-90, 90]`, `Longitude [-180, 180]`, `AkurasiLokasi > 0`, check-in tunggal (`409 Conflict`), batas waktu masa depan (`MaxFutureSkewMinutes`), hari yang sama, dan jendela waktu `-30` s/d `+60` menit dari `JamMulai` (WIB).

### 3. Offline Storage & Sinkronisasi (Bonus +10 Poin)
* **Read-through Cache (`siakad_local.db3`):** Data dosen, mahasiswa, jadwal, dan konsultasi disimpan secara otomatis di SQLite lokal (`FileSystem.AppDataDirectory`). Saat server tidak terjangkau, data cache tampil bersama `CacheNoticeBanner`; jika cache belum pernah terisi, muncul pesan ramah *"Data offline belum tersedia. Hubungkan ke server lalu coba lagi."*
* **Draft Offline Persisten (`/mahasiswa/draft`):** Mahasiswa dapat membuat, mengedit, dan menghapus draft kapan saja (online/offline, termasuk saat cache jadwal kosong); draft tetap aman setelah aplikasi ditutup dan dibuka ulang.
* **Antrean & Sinkronisasi (`/mahasiswa/sinkronisasi`):** Check-in atau draft yang gagal kirim karena jaringan otomatis masuk `SyncQueueItem` berstatus `Pending` (anti-duplikasi). Tombol **Sinkronkan Sekarang** memproses antrean secara berurutan (terlindungi `SemaphoreSlim`), memperbarui status menjadi `Synced` atau `Failed` dengan pesan API, serta menyediakan aksi **Coba Ulang**, **Hapus Item**, **Bersihkan Tersinkron**, **Tes Koneksi**, dan pengaturan **Server API**.
* **Konektivitas Akurat:** `NetworkStatusService` menggabungkan `Connectivity.Current` dengan hasil keterjangkauan API terakhir agar tetap tepat saat `adb reverse` aktif maupun ketika backend di PC dimatikan.

---

## Design System & Identitas Visual

<p align="center">
  <img src="docs/images/design-system.png" alt="Design System dan Identitas Visual SiAkademik" width="100%" />
</p>

* **Identitas & Logo:** Simbol **Folio Puncak** diterapkan seragam pada komponen `BrandLogo.razor`, ikon aplikasi Android/Windows (`appiconfg.svg`), dan splash screen (`splash.svg`) di atas latar `#112D4E`.
* **Navigasi Adaptif:** Bottom navigation bar fixed pada layar mobile (`<= 640.98px`) dengan `SafeAreaEdges="All"` di `MainPage.xaml` dan penanganan tombol **Back** Android; sidebar penuh yang dapat dilipat menjadi *icon rail* `#3F72AF` pada desktop (`>= 641px`).
* **Visualisasi Dashboard:** Kartu hero dengan ilustrasi SVG (`HeroIllustration.razor`), ring progres SVG (`ProgressRing.razor`), serta grafik distribusi angkatan tanpa dependensi eksternal berat.

---

## Cara Menjalankan

### Prasyarat

| Komponen | Keterangan |
|---|---|
| **.NET 10 SDK** | Wajib (kompatibel juga dengan SDK lebih baru yang menargetkan `net10.0`). |
| **Workload MAUI** | Wajib untuk frontend: `dotnet workload install maui`. |
| **Visual Studio 2026** *(opsional)* | Dengan workload *.NET Multi-platform App UI development* untuk debug/F5. |
| **Android SDK + HP / Emulator** *(opsional)* | Diperlukan untuk build & run target `net10.0-android`. |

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

Untuk **HP Android lewat Wi-Fi LAN** (bind `0.0.0.0:5103`):

```powershell
dotnet run --project SiakadSederhana.API --launch-profile http-lan
```

Saat API dijalankan pertama kali:
* Migrasi EF Core (`InitialCreate` & `AddPerwalianKonsultasi`) berjalan otomatis dan membuat `SiakadSederhana.API/siakad.db`.
* `DbInitializer` mengisi data demo secara idempotent (**3 dosen**, **5 mahasiswa**, **11 jadwal**, **7 konsultasi** dengan tanggal relatif terhadap hari ini WIB — termasuk **1 sesi `Disetujui` + `TatapMuka` hari ini** milik *Budi Santoso* yang siap langsung diuji untuk check-in GPS).
* Swagger UI aktif di `http://localhost:5103/swagger` dan health check di `http://localhost:5103/api/health`.
* Bila HP Android tersambung USB dengan *USB Debugging* aktif, `UsbForwarding.cs` otomatis menjalankan `adb reverse tcp:5103 tcp:5103`.

### 3. Jalankan Frontend MAUI Blazor Hybrid

* **Visual Studio:** buka `SiakadSederhana.slnx`, pilih startup project `SiakadSederhana`, pilih target **Windows Machine** atau **Android**, lalu tekan **F5**.
* **Terminal (Windows Desktop):**
  ```powershell
  dotnet run --project SiakadSederhana/SiakadSederhana.csproj -f net10.0-windows10.0.19041.0
  ```
* **Build target Android:**
  ```powershell
  dotnet build SiakadSederhana/SiakadSederhana.csproj -f net10.0-android
  ```

---

## Konfigurasi Perangkat, Port & Check-in

### Base URL 2 Lapis (Berlaku Langsung Tanpa Rebuild/Restart)

| Perangkat | Base URL Default | Catatan |
|---|---|---|
| **Windows Desktop** | `http://localhost:5103` | Langsung siap pakai. |
| **Android Emulator (AVD)** | `http://10.0.2.2:5103` | Alias host PC dari dalam emulator. |
| **HP Android fisik (USB)** | `http://127.0.0.1:5103` | Otomatis diteruskan lewat `adb reverse tcp:5103 tcp:5103`. |
| **HP Android fisik (Wi-Fi LAN)** | Override runtime | Jalankan `--launch-profile http-lan`, cek IPv4 PC (`ipconfig`), lalu atur `http://<IPv4-PC>:5103` lewat tombol **Server API** (dilengkapi **Tes Koneksi** & **Reset Default**). |

> [!NOTE]
> `app.UseHttpsRedirection()` sengaja **tidak** diaktifkan di `Program.cs` agar jalur `adb reverse` pada HTTP port `5103` tidak terputus ke HTTPS `7005`. Android memakai `network_security_config.xml` untuk cleartext lokal saat pengembangan/demo, dan `android:allowBackup="false"` untuk menjaga isolasi `siakad_local.db3`.

### Sinkronisasi Port `5103`
Jika port default diubah, sinkronkan keempat titik berikut:
1. `SiakadSederhana.API/Properties/launchSettings.json` (`http` & `http-lan`)
2. `SiakadSederhana.API/UsbForwarding.cs` (`ASPNETCORE_URLS` / `ApiOptions:Port`, default `5103`)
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
> Untuk demo check-in di luar jam slot, ubah `EnforceSameDay` atau `EnforceTimeWindow` menjadi `false` sementara lalu restart API, atau hapus `siakad.db*` agar seeder membuat ulang slot hari ini.

---

## Spesifikasi REST API (28 Endpoint)

Base URL: `http://localhost:5103` · Swagger UI: `http://localhost:5103/swagger`  
Seluruh respons menggunakan DTO (tanpa circular JSON). Error memakai format seragam `{ "message": "..." }` atau `ValidationProblemDetails`.

<details>
<summary><strong>Lihat Screenshot Live Swagger UI (28 Endpoint &amp; 13 Skema DTO)</strong></summary>

<br />
<p align="center">
  <img src="docs/images/swagger-api.png" alt="Swagger UI SiakadSederhana.API" width="100%" />
</p>

</details>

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

### Konsultasi & Check-in — 10 Endpoint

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

---

## Struktur Proyek

```text
SiakadSederhana/
├── SiakadSederhana.slnx
├── docs/images/                             # Aset visual & screenshot Swagger untuk README
├── SiakadSederhana.API/
│   ├── Controllers/                         # Dosen, Mahasiswa, Health, JadwalKonsultasi, Konsultasi
│   ├── Data/                                # SiakadDbContext, DbInitializer, Migrations/
│   ├── DTOs/                                # AkademikDtos, PerwalianDtos
│   ├── Models/                              # Dosen, Mahasiswa, JadwalKonsultasi, Konsultasi, PerwalianConstants
│   ├── Options/CheckInOptions.cs            # Konfigurasi jendela waktu & zona waktu WIB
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
│   │   └── Shared/                          # BrandLogo, HeroIllustration, ProgressRing, StatusBadge,
│   │                                        # ConnectivityBanner, CacheNoticeBanner, ApiSettingsDialog,
│   │                                        # ConfirmDialog, ToastHost, LoadingSpinner, ErrorAlert, EmptyState
│   ├── Models/                              # Dosen, Mahasiswa, PerwalianModels (incl. FormatWaktu), AppEnums, Local/
│   ├── Services/                            # ApiService, ApiResult, ApiBaseUrlProvider, NetworkStatusService,
│   │                                        # UserSessionService, AppNavigationService, LocationService,
│   │                                        # LocalDatabaseService, SyncService, ToastService,
│   │                                        # DosenService, MahasiswaService, JadwalService, KonsultasiService
│   ├── Platforms/                           # AndroidManifest, network_security_config, colors.xml, iOS, Windows
│   ├── Resources/                           # AppIcon & Splash SVG (Folio Puncak)
│   └── wwwroot/                             # index.html, app.css, js/siakad.js
│
└── SiakadSederhana.API.Tests/
    ├── ApiTestFactory.cs                    # WebApplicationFactory + SQLite in-memory (Testing)
    ├── HealthAndSchemaTests.cs              # 6 test health, Restrict, filtered unique index, seeder
    ├── DosenControllerTests.cs              # 14 test regresi UTS dosen
    ├── MahasiswaControllerTests.cs          # 15 test regresi UTS mahasiswa
    ├── JadwalKonsultasiControllerTests.cs   # 13 test jadwal konsultasi
    └── KonsultasiControllerTests.cs         # 13 test konsultasi, batal sesi berlangsung, check-in, relasi
```

---

## Pengujian

### Integration Test Otomatis (61 Test)

```powershell
dotnet test SiakadSederhana.API.Tests/SiakadSederhana.API.Tests.csproj
```

* Berjalan *in-process* menggunakan `WebApplicationFactory` dan SQLite *in-memory* (tidak menyentuh `siakad.db`).
* Hasil terverifikasi: **61/61 lulus, 0 gagal** (29 regresi UTS + 6 health/skema/seeder + 13 jadwal konsultasi + 13 konsultasi, pembatalan sesi berlangsung, dan check-in).

### Ringkasan Skenario Pengujian (T01–T26)

| ID | Cakupan Skenario | Status Verifikasi |
|---|---|---|
| **T01–T08** | Regresi CRUD Dosen & Mahasiswa (valid, email invalid, duplikat, ganti wali, hapus, `409`, `404`) | Lulus otomatis (xUnit) & manual UTS |
| **T09** | Backend mati saat aplikasi dibuka (tidak crash, tampil pesan ramah) | Lulus UTS · Verifikasi ulang saat demo perangkat |
| **T10–T11** | Dosen buat jadwal valid (`201`) & tolak jam selesai `<=` jam mulai (`400`) | Lulus otomatis (xUnit) |
| **T12** | Mahasiswa hanya melihat jadwal `Tersedia` milik dosen wali | Lulus otomatis (xUnit) |
| **T13–T14** | Mahasiswa ajukan konsultasi (`Dipesan`) & slot ganda ditolak `409 Conflict` | Lulus otomatis (xUnit) |
| **T15–T17** | Dosen setujui, tolak tanpa alasan (`400`), selesaikan sesi (`Selesai` final), & tolak batal saat sesi berlangsung (`409`) | Lulus otomatis (xUnit) |
| **T18–T19** | Permission lokasi Android diberikan (simpan koordinat) & ditolak (pesan ramah, tidak crash) | Diuji langsung di perangkat Android |
| **T20** | Check-in dua kali ditolak `409 Conflict` | Lulus otomatis (xUnit) |
| **T21–T25** | Mode offline: cache + `CacheNoticeBanner`, draft persisten pasca-restart, check-in `Pending` → `Synced`, cache kosong | Diuji langsung di perangkat Android / Windows |
| **T26** | Pesan error validasi API ditampilkan ramah di UI | Lulus otomatis (xUnit) & audit UI |

---

## Troubleshooting

| Gejala | Solusi |
|---|---|
| Status selalu **Offline** / gagal terhubung | Pastikan terminal API menampilkan `Now listening on: http://localhost:5103`. Untuk HP via Wi-Fi, jalankan `--launch-profile http-lan` lalu atur `http://<IPv4-PC>:5103` pada dialog **Server API**. |
| HP via USB tidak dapat akses API | Jalankan `adb reverse tcp:5103 tcp:5103` (USB debugging aktif) atau restart API saat kabel USB sudah terhubung. |
| Check-in ditolak karena di luar jam | Gunakan slot demo hari ini milik *Budi Santoso*, atau ubah sementara `CheckIn:EnforceTimeWindow` / `EnforceSameDay` ke `false` di `appsettings.json` lalu restart API. |
| Izin lokasi ditolak permanen di Android | Tekan tombol **Buka Pengaturan Aplikasi** pada halaman Check-in lalu aktifkan izin lokasi *Saat aplikasi digunakan*. |
| `error MSB3027` saat rebuild Windows | Tutup jendela aplikasi **SiAkademik** yang sedang terbuka lalu build ulang. |
| Reset data server | Hentikan API, hapus `SiakadSederhana.API/siakad.db*`, lalu jalankan ulang API. |
| Reset cache/draft lokal | Android: *App info → Storage → Clear storage*. Windows: hapus `siakad_local.db3` pada folder `AppDataDirectory`. |

---

## Deklarasi Penggunaan Alat AI & Integritas Akademik

Sesuai ketentuan integritas akademik mata kuliah Pemrograman Mobile, alat bantu AI digunakan secara transparan dalam perancangan dan pengembangan proyek (UTS & UAS):
* **ChatGPT:** *Brainstorming* arsitektur *client–server*, rancangan awal skema database/DTO, dan draf dokumentasi.
* **Gemini / Antigravity / OpenCode:** Asisten pemrograman untuk penyusunan spesifikasi teknis, implementasi kode C# / ASP.NET Core / Razor Blazor / CSS, penulisan integration test xUnit, audit kualitas kode/UI/keamanan/dokumentasi, serta debugging.

*(Dokumen perencanaan internal dan konfigurasi alat bantu AI lokal seperti `PRD.md`, `AGENTS.md`, dan `.agents/` dikecualikan di `.gitignore` agar repositori tetap bersih dan terfokus pada kode produksi.)*

*Seluruh kode, aturan bisnis, dan pengujian aplikasi telah ditinjau, dipahami, dan diverifikasi secara mandiri.*
