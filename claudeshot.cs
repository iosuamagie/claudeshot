// claudeshot: PrtSc -> select an area -> toolbar: copy path / copy image / save as / pin.
// C# 5 only: it is compiled with the csc.exe that ships with Windows (.NET Framework 4).
using System;
using System.Diagnostics;
using System.Drawing;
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

    public static Font IconFont(float size)
    {
        foreach (string name in new[] { "Segoe Fluent Icons", "Segoe MDL2 Assets" })
        {
            var f = new Font(name, size);
            if (f.Name == name) return f;
            f.Dispose();
        }
        return new Font("Segoe UI Symbol", size);
    }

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

class IconButton : Button
{
    public IconButton() { SetStyle(ControlStyles.Selectable, false); } // keeps keyboard focus on the overlay
}

// Full-screen frozen copy of all monitors. Drag to select, then resize/move it and pick an action.
class Overlay : Form
{
    public const int L = 1, T = 2, R = 4, B = 8, MOVE = 16;

    readonly Bitmap screen, dim;
    readonly Rectangle bounds, virtualScreen;
    readonly Panel bar = new Panel();
    readonly ToolTip tips = new ToolTip();
    readonly Font labelFont = new Font("Segoe UI", 9f);
    Rectangle sel, orig;
    Point down;
    int hit;
    bool dragging;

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
        using (var br = new SolidBrush(Color.FromArgb(120, 0, 0, 0)))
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

        int u = 40 * DeviceDpi / 96;
        Font icons = Program.IconFont(14f);
        bar.BackColor = Color.FromArgb(32, 32, 32);
        bar.Visible = false;
        AddButton(icons, u, "\uE71B", "Copiază calea, pentru Claude (Enter)", Shot.Path);
        AddButton(icons, u, "\uE8B9", "Copiază imaginea, pentru WhatsApp etc. (Ctrl+C)", Shot.Image);
        AddButton(icons, u, "\uE792", "Salvează ca… (Ctrl+S)", Shot.SaveAs);
        AddButton(icons, u, "\uE718", "Pin: lipește poza pe ecran", Shot.Pin);
        var cancel = MakeButton(icons, u, "\uE711", "Anulează (Esc)");
        cancel.Click += delegate { Close(); };
        bar.Size = new Size(bar.Controls.Count * u, u);
        Controls.Add(bar);
    }

    IconButton MakeButton(Font font, int u, string glyph, string tip)
    {
        var b = new IconButton { Text = glyph, Font = font, Size = new Size(u, u), Location = new Point(bar.Controls.Count * u, 0),
            FlatStyle = FlatStyle.Flat, ForeColor = Color.White, Cursor = Cursors.Hand };
        b.FlatAppearance.BorderSize = 0;
        b.FlatAppearance.MouseOverBackColor = Color.FromArgb(0, 120, 215);
        b.AccessibleName = tip;
        tips.SetToolTip(b, tip);
        bar.Controls.Add(b);
        return b;
    }

    void AddButton(Font font, int u, string glyph, string tip, Shot action)
    {
        MakeButton(font, u, glyph, tip).Click += delegate { Finish(action); };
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
        dirty.Inflate(40 * DeviceDpi / 96, 40 * DeviceDpi / 96);
        sel = r;
        Invalidate(dirty);
    }

    void PlaceBar()
    {
        int gap = 6;
        int x = Math.Max(0, sel.Right - bar.Width);
        int y = sel.Bottom + gap;
        if (y + bar.Height > ClientSize.Height) y = sel.Top - bar.Height - gap;
        if (y < 0) y = sel.Bottom - bar.Height - gap; // no room outside: put it inside the selection
        bar.Location = new Point(x, y);
        bar.Visible = true;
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
        else if (bar.Visible && e.KeyCode == Keys.Enter) Finish(Shot.Path);
        else if (bar.Visible && e.Control && e.KeyCode == Keys.C) Finish(Shot.Image);
        else if (bar.Visible && e.Control && e.KeyCode == Keys.S) Finish(Shot.SaveAs);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Right) { Close(); return; }
        if (e.Button != MouseButtons.Left) return;
        hit = HitTest(sel, e.Location, Grip);
        if (hit == 0) { hit = R | B; orig = new Rectangle(e.Location, Size.Empty); } // new selection
        else orig = sel;
        down = e.Location;
        dragging = true;
        bar.Visible = false;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (!dragging) { Cursor = CursorFor(HitTest(sel, e.Location, Grip)); return; }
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
        Color blue = Color.FromArgb(0, 150, 255);
        using (var p = new Pen(blue)) g.DrawRectangle(p, sel.X, sel.Y, sel.Width - 1, sel.Height - 1);

        // 8 resize handles
        int hs = Grip;
        using (var fill = new SolidBrush(Color.White))
        using (var edge = new Pen(blue))
            foreach (int hx in new[] { sel.Left, sel.Left + sel.Width / 2, sel.Right - 1 })
                foreach (int hy in new[] { sel.Top, sel.Top + sel.Height / 2, sel.Bottom - 1 })
                {
                    if (hx == sel.Left + sel.Width / 2 && hy == sel.Top + sel.Height / 2) continue;
                    var r = new Rectangle(hx - hs / 2, hy - hs / 2, hs, hs);
                    g.FillRectangle(fill, r);
                    g.DrawRectangle(edge, r);
                }

        // size label, above the selection (or inside when it touches the top)
        string size = sel.Width + " \u00D7 " + sel.Height;
        SizeF ts = g.MeasureString(size, labelFont);
        int ly = sel.Top - (int)ts.Height - 4;
        if (ly < 0) ly = sel.Top + 4;
        var box = new RectangleF(sel.Left, ly, ts.Width + 6, ts.Height);
        using (var bg = new SolidBrush(Color.FromArgb(200, 20, 20, 20))) g.FillRectangle(bg, box);
        g.DrawString(size, labelFont, Brushes.White, box.X + 3, box.Y);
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
