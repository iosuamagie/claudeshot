// claudeshot: PrtSc -> select an area -> toolbar: copy path / copy image / save as / pin.
// C# 5 only: it is compiled with the csc.exe that ships with Windows (.NET Framework 4).
using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

enum Shot { Path, Image, SaveAs, Pin }

static class Program
{
    public const string Folder = @"D:\Claude-Projects\claude-screenshots";

    [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr value);
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

    [STAThread]
    static int Main(string[] args)
    {
        // Without DPI awareness Windows scales the capture and the selection lands in the wrong place.
        try { SetProcessDpiAwarenessContext(new IntPtr(-4)); } // per-monitor v2
        catch (EntryPointNotFoundException) { SetProcessDPIAware(); }

        if (args.Length > 0 && args[0] == "--selftest") return SelfTest();

        bool first;
        using (new Mutex(true, "claudeshot-single-instance", out first))
        {
            if (!first) return 0;
            Application.EnableVisualStyles();
            Application.Run(new TrayApp());
        }
        return 0;
    }

    public static string NewName() { return DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss_fff") + ".png"; }

    public static string Save(Bitmap bmp)
    {
        Directory.CreateDirectory(Folder);
        string path = Path.Combine(Folder, NewName());
        bmp.Save(path, ImageFormat.Png);
        return path;
    }

    // Retries if another app holds the clipboard.
    public static void CopyText(string text) { Clipboard.SetDataObject(text, true, 10, 100); }
    public static void CopyImage(Bitmap bmp) { Clipboard.SetDataObject(new Bitmap(bmp), true, 10, 100); }

    // Run: (Start-Process .\claudeshot.exe --selftest -Wait -PassThru).ExitCode -> 0 = OK. Overwrites the clipboard.
    static int SelfTest()
    {
        var b = new Rectangle(0, 0, 100, 100);
        // new selection dragged up-left from (50,40) to (10,20)
        if (Overlay.Apply(Overlay.R | Overlay.B, new Rectangle(50, 40, 0, 0), -40, -20, b) != new Rectangle(10, 20, 40, 20)) return 1;
        // moving stops at the screen edge
        if (Overlay.Apply(Overlay.MOVE, new Rectangle(80, 80, 10, 10), 50, 50, b) != new Rectangle(90, 90, 10, 10)) return 2;
        // dragging the left edge past the right edge flips the rectangle
        if (Overlay.Apply(Overlay.L, new Rectangle(10, 10, 20, 20), 30, 0, b) != new Rectangle(30, 10, 10, 20)) return 3;
        // every toolbar button is hit at its own centre, at 100% and 150% scaling; the bar padding hits nothing
        foreach (float s in new[] { 1f, 1.5f })
        {
            var bar = new Rectangle(new Point(200, 300), Overlay.BarSize(s));
            for (int i = 0; i < 5; i++)
            {
                Rectangle r = Overlay.BarButton(bar, i, s);
                if (!bar.Contains(r) || Overlay.BarHit(bar, new Point(r.X + r.Width / 2, r.Y + r.Height / 2), s) != i) return 10 + i;
            }
            if (Overlay.BarHit(bar, new Point(bar.X + 1, bar.Y + 1), s) != -1) return 15;
        }
        var sel = new Rectangle(10, 10, 50, 50);
        if (Overlay.HitTest(sel, new Point(11, 9), 6) != (Overlay.L | Overlay.T)) return 4;
        if (Overlay.HitTest(sel, new Point(35, 35), 6) != Overlay.MOVE) return 5;
        if (Overlay.HitTest(sel, new Point(90, 90), 6) != 0) return 6;

        using (var bmp = new Bitmap(4, 4))
        {
            string path = Save(bmp);
            if (!File.Exists(path)) return 7;
            CopyText(path);
            if (Clipboard.GetText() != path) return 8;
            CopyImage(bmp);
            if (!Clipboard.ContainsImage()) return 9;
            File.Delete(path);
        }
        using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("claudeshot.ico"))
        using (new Icon(s, 16, 16)) { } // icon resource is embedded and loads
        return 0;
    }
}

