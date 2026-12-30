# TimerFokus

Widget timer **Fokus / Istirahat** untuk Windows — WinForms C# (.NET Framework 4.0), semua UI digambar manual (tanpa kontrol bawaan), transparan per-pixel, dan selalu di depan.

## Tampilan

![Tampilan TimerFokus](docs/demo.png)

*Render langsung dari aplikasi: gaya Pill (sedang jalan), Angka, Cincin (fase Istirahat), dan halaman Pengaturan.*

## Fitur

- **3 gaya tampilan**: Angka, Cincin, dan Pill (flat, minimalis, transparan/opsional latar kartu).
- **Siklus Fokus → Istirahat → Selesai**: saat fokus habis alarm bunyi dan pindah ke Istirahat (opsional langsung jalan dengan "Lanjut otomatis"); saat istirahat habis sesi **selesai** — alarm bunyi "Selesai!" lalu timer berhenti di Fokus penuh menunggu klik Play. Alarm selalu berhenti sendiri setelah 10 detik.
- **Alarm**: nada Windows asli (`C:\Windows\Media\Alarm*.wav`, bisa diganti-ganti), looping, plus kedip visual, jendela dipaksa ke depan, flash taskbar, dan toast notifikasi.
- **Kontrol**:
  - Klik kiri tombol bulat = Play / Pause (saat alarm = matikan alarm).
  - Reset = ulang fase yang sedang tampil.
  - Pengaturan = buka halaman setelan.
  - Klik kanan widget / tray icon = menu `Pengaturan`, `Reset`, `Selalu di depan`, `Keluar`.
- **Pengaturan**: durasi fokus & istirahat (bisa diketik langsung di angkanya), gaya, warna aksen (4 preset + color picker), latar kartu, selalu di depan, suara alarm, mulai otomatis (registry `HKCU\...\Run`), lanjut otomatis, nada alarm, ukuran widget 60–240%.
- **Tray icon** jam bulat **putih** dengan jarum warna aksen; klik kiri untuk menampilkan widget. EXE dan jendela punya ikon jam yang sama (multi-ukuran 16–256px), warna jarumnya ikut warna aksen.
- **Mulai otomatis** default ON: aplikasi mendaftarkan diri ke startup Windows (`HKCU\Software\Microsoft\Windows\CurrentVersion\Run` → `TimerFokus` = path exe) dan memperbarui path tiap kali dijalankan (kalau folder exe dipindah, jalankan sekali lagi). Bisa dimatikan di Pengaturan.
- **Zoom** hanya berlaku ke widget utama, halaman Pengaturan tetap ukuran logis.
- **Kontras otomatis**: warna aksen terang (mis. putih) otomatis membuat teks/tombol jadi gelap.

## Build

Butuh `csc.exe` dari .NET Framework 4.0 (sudah ada di Windows 10/11).

```bat
build.bat
```

atau manual:

```bat
%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /target:winexe /optimize /win32icon:TimerFokus.ico /out:TimerFokus.exe Timer.cs
```

## Konfigurasi

Disimpan otomatis di `%APPDATA%\TimerFokusCS.txt` dengan format CSV berurutan:

```
focus, rest, style, color, top, sound, card, x, y, zoom, tone, autoStart, autoContinue
```

- `style`: `0` Angka, `1` Cincin, `2` Pill
- `color`: ARGB integer (mis. `-24822` = `0xFFFF9F0A` oranye)
- `tone`: indeks nada alarm

## File

- `Timer.cs` — seluruh kode aplikasi (satu file, C# 5).
- `TimerFokus.ico` — ikon aplikasi (multi-ukuran, dipakai di EXE dan jendela).
- `build.bat` — script build cepat.
- `TimerFokus.exe` — hasil build siap jalan.
