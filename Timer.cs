// Timer Fokus - widget transparan WinForms. Sintaks C# 5 agar bisa dibangun csc bawaan Windows.
using System; using System.Collections.Generic; using System.Drawing; using System.Drawing.Drawing2D;
using System.Drawing.Imaging; using System.Globalization; using System.IO; using System.Media;
using System.Runtime.InteropServices; using System.Text; using System.Windows.Forms;

public class Widget : Form {
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dst, IntPtr pos,
        ref Size size, IntPtr src, ref Point srcPos, int key, ref Blend blend, int flags);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr hIcon);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);
    [DllImport("user32.dll")] static extern bool FlashWindowEx(ref FLASHWINFO pwfi);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [StructLayout(LayoutKind.Sequential)] struct FLASHWINFO { public uint cbSize; public IntPtr hwnd; public uint dwFlags; public uint uCount; public uint dwTimeout; }
    [StructLayout(LayoutKind.Sequential, Pack = 1)] struct Blend { public byte Op, Flags, Alpha, Format; }

    // ---------- data ----------
    int focus = 25, rest = 5, style = 0, color = unchecked((int)0xFFFF9F0A), zoom = 125, tone;
    bool top = true, sound = true, card = false, autoStart = true, autoContinue = false;
    bool resting, running, ringing, settings, blink, done;
    bool editing, editRest, editFresh; string editBuf = "";
    int ringTicks;
    double left; DateTime end;
    readonly string file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TimerFokusCS.txt");
    readonly List<KeyValuePair<RectangleF, Action>> areas = new List<KeyValuePair<RectangleF, Action>>();
    float k = 1; Point grab; bool dragging;
    readonly Timer clock = new Timer();
    readonly string[] tones = FindTones();
    SoundPlayer alarm;
    ContextMenuStrip menu; ToolStripMenuItem topItem;
    NotifyIcon tray;

    public Widget() {
        Text = "Timer Fokus"; FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.Manual;
        KeyPreview = true;
        Location = new Point(100, 100);
        using (var g = Graphics.FromHwnd(IntPtr.Zero)) k = g.DpiX / 96f;
        LoadCfg(); TopMost = top; Reset();
        // pengganti tombol X / - yang dihapus: klik kanan pada widget
        menu = new ContextMenuStrip();
        topItem = new ToolStripMenuItem("Selalu di depan", null, delegate { top = !top; TopMost = top; topItem.Checked = top; Save(); });
        topItem.Checked = top;
        menu.Items.Add(new ToolStripMenuItem("Pengaturan", null, delegate { settings = true; Render(); }));
        menu.Items.Add(new ToolStripMenuItem("Reset", null, delegate { Reset(); Render(); }));
        menu.Items.Add(topItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem("Keluar", null, delegate { Close(); }));
        // ikon tray + notifikasi Windows saat waktu habis
        tray = new NotifyIcon();
        tray.Text = "Timer Fokus";
        UpdateTrayIcon();
        tray.ContextMenuStrip = menu;
        tray.Visible = true;
        tray.MouseClick += delegate(object s, MouseEventArgs me) { if (me.Button == MouseButtons.Left) ShowWidget(); };
        tray.BalloonTipClicked += delegate { ShowWidget(); };
        clock.Interval = 200; clock.Tick += delegate { Step(); }; clock.Start();
    }
    static Icon MakeIcon(Color c) {
        using (var bmp = new Bitmap(32, 32)) {
            using (var g = Graphics.FromImage(bmp)) {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, 1, 1, 30, 30);
                // jarum pakai warna aksen; kalau aksennya terang/putih pakai tinta gelap biar tetap kebaca
                Color hand = Lum(c) > 180 ? Color.FromArgb(22, 22, 24) : c;
                using (var p = new Pen(hand, 3.2f)) using (var ink = new SolidBrush(hand)) {
                    p.StartCap = p.EndCap = LineCap.Round;
                    g.DrawLine(p, 16, 16, 16, 8);
                    g.DrawLine(p, 16, 16, 22, 19);
                    g.FillEllipse(ink, 14, 14, 4, 4);
                }
            }
            IntPtr h = bmp.GetHicon();
            try { using (var tmp = Icon.FromHandle(h)) return (Icon)tmp.Clone(); }
            finally { DestroyIcon(h); }
        }
    }
    void UpdateTrayIcon() {
        var ic = MakeIcon(Color.FromArgb(color));
        try { if (Icon != null) Icon.Dispose(); Icon = (Icon)ic.Clone(); }   // ikon taskbar / Alt+Tab
        catch (Exception) { }
        if (tray == null) { ic.Dispose(); return; }
        try { var old = tray.Icon; tray.Icon = ic; if (old != null) old.Dispose(); }
        catch (Exception) { ic.Dispose(); }
    }
    void ShowWidget() {
        if (!Visible) Show();
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        if (top || ringing) SetWindowPos(Handle, (IntPtr)(-1), 0, 0, 0, 0, 0x13);
        BringToFront(); Activate();
    }
    void Notify(string title, string text) {
        if (tray == null) return;
        try { tray.ShowBalloonTip(8000, title, text, ToolTipIcon.Warning); } catch (Exception) { }
    }
    void NotifyPhase() {
        if (done) Notify("Sesi selesai!", "Istirahat selesai. Tekan Play buat mulai fokus lagi.");
        else if (resting) Notify("Waktunya Istirahat!", "Sesi fokus selesai. Istirahat " + rest + " menit.");
        else Notify("Waktunya Fokus!", "Istirahat selesai. Mulai fokus " + focus + " menit.");
    }
    // bener-bener paksa widget ke paling depan & ambil fokus walau app lain lagi aktif
    void ForceFront() {
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        SetWindowPos(Handle, (IntPtr)(-1), 0, 0, 0, 0, 0x13);
        IntPtr fg = GetForegroundWindow(); uint pid;
        uint fgThread = fg == IntPtr.Zero ? 0 : GetWindowThreadProcessId(fg, out pid);
        uint me = GetCurrentThreadId();
        if (fgThread != 0 && fgThread != me) AttachThreadInput(me, fgThread, true);
        SetForegroundWindow(Handle); BringToFront(); Activate();
        if (fgThread != 0 && fgThread != me) AttachThreadInput(me, fgThread, false);
    }
    // kedipkan tombol taskbar juga (kalau toast Windows lagi di-suppress)
    void FlashTaskbar() {
        try {
            var f = new FLASHWINFO();
            f.cbSize = (uint)Marshal.SizeOf(typeof(FLASHWINFO)); f.hwnd = Handle;
            f.dwFlags = 0x0C | 0x03; f.uCount = 0; f.dwTimeout = 0;   // FLASHW_ALL | FLASHW_TIMERNOFG
            FlashWindowEx(ref f);
        } catch (Exception) { }
    }

    protected override CreateParams CreateParams { get {
        var p = base.CreateParams;
        p.ExStyle |= 0x80000;   // WS_EX_LAYERED: transparansi per piksel
        p.Style |= 0x20000;     // bisa minimize dari taskbar
        return p; } }

    void LoadCfg() {
        try {
            var v = File.ReadAllText(file).Split(',');
            focus = int.Parse(v[0]); rest = int.Parse(v[1]); style = int.Parse(v[2]); color = int.Parse(v[3]);
            top = v[4] == "True"; sound = v[5] == "True"; card = v[6] == "True";
            var pos = new Point(int.Parse(v[7]), int.Parse(v[8]));
            foreach (var s in Screen.AllScreens) if (s.WorkingArea.Contains(pos)) Location = pos;
            if (v.Length > 9) zoom = Math.Max(60, Math.Min(240, int.Parse(v[9])));
            if (v.Length > 10) tone = int.Parse(v[10]);
            if (v.Length > 11) autoStart = v[11] == "True";
            if (v.Length > 12) autoContinue = v[12] == "True";
        } catch (Exception) { /* belum ada file / rusak: pakai default */ }
        tone = ((tone % ToneCount) + ToneCount) % ToneCount;
        ApplyAutoStart();
    }
    void Save() {
        var p = WindowState == FormWindowState.Normal ? Location : RestoreBounds.Location;
        try { File.WriteAllText(file, string.Join(",", new object[] { focus, rest, style, color, top, sound, card, p.X, p.Y, zoom, tone, autoStart, autoContinue })); }
        catch (IOException) { }
    }
    // auto-start: tulis/hapus entri di registry HKCU Run (tidak butuh admin)
    void ApplyAutoStart() {
        try {
            using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true)) {
                if (key == null) return;
                if (autoStart) key.SetValue("TimerFokus", "\"" + Application.ExecutablePath + "\"");
                else if (key.GetValue("TimerFokus") != null) key.DeleteValue("TimerFokus", false);
            }
        } catch (Exception) { }
    }

    // ---------- logika ----------
    int Total { get { return (resting ? rest : focus) * 60; } }
    // Nada alarm asli bawaan Windows (Alarm01..10.wav di C:\Windows\Media), bukan beep datar.
    static string[] FindTones() {
        try {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Media");
            var files = Directory.GetFiles(dir, "Alarm*.wav");
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            if (files.Length > 0) return files;
        } catch (Exception) { }
        return new string[0];
    }
    int ToneCount { get { return tones.Length > 0 ? tones.Length : 1; } }
    string ToneName() { return tones.Length > 0 ? Path.GetFileNameWithoutExtension(tones[tone]) : "Bawaan"; }
    // cadangan kalau file suara Windows tidak ketemu: melodi bel 4 nada (bukan beep datar)
    static Stream MakeAlarm() {
        int rate = 44100; double step = 0.22;
        double[] hz = { 1318.5, 1661.2, 1975.5, 2637.0, 1975.5, 1661.2, 1318.5, 0 };
        int per = (int)(rate * step), total = per * hz.Length;
        var ms = new MemoryStream(); var bw = new BinaryWriter(ms);
        bw.Write(Encoding.ASCII.GetBytes("RIFF")); bw.Write(36 + total * 2);
        bw.Write(Encoding.ASCII.GetBytes("WAVEfmt ")); bw.Write(16); bw.Write((short)1); bw.Write((short)1);
        bw.Write(rate); bw.Write(rate * 2); bw.Write((short)2); bw.Write((short)16);
        bw.Write(Encoding.ASCII.GetBytes("data")); bw.Write(total * 2);
        for (int i = 0; i < total; i++) {
            int n = i / per, idx = i % per; double f = hz[n];
            double v = 0;
            if (f > 0) {
                double t = idx / (double)rate, w = 2 * Math.PI * f * t;
                double env = Math.Min(1.0, t / 0.008) * Math.Exp(-t * 5.0);
                v = (Math.Sin(w) + 0.35 * Math.Sin(2 * w) + 0.12 * Math.Sin(3 * w)) * env * 13000;
            }
            bw.Write((short)v);
        }
        bw.Flush(); ms.Position = 0; return ms;
    }
    SoundPlayer Player() {
        if (alarm == null) {
            try { alarm = tones.Length > 0 ? new SoundPlayer(tones[tone]) : new SoundPlayer(MakeAlarm()); }
            catch (Exception) { try { alarm = new SoundPlayer(MakeAlarm()); } catch (Exception) { alarm = null; } }
        }
        return alarm;
    }
    void StartAlarm() {
        if (!sound) return;
        var p = Player();
        if (p != null) { try { p.PlayLooping(); } catch (Exception) { } }
    }
    void StopAlarm() { if (alarm != null) { try { alarm.Stop(); } catch (Exception) { } } TopMost = top; }
    void CycleTone() {
        tone = (tone + 1) % ToneCount;
        StopAlarm(); if (alarm != null) { try { alarm.Dispose(); } catch (Exception) { } } alarm = null;
        var p = Player();
        if (p != null) { try { if (ringing) p.PlayLooping(); else p.Play(); } catch (Exception) { } }  // dengar dulu
    }
    void Reset() { StopAlarm(); running = ringing = false; blink = false; done = false; left = Total; }
    void Play() {
        if (ringing) {
            ringing = false; blink = false; StopAlarm();
            if (running) return;   // "Lanjut otomatis": fase berikutnya sudah jalan, klik cuma matiin alarm
        }
        done = false;
        running = !running;
        if (running) end = DateTime.UtcNow.AddSeconds(left);
    }
    // waktu habis: ganti fase, bunyikan alarm; kalau "Lanjut otomatis" ON fase berikutnya langsung jalan
    // kecuali istirahat yang habis: sesi selesai, timer berhenti nunggu Play
    void FinishPhase() {
        bool wasRest = resting;
        resting = !resting; Reset(); ringing = true; ringTicks = 0; blink = true; settings = false;
        done = wasRest;
        if (autoContinue && !done) { running = true; end = DateTime.UtcNow.AddSeconds(left); }
        StartAlarm();
        NotifyPhase();
        TopMost = true;
        ForceFront();
        FlashTaskbar();
    }
    void Step() {
        if (ringing) {
            ringTicks++;
            if (ringTicks >= 50) {   // alarm bunyi 10 detik lalu berhenti sendiri; fase baru tetap jalan
                ringing = false; blink = false; StopAlarm(); Render(); return;
            }
            if (running) {   // auto-lanjut: fase baru tetap dihitung walau alarm belum dimatiin
                left = Math.Max(0, (end - DateTime.UtcNow).TotalSeconds);
                if (left <= 0) { FinishPhase(); Render(); return; }
            }
            blink = (ringTicks / 3) % 2 == 0;   // kedip tiap ~0.6 detik
            if (ringTicks % 5 == 0) {           // tiap detik: jendela tetap paling atas
                if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
                SetWindowPos(Handle, (IntPtr)(-1), 0, 0, 0, 0, 0x13);
                BringToFront();
            }
            if (ringTicks % 15 == 0) ForceFront();               // tiap 3 detik: rebut fokus dari app lain
            if (sound && ringTicks % 50 == 0) StartAlarm();      // tiap 10 detik: ulang suara jaga-jaga putus
            if (ringTicks % 100 == 0) NotifyPhase();              // tiap 20 detik: toast muncul lagi
            Render();
            return;
        }
        if (!running) return;
        left = Math.Max(0, (end - DateTime.UtcNow).TotalSeconds);
        if (left <= 0) FinishPhase();
        Render();
    }

    // ---------- alat gambar ----------
    static GraphicsPath Round(RectangleF r, float rad) {
        var p = new GraphicsPath(); float d = rad * 2;
        p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure(); return p;
    }
    static void Box(Graphics g, Color c, RectangleF r, float rad) {
        using (var b = new SolidBrush(c)) using (var p = Round(r, rad)) g.FillPath(b, p);
    }
    // kontras otomatis: kalau warna aksen terang (mis. putih) pakai tinta gelap, kalau gelap pakai putih
    static int Lum(Color c) { return (299 * c.R + 587 * c.G + 114 * c.B) / 1000; }
    static Color Ink(Color bg) { return Lum(bg) > 150 ? Color.FromArgb(22, 22, 24) : Color.White; }
    static Color Knob(Color bg) { return Lum(bg) > 200 ? Color.FromArgb(22, 22, 24) : Color.White; }
    // teks sebagai path supaya halus di latar transparan; x = tengah, atau kiri bila center=false
    static void Label(Graphics g, string s, float x, float y, float size, Color c, float gap, bool center, FontStyle fs = FontStyle.Regular, bool shadow = true) {
        using (var f = new Font("Segoe UI", size, fs, GraphicsUnit.Pixel))
        using (var path = new GraphicsPath()) {
            var fmt = new StringFormat(StringFormat.GenericTypographic);
            fmt.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
            var w = new float[s.Length]; float total = -gap;
            for (int i = 0; i < s.Length; i++) { w[i] = g.MeasureString(s[i].ToString(), f, PointF.Empty, fmt).Width + gap; total += w[i]; }
            float px = center ? x - total / 2 : x;
            for (int i = 0; i < s.Length; i++) {
                path.AddString(s[i].ToString(), f.FontFamily, (int)fs, size, new PointF(px, y - size * 0.68f), fmt);
                px += w[i];
            }
            if (shadow) using (var m = new Matrix(1, 0, 0, 1, 1, 1)) using (var sh = (GraphicsPath)path.Clone()) {
                sh.Transform(m); using (var b = new SolidBrush(Color.FromArgb(140, 0, 0, 0))) g.FillPath(b, sh);
            }
            using (var b = new SolidBrush(c)) g.FillPath(b, path);
        }
    }
    // ikon vektor bawaan Windows (Segoe MDL2 Assets), dipusatkan di cx,cy
    static void Glyph(Graphics g, string ch, float cx, float cy, float size, Color c) {
        using (var f = new Font("Segoe MDL2 Assets", size, FontStyle.Regular, GraphicsUnit.Pixel))
        using (var path = new GraphicsPath()) {
            var fmt = new StringFormat(StringFormat.GenericTypographic);
            path.AddString(ch, f.FontFamily, 0, size, new PointF(0, 0), fmt);
            var b = path.GetBounds();
            using (var m = new Matrix()) { m.Translate(cx - (b.X + b.Width / 2), cy - (b.Y + b.Height / 2)); path.Transform(m); }
            using (var br = new SolidBrush(c)) g.FillPath(br, path);
        }
    }
    void Hit(RectangleF r, Action a) { areas.Add(new KeyValuePair<RectangleF, Action>(r, a)); }

    void Btn(Graphics g, float x, float y, float r, string kind, Action act, Color bg, Color fg) {
        Hit(new RectangleF(x - r, y - r, r * 2, r * 2), act);
        using (var b = new SolidBrush(bg)) g.FillEllipse(b, x - r, y - r, r * 2, r * 2);
        using (var pen = new Pen(fg, 1.8f)) using (var ink = new SolidBrush(fg)) {
            pen.StartCap = pen.EndCap = LineCap.Round; pen.LineJoin = LineJoin.Round;
            if (kind == "play") g.DrawPolygon(pen, new[] { new PointF(x-3, y-6), new PointF(x+6, y), new PointF(x-3, y+6) });
            else if (kind == "pause") { g.DrawLine(pen, x-3, y-5, x-3, y+5); g.DrawLine(pen, x+3, y-5, x+3, y+5); }
            else if (kind == "reset") {
                g.DrawArc(pen, x-6, y-5, 12, 12, -20, 290);
                g.FillPolygon(ink, new[] { new PointF(x+4, y-5), new PointF(x-0.5f, y-8), new PointF(x-0.5f, y-2) });
            }
            else if (kind == "set") for (int d = -6; d <= 6; d += 6) g.FillEllipse(ink, x+d-2, y-2, 4, 4);
        }
    }

    // ---------- halaman utama ----------
    void DrawMain(Graphics g, Size s) {
        var ac = Color.FromArgb(color); var dark = Color.FromArgb(215, 28, 28, 30);
        int sec = (int)Math.Ceiling(left); string time = (sec / 60).ToString("00") + ":" + (sec % 60).ToString("00");
        float ratio = (float)(left / Total);
        string name = ringing ? (done ? "Selesai!" : "Istirahat!") : resting ? "Istirahat" : "Fokus";
        string play = (running && !ringing) ? "pause" : "play";
        bool hot = ringing && blink;
        // tanpa latar: saat alarm elemen aksen & angka waktu saling tukar warna tiap kedipan
        Color accentNow = hot ? Color.White : ac;
        Color timeNow = hot ? ac : Color.White;
        Color trackNow = hot ? Color.FromArgb(90, 255, 255, 255) : Color.FromArgb(50, 255, 255, 255);
        if (style == 2) {   // pill: 280 x 70, kapsul gelap flat, satu aksen (tombol play)
            float w = s.Width, h = s.Height, cy = 26f;
            using (var path = Round(new RectangleF(0, 0, w, h), h / 2)) {
                using (var b = new SolidBrush(Color.FromArgb(27, 27, 31))) g.FillPath(b, path);
                using (var p = new Pen(Color.FromArgb(48, 48, 56), 1)) g.DrawPath(p, path);
            }
            // garis progress: di bawah konten tapi terangkat dari dasar
            Box(g, Color.FromArgb(34, 255, 255, 255), new RectangleF(20, 46, 240, 3), 1.5f);
            if (ratio > 0.005f) Box(g, accentNow, new RectangleF(20, 46, Math.Max(7f, 240 * ratio), 3), 1.5f);
            // tombol play bulat aksen + ikon solid
            Color ink = Ink(accentNow);
            using (var b = new SolidBrush(accentNow)) g.FillEllipse(b, 36 - 16, cy - 16, 32, 32);
            Hit(new RectangleF(20, cy - 16, 32, 32), Play);
            if (play == "pause") {
                using (var pen = new Pen(ink, 3.4f)) {
                    pen.StartCap = pen.EndCap = LineCap.Round;
                    g.DrawLine(pen, 36 - 3.2f, cy - 5.2f, 36 - 3.2f, cy + 5.2f);
                    g.DrawLine(pen, 36 + 3.2f, cy - 5.2f, 36 + 3.2f, cy + 5.2f);
                }
            } else {
                var pts = new[] { new PointF(36 - 3.6f, cy - 6.2f), new PointF(36 + 6.4f, cy), new PointF(36 - 3.6f, cy + 6.2f) };
                using (var pen = new Pen(ink, 2f)) {
                    pen.LineJoin = LineJoin.Round;
                    using (var ib = new SolidBrush(ink)) g.FillPolygon(ib, pts);
                    g.DrawPolygon(pen, pts);
                }
            }
            // waktu (tegas) + status fase (netral, kecuali saat alarm ikut berkedip)
            Label(g, time, 64, cy, 22, timeNow, 0.5f, false, FontStyle.Bold, false);
            Label(g, name.ToUpper(), 132, cy, 9.5f, ringing ? accentNow : Color.FromArgb(154, 154, 165), 1.2f, false, FontStyle.Bold, false);
            // ikon reset & pengaturan
            Color ic = Color.FromArgb(166, 166, 176);
            Glyph(g, "\uE72C", 226, cy, 16, ic);
            Hit(new RectangleF(226 - 15, cy - 15, 30, 30), Reset);
            Glyph(g, "\uE712", 256, cy, 18, ic);
            Hit(new RectangleF(256 - 15, cy - 15, 30, 30), delegate { settings = true; });
            return;
        }
        // Gaya Angka & Cincin: latar tidak pernah dipaksa saat alarm, cuma ikut "Latar kartu"
        if (card) Box(g, Color.FromArgb(28, 28, 30), new RectangleF(0, 0, s.Width, s.Height), 22);
        else Box(g, Color.FromArgb(1, 0, 0, 0), new RectangleF(20, 8, s.Width - 40, s.Height - 50), 20);   // area geser tak terlihat
        float cx = s.Width / 2f;
        if (style == 0) {
            // status fase: besar, tebal, rapat biar jelas kebaca
            Label(g, name.ToUpper(), cx, 31, 17, accentNow, 2, true, FontStyle.Bold);
            Label(g, time, cx, 66, 46, timeNow, 5, true);
            Box(g, trackNow, new RectangleF(35, 99, 150, 3), 1.5f);
            if (ratio > 0.02f) Box(g, accentNow, new RectangleF(35, 99, 150 * ratio, 3), 1.5f);
        } else {
            using (var p = new Pen(trackNow, 6)) g.DrawEllipse(p, 44, 14, 112, 112);
            using (var p = new Pen(accentNow, 6)) { p.StartCap = p.EndCap = LineCap.Round; if (ratio > 0) g.DrawArc(p, 44, 14, 112, 112, -90, 360 * ratio); }
            Label(g, time, cx, 64, 28, timeNow, 1, true);
            Label(g, name.ToUpper(), cx, 90, 13.5f, accentNow, 1, true, FontStyle.Bold);
        }
        // tombol X dan - sengaja dihapus; keluar lewat klik kanan atau menu Pengaturan
        float y = s.Height - 22, r = 17;
        float x0 = s.Width / 2f - 42, gap = 42;
        Btn(g, x0, y, r, play, Play, dark, Color.White); x0 += gap;
        Btn(g, x0, y, r, "reset", Reset, dark, Color.White);
        Btn(g, x0 + gap, y, r, "set", delegate { settings = true; }, dark, Color.White);
    }

    // ---------- halaman pengaturan (digambar sendiri, tanpa kontrol bawaan) ----------
    void Chip(Graphics g, string text, RectangleF r, Color bg, Color fg, Action a) {
        Box(g, bg, r, 8); Label(g, text, r.X + r.Width / 2, r.Y + r.Height / 2, 13, fg, 0, true); Hit(r, a);
    }
    void DrawSettings(Graphics g, Size s) {
        var ac = Color.FromArgb(color); var field = Color.FromArgb(44, 44, 46);
        Box(g, Color.FromArgb(28, 28, 30), new RectangleF(0, 0, s.Width, s.Height), 18);
        string[] rows = { "Fokus (menit)", "Istirahat (menit)", "Gaya", "Warna", "Latar kartu", "Selalu di depan", "Suara alarm", "Mulai otomatis", "Lanjut otomatis", "Nada alarm", "Ukuran widget" };
        for (int i = 0; i < rows.Length; i++) Label(g, rows[i], 18, 32 + i * 38, 13, Color.White, 0, false);
        for (int i = 0; i < 2; i++) {
            bool f = i == 0; float y = 18 + i * 38;
            Chip(g, "−", new RectangleF(150, y, 28, 28), field, Color.White, delegate { Minutes(f, -1); });
            var nr = new RectangleF(180, y, 52, 28);
            bool act = editing && editRest == !f;
            if (act) Box(g, Color.FromArgb(66, 66, 70), nr, 8);   // angka sedang diketik
            string txt = act ? (editBuf.Length == 0 ? "|" : editBuf + "|") : (f ? focus : rest).ToString();
            Label(g, txt, 206, y + 14, 14, act ? ac : Color.White, 0, true);
            Hit(nr, delegate { BeginEdit(!f); });                 // klik angka = ketik langsung
            Chip(g, "+", new RectangleF(234, y, 28, 28), field, Color.White, delegate { Minutes(f, 1); });
        }
        string[] names = { "Angka", "Cincin", "Pill" };
        Chip(g, names[style] + "  ›", new RectangleF(150, 94, 112, 28), field, Color.White, delegate { style = (style + 1) % 3; });
        uint[] colors = { 0xFFFF9F0A, 0xFF35C2FF, 0xFF4ADE80, 0xFFFF6FAE };
        for (int i = 0; i < colors.Length; i++) {
            int c = unchecked((int)colors[i]); var r = new RectangleF(150 + i * 23, 137, 18, 18);
            Box(g, Color.FromArgb(c), r, 9); Hit(r, delegate { color = c; UpdateTrayIcon(); });
        }
        Chip(g, "+", new RectangleF(242, 136, 20, 20), field, Color.White, delegate {
            using (var d = new ColorDialog()) if (d.ShowDialog(this) == DialogResult.OK) { color = d.Color.ToArgb(); UpdateTrayIcon(); } });
        bool[] on = { card, top, sound, autoStart, autoContinue };
        Action[] flip = { delegate { card = !card; }, delegate { top = !top; TopMost = top; }, delegate { sound = !sound; if (!sound && !ringing) StopAlarm(); }, delegate { autoStart = !autoStart; ApplyAutoStart(); }, delegate { autoContinue = !autoContinue; } };
        for (int i = 0; i < 5; i++) {
            var r = new RectangleF(222, 174 + i * 38, 40, 22);
            Box(g, on[i] ? ac : field, r, 11);
            using (var kb = new SolidBrush(on[i] ? Knob(ac) : Color.White)) g.FillEllipse(kb, r.X + (on[i] ? 20 : 2), r.Y + 2, 18, 18);
            Hit(r, flip[i]);
        }
        // baris nada alarm: klik untuk ganti & dengar contohnya
        float ty = 18 + 9 * 38;
        Chip(g, ToneName() + "  ›", new RectangleF(150, ty, 112, 28), field, Color.White, delegate { CycleTone(); });
        // baris ukuran widget (persen)
        float zy = 18 + 10 * 38;
        Chip(g, "−", new RectangleF(150, zy, 28, 28), field, Color.White, delegate { Zoom(-10); });
        Label(g, zoom + "%", 206, zy + 14, 14, Color.White, 0, true);
        Chip(g, "+", new RectangleF(234, zy, 28, 28), field, Color.White, delegate { Zoom(10); });
        Chip(g, "Keluar", new RectangleF(18, 440, 112, 30), field, Color.White, delegate { Close(); });
        Chip(g, "Selesai", new RectangleF(150, 440, 112, 30), ac, Ink(ac), delegate { settings = false; if (!ringing) StopAlarm(); Save(); });
    }
    // ---------- edit menit langsung: klik angka lalu ketik, Enter simpan, Esc batal ----------
    void BeginEdit(bool isRest) {
        editing = true; editRest = isRest; editFresh = true;
        editBuf = (isRest ? rest : focus).ToString();
        Activate(); Focus();
    }
    void CommitEdit() {
        if (!editing) return;
        editing = false;
        int v;
        if (int.TryParse(editBuf, out v)) {
            v = Math.Max(1, Math.Min(600, v));
            if (editRest) rest = v; else focus = v;
            if (!editRest != resting) Reset();   // sesi yang sedang tampil diubah
        }
    }
    protected override void OnKeyPress(KeyPressEventArgs e) {
        if (settings && editing) {
            if (char.IsDigit(e.KeyChar) && editBuf.Length < 3) {
                if (editFresh) { editBuf = ""; editFresh = false; }
                if (!(editBuf.Length == 0 && e.KeyChar == '0')) editBuf += e.KeyChar;
                e.Handled = true; Render(); return;
            }
            if (e.KeyChar == '\b') {
                if (editFresh) { editBuf = ""; editFresh = false; }
                else if (editBuf.Length > 0) editBuf = editBuf.Substring(0, editBuf.Length - 1);
                e.Handled = true; Render(); return;
            }
        }
        base.OnKeyPress(e);
    }
    protected override void OnKeyDown(KeyEventArgs e) {
        if (settings && editing) {
            if (e.KeyCode == Keys.Enter) { CommitEdit(); e.Handled = e.SuppressKeyPress = true; Render(); return; }
            if (e.KeyCode == Keys.Escape) { editing = false; e.Handled = e.SuppressKeyPress = true; Render(); return; }
        }
        base.OnKeyDown(e);
    }
    void Zoom(int d) { zoom = Math.Max(60, Math.Min(240, zoom + d)); }
    float ZoomFactor { get { return k * zoom / 100f; } }
    // halaman pengaturan tidak ikut di-zoom, cuma DPI layar
    float ActiveScale { get { return settings ? k : ZoomFactor; } }
    PointF Logical(MouseEventArgs e) { var z = ActiveScale; return new PointF(e.X / z, e.Y / z); }
    void Minutes(bool isFocus, int d) {
        if (isFocus) focus = Math.Max(1, Math.Min(600, focus + d)); else rest = Math.Max(1, Math.Min(600, rest + d));
        if (isFocus != resting) Reset();   // sesi yang diubah sedang tampil
    }

    // ---------- tampilkan ----------
    public Bitmap Draw() {
        var s = settings ? new Size(280, 488) : style == 0 ? new Size(220, 154) : style == 1 ? new Size(200, 184) : new Size(280, 70);
        float z = ActiveScale;
        var bmp = new Bitmap((int)Math.Round(s.Width * z), (int)Math.Round(s.Height * z), PixelFormat.Format32bppPArgb);
        areas.Clear();
        using (var g = Graphics.FromImage(bmp)) {
            g.SmoothingMode = SmoothingMode.AntiAlias; g.ScaleTransform(z, z);
            if (settings) DrawSettings(g, s); else DrawMain(g, s);
        }
        return bmp;
    }
    void Render() {
        if (!IsHandleCreated || WindowState == FormWindowState.Minimized) return;
        using (var bmp = Draw()) {
            IntPtr screen = GetDC(IntPtr.Zero), mem = CreateCompatibleDC(screen);
            IntPtr hbmp = bmp.GetHbitmap(Color.FromArgb(0)), old = SelectObject(mem, hbmp);
            var size = bmp.Size; var zero = Point.Empty;
            var blend = new Blend { Alpha = 255, Format = 1 };
            ClientSize = size;
            UpdateLayeredWindow(Handle, screen, IntPtr.Zero, ref size, mem, ref zero, 0, ref blend, 2);
            SelectObject(mem, old); DeleteObject(hbmp); DeleteDC(mem); ReleaseDC(IntPtr.Zero, screen);
        }
    }

    // ---------- mouse ----------
    public bool ClickAt(PointF p) {
        for (int i = areas.Count - 1; i >= 0; i--)
            if (areas[i].Key.Contains(p)) { CommitEdit(); areas[i].Value(); Render(); return true; }
        if (editing) { CommitEdit(); Render(); }
        return false;
    }
    protected override void OnShown(EventArgs e) { base.OnShown(e); Render(); }
    protected override void OnResize(EventArgs e) { base.OnResize(e); if (Visible) Render(); }
    protected override void OnMouseDown(MouseEventArgs e) {
        if (e.Button == MouseButtons.Right) { menu.Show(Cursor.Position); return; }
        if (e.Button != MouseButtons.Left || ClickAt(Logical(e))) return;
        dragging = true; grab = e.Location;
    }
    protected override void OnMouseMove(MouseEventArgs e) {
        if (dragging) Location = new Point(Cursor.Position.X - grab.X, Cursor.Position.Y - grab.Y);
    }
    protected override void OnMouseUp(MouseEventArgs e) { if (dragging) { dragging = false; Save(); } }
    protected override void OnMouseWheel(MouseEventArgs e) {
        var p = Logical(e); float x = p.X, y = p.Y;
        if (!settings || x < 150 || y > 90) return;
        if (editing) CommitEdit();
        Minutes(y < 52, e.Delta > 0 ? 5 : -5); Render();   // scroll = loncat 5 menit
    }
    protected override void OnFormClosing(FormClosingEventArgs e) { CommitEdit(); StopAlarm(); Save(); base.OnFormClosing(e); }
    protected override void OnFormClosed(FormClosedEventArgs e) { if (tray != null) { tray.Visible = false; tray.Dispose(); } base.OnFormClosed(e); }

    [STAThread] static void Main() {
        SetProcessDPIAware(); Application.EnableVisualStyles(); Application.Run(new Widget());
    }
}