class TrayApp : Form
{
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hWnd, int id, uint mods, uint vk);
    const int WM_HOTKEY = 0x0312, MOD_NOREPEAT = 0x4000, VK_SNAPSHOT = 0x2C;

    readonly NotifyIcon tray = new NotifyIcon();
    bool busy;
    Overlay current; // the open selection screen, if any

    public TrayApp()
    {
        ShowInTaskbar = false;
        var menu = new ContextMenuStrip();
        menu.Items.Add("Fă un screenshot (PrtSc)", null, delegate { TakeShot(); });
        menu.Items.Add("Deschide folderul", null, delegate
        {
            Directory.CreateDirectory(Program.Folder);
            Process.Start(Program.Folder);
        });
        menu.Items.Add("Ieșire", null, delegate { tray.Visible = false; Application.Exit(); });
        using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("claudeshot.ico"))
            tray.Icon = new Icon(s, SystemInformation.SmallIconSize);
        tray.Text = "claudeshot (PrtSc)";
        tray.ContextMenuStrip = menu;
        tray.Visible = true;
    }

    // Never show this window; it only exists to receive the hotkey message.
    protected override void SetVisibleCore(bool value)
    {
        if (!IsHandleCreated) CreateHandle();
        base.SetVisibleCore(false);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        if (!RegisterHotKey(Handle, 1, MOD_NOREPEAT, VK_SNAPSHOT))
            MessageBox.Show("Tasta PrtSc e ocupată de alt program (probabil Lightshot).\n" +
                "Închide-l și pornește din nou claudeshot. Până atunci merge din meniul de lângă ceas.", "claudeshot");
    }

    protected override void WndProc(ref Message m)
    {
        // PrtSc while selecting = select the whole screen (the hotkey never reaches the overlay itself).
        if (m.Msg == WM_HOTKEY) { if (current != null) current.SelectScreen(); else TakeShot(); }
        base.WndProc(ref m);
    }

    void Notify(string title, string text) { tray.ShowBalloonTip(2000, title, text, ToolTipIcon.None); }

    void TakeShot()
    {
        if (busy) return; // PrtSc pressed again while selecting
        busy = true;
        try
        {
            Bitmap img;
            Shot action;
            Point where;
            using (var overlay = new Overlay())
            {
                current = overlay;
                DialogResult ok = overlay.ShowDialog();
                current = null;
                if (ok != DialogResult.OK) return;
                img = overlay.Result;
                action = overlay.Action;
                where = overlay.ResultLocation;
            }
            if (action == Shot.Pin) { new PinWindow(img, where).Show(); return; } // the pin owns img now

            using (img)
            {
                string path;
                switch (action)
                {
                    case Shot.Path:
                        path = Program.Save(img);
                        Program.CopyText(path);
                        Notify("Cale copiată, dă Ctrl+V", path);
                        break;
                    case Shot.Image:
                        path = Program.Save(img);
                        Program.CopyImage(img);
                        Notify("Imagine copiată, dă Ctrl+V", path);
                        break;
                    case Shot.SaveAs:
                        Directory.CreateDirectory(Program.Folder);
                        using (var dlg = new SaveFileDialog { Filter = "PNG|*.png", InitialDirectory = Program.Folder, FileName = Program.NewName() })
                        {
                            if (dlg.ShowDialog() != DialogResult.OK) return;
                            img.Save(dlg.FileName, ImageFormat.Png);
                            Program.CopyText(dlg.FileName);
                            Notify("Salvat, cale copiată", dlg.FileName);
                        }
                        break;
                }
            }
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "claudeshot"); }
        finally { busy = false; current = null; }
    }
}

// Full-screen frozen copy of all monitors. Drag to select, then resize/move it and pick an action.
class Overlay : Form
{
    public const int L = 1, T = 2, R = 4, B = 8, MOVE = 16;

    // Toolbar, drawn by hand (style "Claude Code"): buttons 0-3 match the Shot enum, 4 = cancel.
    static readonly string[] Tips = { "Copiază calea, pentru Claude (Enter)", "Copiază imaginea, pentru WhatsApp etc. (Ctrl+C)",
        "Salvează ca… (Ctrl+S)", "Pin: lipește poza pe ecran (P)", "Anulează (Esc)" };
    static readonly Color BarBg = Color.FromArgb(38, 38, 36), BarEdge = Color.FromArgb(62, 62, 58),
        Orange = Color.FromArgb(217, 119, 87), Muted = Color.FromArgb(143, 139, 132);
    const int Buttons = 5;

