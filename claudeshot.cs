// claudeshot: PrtSc -> select an area -> PNG saved to Folder -> file path copied to the clipboard.
// C# 5 only: it is compiled with the csc.exe that ships with Windows (.NET Framework 4).
using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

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

    public static string SaveAndCopy(Bitmap bmp)
    {
        Directory.CreateDirectory(Folder);
        string path = Path.Combine(Folder, DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss_fff") + ".png");
        bmp.Save(path, ImageFormat.Png);
        Clipboard.SetDataObject(path, true, 10, 100); // retries if another app holds the clipboard
        return path;
    }

    // Run: Start-Process .\claudeshot.exe --selftest -Wait -PassThru  -> ExitCode 0 = OK. Overwrites the clipboard.
    static int SelfTest()
    {
        if (Overlay.Normalize(new Point(50, 40), new Point(10, 20)) != new Rectangle(10, 20, 40, 20)) return 1;
        string path;
        using (var bmp = new Bitmap(4, 4)) path = SaveAndCopy(bmp);
        if (!File.Exists(path)) return 2;
        if (Clipboard.GetText() != path) return 3;
        File.Delete(path);
        return 0;
    }
}

class TrayApp : Form
{
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hWnd, int id, uint mods, uint vk);
    const int WM_HOTKEY = 0x0312, MOD_NOREPEAT = 0x4000, VK_SNAPSHOT = 0x2C;

    readonly NotifyIcon tray = new NotifyIcon();
    bool busy;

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
        tray.Icon = SystemIcons.Application;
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
        if (m.Msg == WM_HOTKEY) TakeShot();
        base.WndProc(ref m);
    }

    void TakeShot()
    {
        if (busy) return; // PrtSc pressed again while selecting
        busy = true;
        try
        {
            using (var overlay = new Overlay())
            {
                if (overlay.ShowDialog() != DialogResult.OK) return;
                using (Bitmap img = overlay.Result)
                    tray.ShowBalloonTip(2000, "Cale copiată, dă Ctrl+V", Program.SaveAndCopy(img), ToolTipIcon.None);
            }
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "claudeshot"); }
        finally { busy = false; }
    }
}

// Full-screen frozen copy of all monitors; drag to select, Esc / right click to cancel.
class Overlay : Form
{
    readonly Bitmap screen, dim;
    Point start;
    Rectangle sel;
    bool dragging;
    public Bitmap Result;

    public Overlay()
    {
        Rectangle vs = SystemInformation.VirtualScreen;
        screen = new Bitmap(vs.Width, vs.Height, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(screen)) g.CopyFromScreen(vs.Location, Point.Empty, vs.Size);
        dim = new Bitmap(screen);
        using (var g = Graphics.FromImage(dim))
        using (var b = new SolidBrush(Color.FromArgb(120, 0, 0, 0)))
            g.FillRectangle(b, 0, 0, vs.Width, vs.Height);

        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        Bounds = vs;
        TopMost = true;
        ShowInTaskbar = false;
        DoubleBuffered = true;
        Cursor = Cursors.Cross;
    }

    public static Rectangle Normalize(Point a, Point b)
    {
        return Rectangle.FromLTRB(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X), Math.Max(a.Y, b.Y));
    }

    protected override void OnShown(EventArgs e) { base.OnShown(e); Activate(); }

    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Escape) Close(); }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Right) { Close(); return; }
        start = e.Location;
        dragging = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (!dragging) return;
        sel = Normalize(start, e.Location);
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (!dragging) return;
        dragging = false;
        sel = Rectangle.Intersect(Normalize(start, e.Location), new Rectangle(Point.Empty, screen.Size));
        if (sel.Width < 3 || sel.Height < 3) { Invalidate(); return; } // a click, not a selection
        Result = screen.Clone(sel, screen.PixelFormat);
        DialogResult = DialogResult.OK;
    }

    protected override void OnPaintBackground(PaintEventArgs e) { } // OnPaint covers everything; avoids flicker

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.DrawImage(dim, new Rectangle(Point.Empty, dim.Size));
        if (sel.Width < 1 || sel.Height < 1) return;
        e.Graphics.DrawImage(screen, sel, sel, GraphicsUnit.Pixel);
        using (var p = new Pen(Color.FromArgb(0, 150, 255)))
            e.Graphics.DrawRectangle(p, sel.X, sel.Y, sel.Width - 1, sel.Height - 1);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { screen.Dispose(); dim.Dispose(); }
        base.Dispose(disposing);
    }
}