    readonly Bitmap screen, dim;
    readonly Rectangle bounds, virtualScreen;
    readonly ToolTip tips = new ToolTip();
    readonly Font labelFont = new Font("Segoe UI", 9f);
    readonly float scale;
    Rectangle sel, orig, bar;
    Point down;
    int hit, hover = -1;
    bool dragging, barVisible;

    public Bitmap Result;
    public Shot Action;
    public Point ResultLocation;

    public Overlay()
    {
        virtualScreen = SystemInformation.VirtualScreen;
        bounds = new Rectangle(Point.Empty, virtualScreen.Size);
        screen = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(screen)) g.CopyFromScreen(virtualScreen.Location, Point.Empty, bounds.Size);
        dim = new Bitmap(screen);
        using (var g = Graphics.FromImage(dim))
        using (var br = new SolidBrush(Color.FromArgb(72, 0, 0, 0))) // light dim, macOS style
            g.FillRectangle(br, bounds);

        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        Bounds = virtualScreen;
        TopMost = true;
        ShowInTaskbar = false;
        DoubleBuffered = true;
        Cursor = Cursors.Cross;
        KeyPreview = true;
        AccessibleName = "claudeshot: trage o zonă. Enter = copiază calea, Ctrl+C = copiază imaginea, Ctrl+S = salvează ca, P = pin, Ctrl+A sau PrtSc = tot ecranul, Esc = anulează";
        scale = DeviceDpi / 96f;
    }

    // Toolbar geometry at 96 DPI, multiplied by s: padding 6x5, buttons 42, gap 3, separator 9 before cancel.
    const int BtnSize = 42, PadX = 6, PadY = 5, Gap = 3, SepW = 9;

    public static Size BarSize(float s)
    {
        return new Size((int)((2 * PadX + Buttons * BtnSize + (Buttons - 1) * Gap + SepW) * s), (int)((BtnSize + 2 * PadY) * s));
    }

    public static Rectangle BarButton(Rectangle bar, int i, float s)
    {
        float x = PadX + i * (BtnSize + Gap) + (i == Buttons - 1 ? SepW : 0);
        return new Rectangle(bar.X + (int)(x * s), bar.Y + (int)(PadY * s), (int)(BtnSize * s), (int)(BtnSize * s));
    }

    public static int BarHit(Rectangle bar, Point p, float s)
    {
        for (int i = 0; i < Buttons; i++) if (BarButton(bar, i, s).Contains(p)) return i;
        return -1;
    }

    void Press(int i)
    {
        if (i == Buttons - 1) Close();
        else Finish((Shot)i);
    }

    void SetHover(int i)
    {
        if (i == hover) return;
        if (hover >= 0) Invalidate(BarButton(bar, hover, scale));
        hover = i;
        if (i < 0) { tips.Hide(this); return; }
        Rectangle r = BarButton(bar, i, scale);
        Invalidate(r);
        tips.Show(Tips[i], this, r.Left, bar.Bottom + 4, 3000);
    }

    void HideBar()
    {
        if (!barVisible) return;
        barVisible = false;
        SetHover(-1);
        Invalidate(Rectangle.Inflate(bar, 2, 2));
    }

    static GraphicsPath RoundRect(RectangleF r, float radius)
    {
        var p = new GraphicsPath();
        float d = radius * 2;
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    // Line icons on a 24x24 grid, stroke 2, drawn at 56% of the button (same drawings as the design page, variant 7).
    static void DrawIcon(Graphics g, int i, Rectangle r, Color c)
    {
        GraphicsState state = g.Save();
        float k = r.Width * 0.56f / 24f;
        g.TranslateTransform(r.X + (r.Width - 24 * k) / 2, r.Y + (r.Height - 24 * k) / 2);
        g.ScaleTransform(k, k);
        using (var pen = new Pen(c, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
        {
            switch (i)
            {
                case 0: // link: two chain links at 45 degrees
                    g.TranslateTransform(12, 12);
                    g.RotateTransform(-45);
                    using (var a = RoundRect(new RectangleF(-9.5f, -3, 11, 6), 3)) g.DrawPath(pen, a);
                    using (var b = RoundRect(new RectangleF(-1.5f, -3, 11, 6), 3)) g.DrawPath(pen, b);
                    break;
                case 1: // picture: frame, sun, mountain
                    using (var f = RoundRect(new RectangleF(3, 4.5f, 18, 15), 2.5f)) g.DrawPath(pen, f);
                    g.DrawEllipse(pen, 7, 8, 3, 3);
                    g.DrawLines(pen, new[] { new PointF(21, 15.5f), new PointF(16.5f, 11), new PointF(7, 19.5f) });
                    break;
                case 2: // floppy disk
                    g.DrawPolygon(pen, new[] { new PointF(3.5f, 3.5f), new PointF(15.5f, 3.5f), new PointF(20, 8), new PointF(20, 20.5f), new PointF(3.5f, 20.5f) });
                    g.DrawLines(pen, new[] { new PointF(8, 3.5f), new PointF(8, 8), new PointF(15, 8), new PointF(15, 3.5f) });
                    g.DrawLines(pen, new[] { new PointF(7.5f, 20.5f), new PointF(7.5f, 14.5f), new PointF(16.5f, 14.5f), new PointF(16.5f, 20.5f) });
                    break;
                case 3: // push pin
                    g.DrawLine(pen, 9, 3.5f, 15, 3.5f);
                    g.DrawLines(pen, new[] { new PointF(10, 3.5f), new PointF(10, 9), new PointF(7, 12), new PointF(7, 13.5f),
                        new PointF(17, 13.5f), new PointF(17, 12), new PointF(14, 9), new PointF(14, 3.5f) });
                    g.DrawLine(pen, 12, 13.5f, 12, 20.5f);
                    break;
                default: // X
                    g.DrawLine(pen, 6.5f, 6.5f, 17.5f, 17.5f);
                    g.DrawLine(pen, 17.5f, 6.5f, 6.5f, 17.5f);
                    break;
            }
        }
        g.Restore(state);
    }

    void DrawBar(Graphics g)
    {
        float s = scale;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var path = RoundRect(new RectangleF(bar.X + .5f, bar.Y + .5f, bar.Width - 1, bar.Height - 1), 12 * s))
        using (var bg = new SolidBrush(BarBg))
        using (var edge = new Pen(BarEdge))
        {
            g.FillPath(bg, path);
            g.DrawPath(edge, path);
        }
        Rectangle last = BarButton(bar, Buttons - 2, s), cancel = BarButton(bar, Buttons - 1, s);
        int sx = (last.Right + cancel.Left) / 2;
        using (var sep = new Pen(BarEdge)) g.DrawLine(sep, sx, cancel.Top + 9 * s, sx, cancel.Bottom - 9 * s);
        for (int i = 0; i < Buttons; i++)
        {
            Rectangle r = BarButton(bar, i, s);
            if (i == hover)
                using (var hp = RoundRect(r, 9 * s))
                using (var hb = new SolidBrush(Orange)) g.FillPath(hb, hp);
            DrawIcon(g, i, r, i == hover ? BarBg : i == Buttons - 1 ? Muted : Orange);
        }
        g.SmoothingMode = SmoothingMode.None;
    }

    void Finish(Shot action)
    {
        Action = action;
        Result = screen.Clone(sel, screen.PixelFormat);
        ResultLocation = new Point(sel.X + virtualScreen.X, sel.Y + virtualScreen.Y);
        DialogResult = DialogResult.OK;
    }

    public static Rectangle Normalize(Point a, Point b)
    {
        return Rectangle.FromLTRB(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X), Math.Max(a.Y, b.Y));
    }

    // Which edges (L/T/R/B flags) or MOVE the point grabs; 0 = outside, starts a new selection.
    public static int HitTest(Rectangle sel, Point p, int grip)
    {
        if (sel.IsEmpty || !Rectangle.Inflate(sel, grip, grip).Contains(p)) return 0;
        int h = 0;
        if (Math.Abs(p.X - sel.Left) <= grip) h |= L; else if (Math.Abs(p.X - sel.Right) <= grip) h |= R;
        if (Math.Abs(p.Y - sel.Top) <= grip) h |= T; else if (Math.Abs(p.Y - sel.Bottom) <= grip) h |= B;
        return h == 0 ? MOVE : h;
    }

    // The rectangle after dragging the grabbed edges by (dx, dy), kept inside the screen.
    public static Rectangle Apply(int h, Rectangle o, int dx, int dy, Rectangle bounds)
    {
        if (h == MOVE)
        {
            o.X = Math.Max(bounds.Left, Math.Min(o.X + dx, bounds.Right - o.Width));
            o.Y = Math.Max(bounds.Top, Math.Min(o.Y + dy, bounds.Bottom - o.Height));
            return o;
        }
        int l = o.Left, t = o.Top, r = o.Right, b = o.Bottom;
        if ((h & L) != 0) l += dx;
        if ((h & R) != 0) r += dx;
        if ((h & T) != 0) t += dy;
        if ((h & B) != 0) b += dy;
        return Rectangle.Intersect(Normalize(new Point(l, t), new Point(r, b)), bounds);
    }

    static Cursor CursorFor(int h)
    {
        if (h == MOVE) return Cursors.SizeAll;
        if (h == (L | T) || h == (R | B)) return Cursors.SizeNWSE;
        if (h == (R | T) || h == (L | B)) return Cursors.SizeNESW;
        if (h == L || h == R) return Cursors.SizeWE;
        if (h == T || h == B) return Cursors.SizeNS;
        return Cursors.Cross;
    }

    int Grip { get { return 6 * DeviceDpi / 96; } }

    void SetSel(Rectangle r)
    {
        // Repaint only around the old and new selection; a full-screen repaint per mouse move lags on 4K.
        Rectangle dirty = sel.IsEmpty ? r : r.IsEmpty ? sel : Rectangle.Union(sel, r);
        dirty.Inflate((int)(140 * scale), (int)(50 * scale)); // room for the size label beside the corner
        sel = r;
        Invalidate(dirty);
    }

    void PlaceBar()
    {
        HideBar();
        Size size = BarSize(scale);
        int gap = (int)(6 * scale);
        int x = Math.Max(0, sel.Right - size.Width);
        int y = sel.Bottom + gap;
        if (y + size.Height > ClientSize.Height) y = sel.Top - size.Height - gap;
        if (y < 0) y = sel.Bottom - size.Height - gap; // no room outside: put it inside the selection
        bar = new Rectangle(new Point(x, y), size);
        barVisible = true;
        Invalidate(Rectangle.Inflate(bar, 2, 2));
    }

    // Selects the whole monitor under the mouse (PrtSc again or Ctrl+A).
    public void SelectScreen()
    {
        Rectangle m = Screen.FromPoint(Cursor.Position).Bounds;
        m.Offset(-virtualScreen.X, -virtualScreen.Y);
        dragging = false;
        SetSel(Rectangle.Intersect(m, bounds));
        PlaceBar();
    }

    protected override void OnShown(EventArgs e) { base.OnShown(e); Activate(); }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape) Close();
        else if (e.Control && e.KeyCode == Keys.A) SelectScreen();
        else if (barVisible && e.KeyCode == Keys.Enter) Finish(Shot.Path);
        else if (barVisible && e.Control && e.KeyCode == Keys.C) Finish(Shot.Image);
        else if (barVisible && e.Control && e.KeyCode == Keys.S) Finish(Shot.SaveAs);
        else if (barVisible && !e.Control && e.KeyCode == Keys.P) Finish(Shot.Pin);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Right) { Close(); return; }
        if (e.Button != MouseButtons.Left) return;
        if (barVisible && bar.Contains(e.Location))
        {
            int b = BarHit(bar, e.Location, scale);
            if (b >= 0) Press(b);
            return; // a click on the bar never starts a new selection
        }
        hit = HitTest(sel, e.Location, Grip);
        if (hit == 0) { hit = R | B; orig = new Rectangle(e.Location, Size.Empty); } // new selection
        else orig = sel;
        down = e.Location;
        dragging = true;
        HideBar();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (!dragging)
        {
            bool onBar = barVisible && bar.Contains(e.Location);
            SetHover(onBar ? BarHit(bar, e.Location, scale) : -1);
            Cursor = onBar ? (hover >= 0 ? Cursors.Hand : Cursors.Default) : CursorFor(HitTest(sel, e.Location, Grip));
            return;
        }
        SetSel(Apply(hit, orig, e.X - down.X, e.Y - down.Y, bounds));
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (!dragging) return;
        dragging = false;
        if (sel.Width < 3 || sel.Height < 3) { SetSel(Rectangle.Empty); return; } // a click, not a selection
        PlaceBar();
    }

    protected override void OnPaintBackground(PaintEventArgs e) { } // OnPaint covers everything; avoids flicker

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        Rectangle clip = e.ClipRectangle;
        g.DrawImage(dim, clip, clip, GraphicsUnit.Pixel);
        if (sel.Width < 1 || sel.Height < 1) return;

        Rectangle lit = Rectangle.Intersect(sel, clip);
        if (!lit.IsEmpty) g.DrawImage(screen, lit, lit, GraphicsUnit.Pixel);
        // Selection style "macOS": dashed white line over a faint dark one, so it shows on white windows too.
        using (var under = new Pen(Color.FromArgb(90, 0, 0, 0)))
        using (var dash = new Pen(Color.White) { DashPattern = new[] { 4f, 3f } })
        {
            g.DrawRectangle(under, sel.X, sel.Y, sel.Width - 1, sel.Height - 1);
            g.DrawRectangle(dash, sel.X, sel.Y, sel.Width - 1, sel.Height - 1);
        }

        // 8 round resize handles with a soft shadow
        float hs = 9 * scale;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var shadow = new SolidBrush(Color.FromArgb(90, 0, 0, 0)))
        using (var fill = new SolidBrush(Color.White))
            foreach (int hx in new[] { sel.Left, sel.Left + sel.Width / 2, sel.Right - 1 })
                foreach (int hy in new[] { sel.Top, sel.Top + sel.Height / 2, sel.Bottom - 1 })
                {
                    if (hx == sel.Left + sel.Width / 2 && hy == sel.Top + sel.Height / 2) continue;
                    g.FillEllipse(shadow, hx - hs / 2, hy - hs / 2 + scale, hs, hs);
                    g.FillEllipse(fill, hx - hs / 2, hy - hs / 2, hs, hs);
                }
        g.SmoothingMode = SmoothingMode.None;

        // size label next to the bottom-right corner (where the cursor is), flipped inside near the screen edge
        string size = sel.Width + " \u00D7 " + sel.Height;
        SizeF ts = g.MeasureString(size, labelFont);
        float lx = sel.Right + 14 * scale, ly = sel.Bottom + 8 * scale;
        if (lx + ts.Width > ClientSize.Width) lx = sel.Right - ts.Width - 14 * scale;
        if (ly + ts.Height > ClientSize.Height) ly = sel.Bottom - ts.Height - 8 * scale;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        using (var shadowText = new SolidBrush(Color.FromArgb(200, 0, 0, 0)))
            g.DrawString(size, labelFont, shadowText, lx + 1, ly + 1);
        g.DrawString(size, labelFont, Brushes.White, lx, ly);

        if (barVisible) DrawBar(g);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { screen.Dispose(); dim.Dispose(); labelFont.Dispose(); tips.Dispose(); }
        base.Dispose(disposing);
    }
}

// Screenshot stuck on top of all windows (like Snipaste). Drag to move, double-click or Esc to close.
class PinWindow : Form
{
    readonly Bitmap img;
    Point grab;

    public PinWindow(Bitmap img, Point location)
    {
        this.img = img;
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        Location = location;
        ClientSize = img.Size;
        TopMost = true;
        ShowInTaskbar = false;
        DoubleBuffered = true;
        Cursor = Cursors.SizeAll;
        var menu = new ContextMenuStrip();
        menu.Items.Add("Copiază imaginea", null, delegate { Program.CopyImage(img); });
        menu.Items.Add("Închide", null, delegate { Close(); });
        ContextMenuStrip = menu;
        new ToolTip().SetToolTip(this, "Trage ca s-o muți · dublu-click sau Esc o închide · click dreapta = meniu");
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.DrawImage(img, new Rectangle(Point.Empty, img.Size));
        using (var p = new Pen(Color.FromArgb(0, 150, 255))) e.Graphics.DrawRectangle(p, 0, 0, img.Width - 1, img.Height - 1);
    }

    protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) grab = e.Location; }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left) Location = new Point(Left + e.X - grab.X, Top + e.Y - grab.Y);
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e) { Close(); }

    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Escape) Close(); }

    protected override void Dispose(bool disposing)
    {
        if (disposing) img.Dispose();
        base.Dispose(disposing);
    }
}
