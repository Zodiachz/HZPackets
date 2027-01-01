using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace HZPackets.Lib
{
    public enum HypersButtonKind
    {
        Primary,
        Secondary,
        Danger,
        Ghost
    }

    public enum HypersGlyph
    {
        None,
        Play,
        Stop,
        Clear,
        Plus,
        Copy,
        Search,
        Folder,
        Refresh,
        Save,
        Follow,
        Filter,
        External
    }

    public static class HypersTheme
    {
        // Authentic HYPERS Carbon/Obsidian Palette (pure neutral, aligned with HYPERS Client)
        public static readonly Color BgWindow       = Color.FromArgb(10, 10, 10);      // #0A0A0A
        public static readonly Color BgRail         = Color.FromArgb(17, 17, 17);      // #111111
        public static readonly Color BgPanel        = Color.FromArgb(18, 18, 18);      // #121212
        public static readonly Color BgCard         = Color.FromArgb(22, 22, 22);      // #161616
        public static readonly Color BgInput        = Color.FromArgb(14, 14, 14);      // #0E0E0E
        public static readonly Color BgRaised       = Color.FromArgb(28, 28, 28);      // #1C1C1C
        public static readonly Color BgHover        = Color.FromArgb(37, 37, 37);      // #252525
        public static readonly Color BgRowAlt       = Color.FromArgb(14, 14, 14);      // #0E0E0E
        public static readonly Color BgRowHover     = Color.FromArgb(23, 23, 23);      // #171717
        public static readonly Color BgSelect       = Color.FromArgb(20, 39, 45);      // #14272D
        public static readonly Color BgSelectSoft   = Color.FromArgb(18, 32, 37);      // #122025
        public static readonly Color BorderSubtle   = Color.FromArgb(27, 27, 27);      // #1B1B1B
        public static readonly Color Border         = Color.FromArgb(38, 38, 38);      // #262626
        public static readonly Color BorderStrong   = Color.FromArgb(58, 58, 58);      // #3A3A3A

        public static readonly Color AccentCyan     = Color.FromArgb(34, 211, 238);    // #22D3EE
        public static readonly Color AccentCyanHov  = Color.FromArgb(66, 224, 246);    // #42E0F6
        public static readonly Color AccentCyanPrs  = Color.FromArgb(20, 184, 212);    // #14B8D4
        public static readonly Color AccentCyanSoft = Color.FromArgb(124, 235, 248);   // #7CEBF8
        public static readonly Color AccentLime     = Color.FromArgb(124, 232, 91);    // #7CE85B
        public static readonly Color AccentLimeSel  = Color.FromArgb(168, 245, 142);   // #A8F58E
        public static readonly Color AccentRed      = Color.FromArgb(255, 90, 90);     // #FF5A5A
        public static readonly Color AccentRedSel   = Color.FromArgb(255, 130, 130);   // #FF8282
        public static readonly Color AccentAmber    = Color.FromArgb(245, 158, 11);    // #F59E0B

        // Direction row & badge semantics (crisp Send=Red / Recv=Green without eye-bleed)
        public static readonly Color SendTagBg      = Color.FromArgb(41, 20, 22);      // #291416
        public static readonly Color SendTagBorder  = Color.FromArgb(74, 32, 36);      // #4A2024
        public static readonly Color SendRowText    = Color.FromArgb(242, 156, 156);   // #F29C9C
        public static readonly Color RecvTagBg      = Color.FromArgb(18, 38, 22);      // #122616
        public static readonly Color RecvTagBorder  = Color.FromArgb(30, 68, 38);      // #1E4426
        public static readonly Color RecvRowText    = Color.FromArgb(154, 232, 134);   // #9AE886

        public static readonly Color DangerBg       = Color.FromArgb(38, 19, 21);      // #261315
        public static readonly Color DangerBgHov    = Color.FromArgb(54, 24, 27);      // #36181B
        public static readonly Color DangerBorder   = Color.FromArgb(92, 35, 40);      // #5C2328

        public static readonly Color TextPrimary    = Color.FromArgb(245, 245, 245);   // #F5F5F5
        public static readonly Color TextSecondary  = Color.FromArgb(168, 168, 168);   // #A8A8A8
        public static readonly Color TextMuted      = Color.FromArgb(110, 110, 110);   // #6E6E6E
        public static readonly Color TextDim        = Color.FromArgb(76, 76, 76);      // #4C4C4C
        public static readonly Color DisabledBg     = Color.FromArgb(20, 20, 20);      // #141414
        public static readonly Color DisabledText   = Color.FromArgb(76, 76, 76);      // #4C4C4C
        public static readonly Color DisabledBorder = Color.FromArgb(30, 30, 30);      // #1E1E1E

        private static readonly string MonoFamily = ResolveMonoFamily();

        public static readonly Font FontTitle       = new Font("Segoe UI", 14.25F, FontStyle.Bold);
        public static readonly Font FontHeading     = new Font("Segoe UI", 12F, FontStyle.Bold);
        public static readonly Font FontSection     = new Font("Segoe UI", 10F, FontStyle.Bold);
        public static readonly Font FontUIBold      = new Font("Segoe UI", 9F, FontStyle.Bold);
        public static readonly Font FontUI          = new Font("Segoe UI", 9F, FontStyle.Regular);
        public static readonly Font FontSmallBold   = new Font("Segoe UI", 8.25F, FontStyle.Bold);
        public static readonly Font FontSmall       = new Font("Segoe UI", 8.25F, FontStyle.Regular);
        public static readonly Font FontTiny        = new Font("Segoe UI", 7.75F, FontStyle.Regular);
        public static readonly Font FontMono        = new Font(MonoFamily, 8.75F, FontStyle.Regular);
        public static readonly Font FontMonoBold    = new Font(MonoFamily, 8.75F, FontStyle.Bold);
        public static readonly Font FontMonoSmall   = new Font(MonoFamily, 8.25F, FontStyle.Regular);
        public static readonly Font FontMonoSmallBd = new Font(MonoFamily, 8.25F, FontStyle.Bold);
        public static readonly Font FontMonoTiny    = new Font(MonoFamily, 7.75F, FontStyle.Regular);

        private static Image _wordmark;
        private static Image _bolt;
        private static Icon _icon;

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hWnd, string pszSubAppName, string pszSubIdList);

        [DllImport("uxtheme.dll", EntryPoint = "#135", SetLastError = true)]
        private static extern int SetPreferredAppMode(int preferredAppMode);

        [DllImport("uxtheme.dll", EntryPoint = "#136", SetLastError = true)]
        private static extern void FlushMenuThemes();

        private static bool _darkAppModeApplied = false;

        public static void EnableDarkAppMode()
        {
            if (_darkAppModeApplied) return;
            _darkAppModeApplied = true;
            try { SetPreferredAppMode(2); FlushMenuThemes(); } catch { }
        }

        private static string ResolveMonoFamily()
        {
            try
            {
                using (InstalledFontCollection ifc = new InstalledFontCollection())
                {
                    foreach (FontFamily f in ifc.Families)
                        if (f.Name.Equals("Cascadia Mono", StringComparison.OrdinalIgnoreCase)) return "Cascadia Mono";
                    foreach (FontFamily f in ifc.Families)
                        if (f.Name.Equals("Cascadia Code", StringComparison.OrdinalIgnoreCase)) return "Cascadia Code";
                }
            }
            catch { }
            return "Consolas";
        }

        public static GraphicsPath RoundedRect(Rectangle bounds, int radius)
        {
            return RoundedRectF(new RectangleF(bounds.X, bounds.Y, bounds.Width, bounds.Height), radius);
        }

        public static GraphicsPath RoundedRectF(RectangleF bounds, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float d = radius * 2f;
            if (radius <= 0.1f || bounds.Width < d || bounds.Height < d)
            {
                path.AddRectangle(bounds);
                return path;
            }
            path.AddArc(bounds.X, bounds.Y, d, d, 180f, 90f);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270f, 90f);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0f, 90f);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90f, 90f);
            path.CloseFigure();
            return path;
        }

        public static Color ResolveParentBg(Control ctrl, Color fallback)
        {
            if (ctrl == null || ctrl.Parent == null) return fallback;
            if (ctrl.Parent is HypersCard hc) return hc.FillColor;
            if (ctrl.Parent.BackColor != Color.Transparent) return ctrl.Parent.BackColor;
            return fallback;
        }

        public static Image GetWordmark() => _wordmark ?? (_wordmark = LoadEmbeddedImage("hypers_wordmark.png"));
        public static Image GetBolt() => _bolt ?? (_bolt = LoadEmbeddedImage("hypers_bolt.png"));

        public static Icon GetIcon()
        {
            if (_icon != null) return _icon;
            try
            {
                Assembly asm = Assembly.GetExecutingAssembly();
                foreach (string name in asm.GetManifestResourceNames())
                {
                    if (name.EndsWith("hypers.ico", StringComparison.OrdinalIgnoreCase))
                    {
                        using (Stream s = asm.GetManifestResourceStream(name))
                        {
                            if (s != null) { _icon = new Icon(s); return _icon; }
                        }
                    }
                }
            }
            catch { }
            return null;
        }

        private static Image LoadEmbeddedImage(string fileName)
        {
            try
            {
                Assembly asm = Assembly.GetExecutingAssembly();
                foreach (string name in asm.GetManifestResourceNames())
                {
                    if (name.EndsWith(fileName, StringComparison.OrdinalIgnoreCase))
                    {
                        using (Stream s = asm.GetManifestResourceStream(name))
                        {
                            if (s != null)
                            {
                                using (MemoryStream ms = new MemoryStream())
                                {
                                    s.CopyTo(ms);
                                    return Image.FromStream(new MemoryStream(ms.ToArray()));
                                }
                            }
                        }
                    }
                }
            }
            catch { }
            return null;
        }

        public static void ApplyWin11Chrome(Form form)
        {
            if (form == null) return;
            EnableDarkAppMode();
            Icon ico = GetIcon();
            if (ico != null) { try { form.Icon = ico; } catch { } }

            Action apply = () =>
            {
                if (!form.IsHandleCreated) return;
                try
                {
                    int useDark = 1;
                    DwmSetWindowAttribute(form.Handle, 20, ref useDark, sizeof(int));
                    int roundPref = 2; // DWMWCP_ROUND
                    DwmSetWindowAttribute(form.Handle, 33, ref roundPref, sizeof(int));
                    int borderCol = ColorTranslator.ToWin32(Border);
                    DwmSetWindowAttribute(form.Handle, 34, ref borderCol, sizeof(int));
                }
                catch { }
            };
            if (form.IsHandleCreated) apply();
            form.HandleCreated += (s, e) => apply();
        }

        public static void ApplyDarkScrollbar(Control ctrl)
        {
            if (ctrl == null) return;
            Action apply = () =>
            {
                if (!ctrl.IsHandleCreated) return;
                try { SetWindowTheme(ctrl.Handle, "DarkMode_Explorer", null); } catch { }
            };
            if (ctrl.IsHandleCreated) apply();
            ctrl.HandleCreated += (s, e) => apply();
        }

        public static void StyleGrid(DataGridView dg)
        {
            if (dg == null) return;
            dg.BackgroundColor = BgInput;
            dg.BorderStyle = BorderStyle.None;
            dg.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            dg.GridColor = BorderSubtle;
            dg.EnableHeadersVisualStyles = false;
            dg.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            dg.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            dg.ColumnHeadersHeight = 34;
            dg.RowHeadersVisible = false;
            dg.RowTemplate.Height = 32;

            dg.ColumnHeadersDefaultCellStyle.BackColor = BgCard;
            dg.ColumnHeadersDefaultCellStyle.ForeColor = TextMuted;
            dg.ColumnHeadersDefaultCellStyle.SelectionBackColor = BgCard;
            dg.ColumnHeadersDefaultCellStyle.SelectionForeColor = TextMuted;
            dg.ColumnHeadersDefaultCellStyle.Font = FontSmallBold;
            dg.ColumnHeadersDefaultCellStyle.Padding = new Padding(6, 0, 6, 0);

            dg.DefaultCellStyle.BackColor = BgInput;
            dg.DefaultCellStyle.ForeColor = TextPrimary;
            dg.DefaultCellStyle.SelectionBackColor = BgSelect;
            dg.DefaultCellStyle.SelectionForeColor = TextPrimary;
            dg.DefaultCellStyle.Font = FontMono;
            dg.DefaultCellStyle.Padding = new Padding(6, 0, 6, 0);

            dg.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(16, 16, 16);
            dg.AlternatingRowsDefaultCellStyle.SelectionBackColor = BgSelect;

            typeof(DataGridView).GetProperty("DoubleBuffered", BindingFlags.NonPublic | BindingFlags.Instance)
                ?.SetValue(dg, true, null);
            ApplyDarkScrollbar(dg);
            foreach (Control child in dg.Controls)
            {
                if (child is ScrollBar) ApplyDarkScrollbar(child);
            }
            dg.ControlAdded += (s, e) =>
            {
                if (e.Control is ScrollBar) ApplyDarkScrollbar(e.Control);
            };
        }

        public static void StyleContextMenu(ContextMenuStrip cms)
        {
            if (cms == null) return;
            cms.Renderer = new HypersMenuRenderer();
            cms.BackColor = BgRaised;
            cms.ForeColor = TextPrimary;
            cms.Font = FontUI;
            cms.ShowImageMargin = false;
            cms.Padding = new Padding(4);
            foreach (ToolStripItem item in cms.Items)
            {
                item.ForeColor = TextPrimary;
            }
        }

        public static void DrawGlyph(Graphics g, HypersGlyph glyph, RectangleF r, Color color)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float cx = r.X + r.Width / 2f;
            float cy = r.Y + r.Height / 2f;

            switch (glyph)
            {
                case HypersGlyph.Play:
                    using (SolidBrush b = new SolidBrush(color))
                    {
                        PointF[] tri = {
                            new PointF(cx - 3.2f, cy - 4.6f),
                            new PointF(cx - 3.2f, cy + 4.6f),
                            new PointF(cx + 4.6f, cy)
                        };
                        g.FillPolygon(b, tri);
                    }
                    break;

                case HypersGlyph.Stop:
                    using (SolidBrush b = new SolidBrush(color))
                    {
                        using (GraphicsPath sq = RoundedRectF(new RectangleF(cx - 4f, cy - 4f, 8f, 8f), 1.5f))
                            g.FillPath(b, sq);
                    }
                    break;

                case HypersGlyph.Plus:
                    using (Pen p = new Pen(color, 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    {
                        g.DrawLine(p, cx - 4.5f, cy, cx + 4.5f, cy);
                        g.DrawLine(p, cx, cy - 4.5f, cx, cy + 4.5f);
                    }
                    break;

                case HypersGlyph.Copy:
                    using (Pen p = new Pen(color, 1.35f) { LineJoin = LineJoin.Round })
                    {
                        g.DrawRectangle(p, cx - 2.2f, cy - 4.5f, 6.8f, 7.8f);
                        g.DrawLine(p, cx - 4.6f, cy - 1.5f, cx - 4.6f, cy + 5.2f);
                        g.DrawLine(p, cx - 4.6f, cy + 5.2f, cx + 2.2f, cy + 5.2f);
                    }
                    break;

                case HypersGlyph.Clear:
                    using (Pen p = new Pen(color, 1.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    {
                        g.DrawLine(p, cx - 3.8f, cy - 3.8f, cx + 3.8f, cy + 3.8f);
                        g.DrawLine(p, cx + 3.8f, cy - 3.8f, cx - 3.8f, cy + 3.8f);
                    }
                    break;

                case HypersGlyph.Search:
                    using (Pen p = new Pen(color, 1.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    {
                        g.DrawEllipse(p, cx - 5f, cy - 5f, 8f, 8f);
                        g.DrawLine(p, cx + 1.8f, cy + 1.8f, cx + 5.4f, cy + 5.4f);
                    }
                    break;

                case HypersGlyph.Folder:
                    using (Pen p = new Pen(color, 1.35f) { LineJoin = LineJoin.Round })
                    {
                        g.DrawRectangle(p, cx - 5.5f, cy - 2.8f, 11f, 7.5f);
                        g.DrawLine(p, cx - 5.5f, cy - 2.8f, cx - 3.5f, cy - 5f);
                        g.DrawLine(p, cx - 3.5f, cy - 5f, cx - 0.5f, cy - 5f);
                        g.DrawLine(p, cx - 0.5f, cy - 5f, cx + 1f, cy - 2.8f);
                    }
                    break;

                case HypersGlyph.Save:
                    using (Pen p = new Pen(color, 1.35f) { LineJoin = LineJoin.Round })
                    {
                        g.DrawRectangle(p, cx - 5f, cy - 5f, 10f, 10f);
                        g.DrawRectangle(p, cx - 2.5f, cy - 5f, 5f, 3.5f);
                        g.DrawRectangle(p, cx - 3f, cy + 0.5f, 6f, 4.5f);
                    }
                    break;

                case HypersGlyph.Refresh:
                    using (Pen p = new Pen(color, 1.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    {
                        g.DrawArc(p, cx - 4.8f, cy - 4.8f, 9.6f, 9.6f, 35, 285);
                        g.DrawLine(p, cx + 2.6f, cy - 5.1f, cx + 4.8f, cy - 2.2f);
                        g.DrawLine(p, cx + 4.8f, cy - 2.2f, cx + 1.5f, cy - 1.9f);
                    }
                    break;

                case HypersGlyph.Follow:
                    using (Pen p = new Pen(color, 1.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    {
                        g.DrawLine(p, cx, cy - 4.8f, cx, cy + 3.2f);
                        g.DrawLine(p, cx - 3.4f, cy + 0.2f, cx, cy + 3.6f);
                        g.DrawLine(p, cx + 3.4f, cy + 0.2f, cx, cy + 3.6f);
                        g.DrawLine(p, cx - 4.4f, cy + 5.6f, cx + 4.4f, cy + 5.6f);
                    }
                    break;

                case HypersGlyph.Filter:
                    using (Pen p = new Pen(color, 1.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    {
                        g.DrawLine(p, cx - 5.5f, cy - 3.5f, cx + 5.5f, cy - 3.5f);
                        g.DrawLine(p, cx - 3.5f, cy, cx + 3.5f, cy);
                        g.DrawLine(p, cx - 1.5f, cy + 3.5f, cx + 1.5f, cy + 3.5f);
                    }
                    break;

                case HypersGlyph.External:
                    using (Pen p = new Pen(color, 1.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    {
                        g.DrawLine(p, cx - 4.5f, cy + 4.5f, cx + 4.5f, cy - 4.5f);
                        g.DrawLine(p, cx - 0.5f, cy - 4.5f, cx + 4.5f, cy - 4.5f);
                        g.DrawLine(p, cx + 4.5f, cy - 4.5f, cx + 4.5f, cy + 0.5f);
                    }
                    break;
            }
        }
    }

    // ---------- Borderless Rounded HYPERS Form Base ----------
    public class HypersForm : Form
    {
        protected bool AllowResize { get; set; } = false;
        protected int ChromeHeight { get; set; } = 42;
        protected string ChromeTitle { get; set; } = "HZPackets";
        protected string ChromeSubtitle { get; set; } = "";
        protected bool ShowWordmarkInChrome { get; set; } = false;
        protected bool ShowMinimizeButton { get; set; } = true;
        protected bool ShowMaximizeButton { get; set; } = false;
        protected int LeftRailOffset { get; set; } = 0;

        private int _hoverWinBtn = 0; // 1=min, 2=max, 3=close

        [DllImport("user32.dll")] private static extern bool ReleaseCapture();
        [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);

        public HypersForm()
        {
            this.FormBorderStyle = FormBorderStyle.None;
            this.BackColor = HypersTheme.BgWindow;
            this.ForeColor = HypersTheme.TextPrimary;
            this.Font = HypersTheme.FontUI;
            this.DoubleBuffered = true;
            this.SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
            HypersTheme.ApplyWin11Chrome(this);
        }

        private Rectangle CloseBtnRect => new Rectangle(this.Width - 44, 1, 43, ChromeHeight - 2);
        private Rectangle MaxBtnRect => ShowMaximizeButton ? new Rectangle(this.Width - 87, 1, 43, ChromeHeight - 2) : Rectangle.Empty;
        private Rectangle MinBtnRect => ShowMinimizeButton
            ? new Rectangle(this.Width - (ShowMaximizeButton ? 130 : 87), 1, 43, ChromeHeight - 2)
            : Rectangle.Empty;

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int hit = 0;
            if (CloseBtnRect.Contains(e.Location)) hit = 3;
            else if (ShowMaximizeButton && MaxBtnRect.Contains(e.Location)) hit = 2;
            else if (ShowMinimizeButton && MinBtnRect.Contains(e.Location)) hit = 1;
            if (hit != _hoverWinBtn)
            {
                _hoverWinBtn = hit;
                this.Invalidate(new Rectangle(this.Width - 140, 0, 140, ChromeHeight));
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hoverWinBtn != 0)
            {
                _hoverWinBtn = 0;
                this.Invalidate(new Rectangle(this.Width - 140, 0, 140, ChromeHeight));
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;

            if (CloseBtnRect.Contains(e.Location)) { this.Close(); return; }
            if (ShowMaximizeButton && MaxBtnRect.Contains(e.Location))
            {
                this.WindowState = (this.WindowState == FormWindowState.Maximized) ? FormWindowState.Normal : FormWindowState.Maximized;
                return;
            }
            if (ShowMinimizeButton && MinBtnRect.Contains(e.Location))
            {
                this.WindowState = FormWindowState.Minimized;
                return;
            }
            if (e.Y <= ChromeHeight)
            {
                if (e.Clicks == 2 && AllowResize)
                {
                    this.WindowState = (this.WindowState == FormWindowState.Maximized) ? FormWindowState.Normal : FormWindowState.Maximized;
                    return;
                }
                ReleaseCapture();
                SendMessage(this.Handle, 0xA1, 0x2, 0);
            }
        }

        protected override void WndProc(ref Message m)
        {
            const int WM_NCHITTEST = 0x84;
            if (m.Msg == WM_NCHITTEST && AllowResize && this.WindowState == FormWindowState.Normal)
            {
                base.WndProc(ref m);
                if ((int)m.Result == 1)
                {
                    Point pt = this.PointToClient(new Point((int)(m.LParam.ToInt64() & 0xFFFF), (int)((m.LParam.ToInt64() >> 16) & 0xFFFF)));
                    const int grip = 6;
                    bool left = pt.X <= grip;
                    bool right = pt.X >= this.Width - grip;
                    bool top = pt.Y <= grip;
                    bool bottom = pt.Y >= this.Height - grip;
                    if (left && top) { m.Result = (IntPtr)13; return; }
                    if (right && top) { m.Result = (IntPtr)14; return; }
                    if (left && bottom) { m.Result = (IntPtr)16; return; }
                    if (right && bottom) { m.Result = (IntPtr)17; return; }
                    if (left) { m.Result = (IntPtr)10; return; }
                    if (right) { m.Result = (IntPtr)11; return; }
                    if (top) { m.Result = (IntPtr)12; return; }
                    if (bottom) { m.Result = (IntPtr)15; return; }
                }
                return;
            }
            base.WndProc(ref m);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.None;
            g.Clear(HypersTheme.BgWindow);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;

            // Top chrome hairline
            using (Pen sep = new Pen(HypersTheme.BorderSubtle, 1f))
                g.DrawLine(sep, LeftRailOffset, ChromeHeight - 1, this.Width, ChromeHeight - 1);

            // Left chrome branding & context
            int tx = LeftRailOffset + 18;
            if (ShowWordmarkInChrome)
            {
                Image wm = HypersTheme.GetWordmark();
                if (wm != null)
                {
                    int h = 18;
                    int w = (int)Math.Round(wm.Width * (h / (double)wm.Height));
                    g.DrawImage(wm, new Rectangle(tx, (ChromeHeight - h) / 2, w, h));
                    tx += w + 12;
                }
                if (!string.IsNullOrEmpty(ChromeTitle))
                {
                    using (Pen vp = new Pen(HypersTheme.Border, 1f))
                        g.DrawLine(vp, tx, 13, tx, ChromeHeight - 13);
                    tx += 12;
                    Size sz = TextRenderer.MeasureText(g, ChromeTitle, HypersTheme.FontUI);
                    TextRenderer.DrawText(g, ChromeTitle, HypersTheme.FontUI,
                        new Rectangle(tx, 0, Math.Min(360, sz.Width + 12), ChromeHeight),
                        HypersTheme.TextPrimary, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix);
                    tx += Math.Min(360, sz.Width + 12);
                }
            }
            else if (!string.IsNullOrEmpty(ChromeTitle))
            {
                Size sz = TextRenderer.MeasureText(g, ChromeTitle, HypersTheme.FontUIBold);
                TextRenderer.DrawText(g, ChromeTitle, HypersTheme.FontUIBold,
                    new Rectangle(tx, 0, sz.Width + 8, ChromeHeight),
                    HypersTheme.TextPrimary, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix);
                tx += sz.Width + 10;
            }

            if (!string.IsNullOrEmpty(ChromeSubtitle))
            {
                using (Pen vp = new Pen(HypersTheme.Border, 1f))
                    g.DrawLine(vp, tx, 14, tx, ChromeHeight - 14);
                tx += 12;
                TextRenderer.DrawText(g, ChromeSubtitle, HypersTheme.FontMonoSmall,
                    new Rectangle(tx, 0, 420, ChromeHeight),
                    HypersTheme.TextMuted, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix);
            }

            // Window control buttons
            if (ShowMinimizeButton)
            {
                Rectangle r = MinBtnRect;
                if (_hoverWinBtn == 1) using (SolidBrush b = new SolidBrush(HypersTheme.BgHover)) g.FillRectangle(b, r);
                using (Pen p = new Pen(_hoverWinBtn == 1 ? HypersTheme.TextPrimary : HypersTheme.TextSecondary, 1.3f))
                {
                    int cy = r.Y + r.Height / 2;
                    g.DrawLine(p, r.X + 16, cy, r.X + 27, cy);
                }
            }
            if (ShowMaximizeButton)
            {
                Rectangle r = MaxBtnRect;
                if (_hoverWinBtn == 2) using (SolidBrush b = new SolidBrush(HypersTheme.BgHover)) g.FillRectangle(b, r);
                using (Pen p = new Pen(_hoverWinBtn == 2 ? HypersTheme.TextPrimary : HypersTheme.TextSecondary, 1.2f))
                {
                    int cx = r.X + r.Width / 2;
                    int cy = r.Y + r.Height / 2;
                    g.DrawRectangle(p, cx - 5, cy - 5, 10, 10);
                }
            }
            {
                Rectangle r = CloseBtnRect;
                if (_hoverWinBtn == 3) using (SolidBrush b = new SolidBrush(Color.FromArgb(196, 43, 28))) g.FillRectangle(b, r);
                using (Pen p = new Pen(_hoverWinBtn == 3 ? Color.White : HypersTheme.TextSecondary, 1.35f))
                {
                    int cx = r.X + r.Width / 2;
                    int cy = r.Y + r.Height / 2;
                    g.DrawLine(p, cx - 4.5f, cy - 4.5f, cx + 4.5f, cy + 4.5f);
                    g.DrawLine(p, cx + 4.5f, cy - 4.5f, cx - 4.5f, cy + 4.5f);
                }
            }

            // Crisp outer 1px border
            g.SmoothingMode = SmoothingMode.None;
            using (Pen frame = new Pen(HypersTheme.Border, 1f))
                g.DrawRectangle(frame, 0, 0, this.Width - 1, this.Height - 1);
        }
    }

    // ---------- Crisp Rounded Anti-Aliased Button (Zero GDI+ Buffer Bleed) ----------
    public class HypersButton : Button
    {
        public HypersButtonKind Kind { get; set; } = HypersButtonKind.Secondary;
        public HypersGlyph Glyph { get; set; } = HypersGlyph.None;
        public int CornerRadius { get; set; } = 7;
        public bool ActiveState { get; set; } = false;

        private bool _hovered;
        private bool _pressed;

        public HypersButton()
        {
            this.FlatStyle = FlatStyle.Flat;
            this.FlatAppearance.BorderSize = 0;
            this.UseVisualStyleBackColor = false;
            this.Cursor = Cursors.Hand;
            this.SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override bool ShowFocusCues => false;
        protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hovered = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _pressed = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _pressed = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnPaintBackground(PaintEventArgs pevent) { }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Color parentBg = HypersTheme.ResolveParentBg(this, HypersTheme.BgWindow);

            // Clear entire double-buffer cleanly BEFORE enabling anti-aliasing (fixes GDI+ edge bleed)
            g.SmoothingMode = SmoothingMode.None;
            g.Clear(parentBg);

            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            Color fill, border, fg;
            Font font = (Kind == HypersButtonKind.Primary || Kind == HypersButtonKind.Danger)
                ? HypersTheme.FontUIBold : HypersTheme.FontUI;

            if (!this.Enabled)
            {
                fill = HypersTheme.DisabledBg;
                border = HypersTheme.DisabledBorder;
                fg = HypersTheme.DisabledText;
            }
            else if (ActiveState && Kind == HypersButtonKind.Secondary)
            {
                fill = HypersTheme.BgSelect;
                border = Color.FromArgb(40, 88, 100);
                fg = HypersTheme.AccentCyan;
            }
            else
            {
                switch (Kind)
                {
                    case HypersButtonKind.Primary:
                        fill = _pressed ? HypersTheme.AccentCyanPrs : (_hovered ? HypersTheme.AccentCyanHov : HypersTheme.AccentCyan);
                        border = fill;
                        fg = HypersTheme.BgWindow;
                        break;
                    case HypersButtonKind.Danger:
                        fill = _pressed ? Color.FromArgb(62, 26, 30) : (_hovered ? HypersTheme.DangerBgHov : HypersTheme.DangerBg);
                        border = _hovered ? Color.FromArgb(124, 46, 52) : HypersTheme.DangerBorder;
                        fg = HypersTheme.AccentRed;
                        break;
                    case HypersButtonKind.Ghost:
                        fill = _pressed ? HypersTheme.BgHover : (_hovered ? HypersTheme.BgRaised : parentBg);
                        border = _hovered ? HypersTheme.Border : parentBg;
                        fg = _hovered ? HypersTheme.TextPrimary : HypersTheme.TextSecondary;
                        break;
                    default:
                        fill = _pressed ? HypersTheme.BorderStrong : (_hovered ? HypersTheme.BgHover : HypersTheme.BgRaised);
                        border = _hovered ? HypersTheme.BorderStrong : HypersTheme.Border;
                        fg = HypersTheme.TextPrimary;
                        break;
                }
            }

            RectangleF rect = new RectangleF(0.5f, 0.5f, this.Width - 1f, this.Height - 1f);
            using (GraphicsPath path = HypersTheme.RoundedRectF(rect, CornerRadius))
            {
                using (SolidBrush b = new SolidBrush(fill)) g.FillPath(b, path);
                if (border != fill)
                {
                    using (Pen p = new Pen(border, 1f)) g.DrawPath(p, path);
                }
                else if (this.Focused && this.Enabled && Kind == HypersButtonKind.Primary)
                {
                    using (Pen fp = new Pen(Color.FromArgb(140, 255, 255, 255), 1f)) g.DrawPath(fp, path);
                }
            }

            string cleanText = this.Text ?? string.Empty;
            if (Glyph != HypersGlyph.None)
            {
                Size textSz = string.IsNullOrEmpty(cleanText)
                    ? Size.Empty
                    : TextRenderer.MeasureText(g, cleanText, font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                int iconW = 14;
                int gap = string.IsNullOrEmpty(cleanText) ? 0 : 7;
                int totalW = iconW + gap + textSz.Width;
                int startX = (this.Width - totalW) / 2;
                HypersTheme.DrawGlyph(g, Glyph, new RectangleF(startX, (this.Height - 14) / 2f, 14, 14), fg);
                if (!string.IsNullOrEmpty(cleanText))
                {
                    TextRenderer.DrawText(g, cleanText, font,
                        new Rectangle(startX + iconW + gap, 0, textSz.Width + 6, this.Height),
                        fg, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                }
            }
            else
            {
                TextRenderer.DrawText(g, cleanText, font, this.ClientRectangle, fg,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            }
        }
    }

    // ---------- Crisp Rounded Input (Reliable Placeholder + Clear Button + Focus Ring) ----------
    public class HypersInput : Panel
    {
        public TextBox InnerBox { get; private set; }
        private readonly Label _lblPlaceholder;
        private string _placeholder = "";
        private bool _showSearchIcon = false;
        private bool _showClearButton = false;
        private bool _focused;
        private bool _hovered;
        private bool _clearHovered;

        public string Placeholder
        {
            get => _placeholder;
            set
            {
                _placeholder = value ?? "";
                if (_lblPlaceholder != null)
                {
                    _lblPlaceholder.Text = _placeholder;
                    UpdatePlaceholderVisibility();
                }
            }
        }

        public bool ShowSearchIcon
        {
            get => _showSearchIcon;
            set { _showSearchIcon = value; LayoutInner(); Invalidate(); }
        }

        public bool ShowClearButton
        {
            get => _showClearButton;
            set { _showClearButton = value; LayoutInner(); Invalidate(); }
        }

        public bool ReadOnly
        {
            get => InnerBox.ReadOnly;
            set => InnerBox.ReadOnly = value;
        }

        public override string Text
        {
            get => InnerBox.Text;
            set { InnerBox.Text = value ?? ""; UpdatePlaceholderVisibility(); }
        }

        public event EventHandler InputTextChanged;
        public event KeyEventHandler InputKeyDown;

        private Rectangle ClearBtnRect => new Rectangle(this.Width - 28, 3, 24, this.Height - 6);

        public HypersInput()
        {
            this.Height = 34;
            this.BackColor = HypersTheme.BgWindow;
            this.Cursor = Cursors.IBeam;
            this.SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

            InnerBox = new TextBox
            {
                BorderStyle = BorderStyle.None,
                BackColor = HypersTheme.BgInput,
                ForeColor = HypersTheme.TextPrimary,
                Font = HypersTheme.FontMono
            };

            _lblPlaceholder = new Label
            {
                AutoSize = false,
                BackColor = HypersTheme.BgInput,
                ForeColor = HypersTheme.TextMuted,
                Font = HypersTheme.FontUI,
                TextAlign = ContentAlignment.MiddleLeft,
                Cursor = Cursors.IBeam,
                Visible = false
            };
            _lblPlaceholder.Click += (s, e) => InnerBox.Focus();
            _lblPlaceholder.MouseDown += (s, e) => InnerBox.Focus();
            _lblPlaceholder.MouseEnter += (s, e) => { _hovered = true; Invalidate(); };
            _lblPlaceholder.MouseLeave += (s, e) => { _hovered = false; Invalidate(); };

            InnerBox.GotFocus += (s, e) => { _focused = true; Invalidate(); };
            InnerBox.LostFocus += (s, e) => { _focused = false; Invalidate(); };
            InnerBox.MouseEnter += (s, e) => { _hovered = true; Invalidate(); };
            InnerBox.MouseLeave += (s, e) => { _hovered = false; Invalidate(); };
            InnerBox.TextChanged += (s, e) =>
            {
                UpdatePlaceholderVisibility();
                LayoutInner();
                Invalidate();
                InputTextChanged?.Invoke(this, e);
            };
            InnerBox.KeyDown += (s, e) => InputKeyDown?.Invoke(this, e);

            this.Controls.Add(InnerBox);
            this.Controls.Add(_lblPlaceholder);
            _lblPlaceholder.BringToFront();
            this.Click += (s, e) => InnerBox.Focus();
            LayoutInner();
        }

        private void UpdatePlaceholderVisibility()
        {
            if (_lblPlaceholder == null) return;
            _lblPlaceholder.Visible = string.IsNullOrEmpty(InnerBox.Text) && !string.IsNullOrEmpty(_placeholder);
        }

        protected override void OnResize(EventArgs eventargs) { base.OnResize(eventargs); LayoutInner(); }
        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            InnerBox.Enabled = this.Enabled;
            InnerBox.BackColor = this.Enabled ? HypersTheme.BgInput : HypersTheme.DisabledBg;
            InnerBox.ForeColor = this.Enabled ? HypersTheme.TextPrimary : HypersTheme.DisabledText;
            _lblPlaceholder.BackColor = InnerBox.BackColor;
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hovered = false; _clearHovered = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            bool overClear = _showClearButton && !string.IsNullOrEmpty(InnerBox.Text) && ClearBtnRect.Contains(e.Location);
            if (overClear != _clearHovered)
            {
                _clearHovered = overClear;
                this.Cursor = overClear ? Cursors.Hand : Cursors.IBeam;
                Invalidate();
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left && _showClearButton && !string.IsNullOrEmpty(InnerBox.Text) && ClearBtnRect.Contains(e.Location))
            {
                InnerBox.Text = "";
                InnerBox.Focus();
                return;
            }
            InnerBox.Focus();
        }

        public void LayoutInner()
        {
            if (InnerBox == null) return;
            int leftPad = _showSearchIcon ? 32 : 11;
            int rightPad = (_showClearButton && !string.IsNullOrEmpty(InnerBox.Text)) ? 30 : 10;
            int innerH = InnerBox.PreferredHeight;
            int y = Math.Max(4, (this.Height - innerH) / 2);
            int w = Math.Max(20, this.Width - leftPad - rightPad);

            InnerBox.Location = new Point(leftPad, y);
            InnerBox.Width = w;

            // Leave 3px on left so the blinking caret stays visible in front of the placeholder text
            if (_lblPlaceholder != null)
            {
                _lblPlaceholder.Location = new Point(leftPad + 3, 2);
                _lblPlaceholder.Size = new Size(Math.Max(10, w - 3), Math.Max(14, this.Height - 4));
            }
        }

        protected override void OnPaintBackground(PaintEventArgs pevent) { }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Color parentBg = HypersTheme.ResolveParentBg(this, HypersTheme.BgWindow);

            g.SmoothingMode = SmoothingMode.None;
            g.Clear(parentBg);

            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            Color bg = this.Enabled ? HypersTheme.BgInput : HypersTheme.DisabledBg;
            Color brd = !this.Enabled
                ? HypersTheme.DisabledBorder
                : (_focused ? HypersTheme.AccentCyan : (_hovered ? HypersTheme.BorderStrong : HypersTheme.Border));

            RectangleF r = new RectangleF(0.5f, 0.5f, this.Width - 1f, this.Height - 1f);
            using (GraphicsPath path = HypersTheme.RoundedRectF(r, 7f))
            {
                using (SolidBrush b = new SolidBrush(bg)) g.FillPath(b, path);
                using (Pen p = new Pen(brd, 1f)) g.DrawPath(p, path);
            }

            if (_showSearchIcon)
            {
                HypersTheme.DrawGlyph(g, HypersGlyph.Search, new RectangleF(10, (this.Height - 14) / 2f, 14, 14),
                    _focused ? HypersTheme.AccentCyan : HypersTheme.TextMuted);
            }

            if (_showClearButton && !string.IsNullOrEmpty(InnerBox.Text))
            {
                Rectangle cr = ClearBtnRect;
                if (_clearHovered)
                {
                    using (GraphicsPath cp = HypersTheme.RoundedRectF(new RectangleF(cr.X + 2, cr.Y + 3, cr.Width - 4, cr.Height - 6), 4f))
                    using (SolidBrush hb = new SolidBrush(HypersTheme.BgHover))
                        g.FillPath(hb, cp);
                }
                HypersTheme.DrawGlyph(g, HypersGlyph.Clear,
                    new RectangleF(cr.X + (cr.Width - 12) / 2f, cr.Y + (cr.Height - 12) / 2f, 12, 12),
                    _clearHovered ? HypersTheme.TextPrimary : HypersTheme.TextMuted);
            }
        }
    }

    // ---------- Clean Rounded Card Surface (Zero GDI+ Bleed) ----------
    public class HypersCard : Panel
    {
        public int CornerRadius { get; set; } = 8;
        public Color FillColor { get; set; } = HypersTheme.BgCard;
        public Color BorderColor { get; set; } = HypersTheme.Border;

        public HypersCard()
        {
            this.BackColor = HypersTheme.BgCard;
            this.SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaintBackground(PaintEventArgs e) { }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Color parentBg = HypersTheme.ResolveParentBg(this, HypersTheme.BgWindow);

            g.SmoothingMode = SmoothingMode.None;
            g.Clear(parentBg);

            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            RectangleF r = new RectangleF(0.5f, 0.5f, this.Width - 1f, this.Height - 1f);
            using (GraphicsPath path = HypersTheme.RoundedRectF(r, CornerRadius))
            {
                using (SolidBrush b = new SolidBrush(FillColor)) g.FillPath(b, path);
                using (Pen p = new Pen(BorderColor, 1f)) g.DrawPath(p, path);
            }
        }
    }

    // ---------- Crisp Pill Toggle Switch ----------
    public class HypersToggle : CheckBox
    {
        public Color OnColor { get; set; } = HypersTheme.AccentCyan;
        public bool SwitchOnRight { get; set; } = true;
        private bool _hovered;

        public HypersToggle()
        {
            this.AutoSize = false;
            this.Height = 28;
            this.Cursor = Cursors.Hand;
            this.SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hovered = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnPaintBackground(PaintEventArgs pevent) { }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Color bg = HypersTheme.ResolveParentBg(this, HypersTheme.BgCard);

            g.SmoothingMode = SmoothingMode.None;
            g.Clear(bg);

            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            const float tw = 34f;
            const float th = 18f;
            float ty = (this.Height - th) / 2f;
            float tx = SwitchOnRight ? (this.Width - tw - 2f) : 2f;

            Color trackColor = !this.Enabled
                ? HypersTheme.DisabledBg
                : (this.Checked ? OnColor : (_hovered ? Color.FromArgb(56, 56, 56) : Color.FromArgb(42, 42, 42)));

            using (GraphicsPath track = HypersTheme.RoundedRectF(new RectangleF(tx, ty, tw, th), th / 2f))
            {
                using (SolidBrush tb = new SolidBrush(trackColor)) g.FillPath(tb, track);
                if (!this.Checked)
                {
                    using (Pen bp = new Pen(this.Enabled ? HypersTheme.BorderStrong : HypersTheme.DisabledBorder, 1f))
                        g.DrawPath(bp, track);
                }
            }

            float knobSize = 13f;
            float kx = this.Checked ? (tx + tw - knobSize - 2.5f) : (tx + 2.5f);
            float ky = ty + 2.5f;
            Color knobColor = this.Checked ? HypersTheme.BgWindow : HypersTheme.TextPrimary;
            if (!this.Enabled) knobColor = HypersTheme.DisabledText;
            using (SolidBrush kb = new SolidBrush(knobColor))
                g.FillEllipse(kb, kx, ky, knobSize, knobSize);

            if (!string.IsNullOrEmpty(this.Text))
            {
                Rectangle textRect = SwitchOnRight
                    ? new Rectangle(0, 0, (int)tx - 8, this.Height)
                    : new Rectangle((int)(tx + tw + 10), 0, this.Width - (int)(tx + tw) - 12, this.Height);
                TextRenderer.DrawText(g, this.Text, HypersTheme.FontUI, textRect,
                    this.Enabled ? HypersTheme.TextPrimary : HypersTheme.DisabledText,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            }
        }
    }

    // ---------- Clean Underline Tabs (supports optional tabular counts like "All 7  Send 4") ----------
    public class HypersUnderlineTabs : Control
    {
        private string[] _tabs = new string[0];
        private int[] _counts = null;
        private int _selectedIndex = 0;
        private int _hoverIndex = -1;
        private Rectangle[] _rects = new Rectangle[0];

        public event EventHandler SelectedIndexChanged;

        public string[] Tabs
        {
            get => _tabs;
            set { _tabs = value ?? new string[0]; ComputeRects(); Invalidate(); }
        }

        public void SetCounts(int[] counts)
        {
            _counts = counts;
            ComputeRects();
            Invalidate();
        }

        public int SelectedIndex
        {
            get => _selectedIndex;
            set
            {
                if (value >= 0 && value < _tabs.Length && value != _selectedIndex)
                {
                    _selectedIndex = value;
                    Invalidate();
                    SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
                }
            }
        }

        public HypersUnderlineTabs()
        {
            this.Height = 34;
            this.Cursor = Cursors.Hand;
            this.SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        private void ComputeRects()
        {
            _rects = new Rectangle[_tabs.Length];
            int x = 0;
            for (int i = 0; i < _tabs.Length; i++)
            {
                Size labelSz = TextRenderer.MeasureText(_tabs[i], HypersTheme.FontSmallBold, Size.Empty, TextFormatFlags.NoPadding);
                int countW = 0;
                if (_counts != null && i < _counts.Length)
                {
                    Size cSz = TextRenderer.MeasureText(_counts[i].ToString("N0"), HypersTheme.FontMonoTiny, Size.Empty, TextFormatFlags.NoPadding);
                    countW = 6 + cSz.Width;
                }
                int w = labelSz.Width + countW + 18;
                _rects[i] = new Rectangle(x, 0, w, this.Height);
                x += w + 4;
            }
        }

        protected override void OnResize(EventArgs e) { base.OnResize(e); ComputeRects(); }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int idx = -1;
            for (int i = 0; i < _rects.Length; i++) if (_rects[i].Contains(e.Location)) { idx = i; break; }
            if (idx != _hoverIndex) { _hoverIndex = idx; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e) { _hoverIndex = -1; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            for (int i = 0; i < _rects.Length; i++)
            {
                if (_rects[i].Contains(e.Location)) { SelectedIndex = i; break; }
            }
        }

        protected override void OnPaintBackground(PaintEventArgs pevent) { }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Color bg = HypersTheme.ResolveParentBg(this, HypersTheme.BgWindow);
            g.SmoothingMode = SmoothingMode.None;
            g.Clear(bg);

            using (Pen baseLine = new Pen(HypersTheme.BorderSubtle, 1f))
                g.DrawLine(baseLine, 0, this.Height - 1, this.Width, this.Height - 1);

            for (int i = 0; i < _tabs.Length; i++)
            {
                bool sel = (i == _selectedIndex);
                bool hov = (i == _hoverIndex && !sel);
                Color fg = sel ? HypersTheme.TextPrimary : (hov ? HypersTheme.TextSecondary : HypersTheme.TextMuted);
                Font f = sel ? HypersTheme.FontSmallBold : HypersTheme.FontSmall;

                if (_counts != null && i < _counts.Length)
                {
                    string cntStr = _counts[i].ToString("N0");
                    Size lSz = TextRenderer.MeasureText(g, _tabs[i], f, Size.Empty, TextFormatFlags.NoPadding);
                    Size cSz = TextRenderer.MeasureText(g, cntStr, HypersTheme.FontMonoTiny, Size.Empty, TextFormatFlags.NoPadding);
                    int total = lSz.Width + 6 + cSz.Width;
                    int sx = _rects[i].X + (_rects[i].Width - total) / 2;
                    TextRenderer.DrawText(g, _tabs[i], f, new Rectangle(sx, 0, lSz.Width + 4, this.Height - 2), fg,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                    TextRenderer.DrawText(g, cntStr, HypersTheme.FontMonoTiny,
                        new Rectangle(sx + lSz.Width + 6, 1, cSz.Width + 4, this.Height - 2),
                        sel ? HypersTheme.AccentCyan : HypersTheme.TextDim,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                }
                else
                {
                    TextRenderer.DrawText(g, _tabs[i], f, new Rectangle(_rects[i].X, 0, _rects[i].Width, this.Height - 2), fg,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                }

                if (sel)
                {
                    using (SolidBrush acc = new SolidBrush(HypersTheme.AccentCyan))
                        g.FillRectangle(acc, _rects[i].X + 6, this.Height - 2, _rects[i].Width - 12, 2);
                }
            }
        }
    }

    // ---------- Left Icon Navigation Rail (HYPERS Client Craft, Clean Geometry) ----------
    public class HypersNavRail : Control
    {
        public int SelectedIndex { get; private set; } = 0;
        private int _hoverIndex = -1;
        private int _queueBadge = 0;
        private readonly string[] _labels = { "Live Capture", "Filters & Rules", "Send Queue", "Activity Log", "Auto Replay" };
        private readonly Rectangle[] _itemRects = new Rectangle[5];
        private readonly ToolTip _tip = new ToolTip();

        public event EventHandler SelectedIndexChanged;

        public int QueueBadge
        {
            get => _queueBadge;
            set { if (_queueBadge != value) { _queueBadge = value; Invalidate(); } }
        }

        public HypersNavRail()
        {
            this.Width = 64;
            this.Dock = DockStyle.Left;
            this.BackColor = HypersTheme.BgRail;
            this.Cursor = Cursors.Hand;
            this.SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

            for (int i = 0; i < 5; i++)
            {
                _itemRects[i] = new Rectangle(10, 74 + i * 54, 44, 44);
            }
        }

        public void SelectTab(int index)
        {
            if (index >= 0 && index < _labels.Length && index != SelectedIndex)
            {
                SelectedIndex = index;
                Invalidate();
                SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int idx = -1;
            for (int i = 0; i < _itemRects.Length; i++) if (_itemRects[i].Contains(e.Location)) { idx = i; break; }
            if (idx != _hoverIndex)
            {
                _hoverIndex = idx;
                _tip.SetToolTip(this, idx >= 0 ? _labels[idx] : "");
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e) { _hoverIndex = -1; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            for (int i = 0; i < _itemRects.Length; i++)
            {
                if (_itemRects[i].Contains(e.Location)) { SelectTab(i); break; }
            }
        }

        protected override void OnPaintBackground(PaintEventArgs pevent) { }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.None;
            g.Clear(HypersTheme.BgRail);

            using (Pen rightLine = new Pen(HypersTheme.BorderSubtle, 1f))
                g.DrawLine(rightLine, this.Width - 1, 0, this.Width - 1, this.Height);

            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;

            // Official HYPERS Bolt at top
            Image bolt = HypersTheme.GetBolt();
            if (bolt != null)
            {
                int bh = 30;
                int bw = (int)Math.Round(bolt.Width * (bh / (double)bolt.Height));
                g.DrawImage(bolt, new Rectangle((this.Width - bw) / 2, 16, bw, bh));
            }

            // Subtle divider under bolt
            g.SmoothingMode = SmoothingMode.None;
            using (Pen div = new Pen(HypersTheme.BorderSubtle, 1f))
                g.DrawLine(div, 16, 58, this.Width - 17, 58);

            g.SmoothingMode = SmoothingMode.AntiAlias;
            for (int i = 0; i < _itemRects.Length; i++)
            {
                Rectangle r = _itemRects[i];
                bool sel = (i == SelectedIndex);
                bool hov = (i == _hoverIndex && !sel);

                RectangleF rf = new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1f, r.Height - 1f);
                if (sel)
                {
                    using (GraphicsPath p = HypersTheme.RoundedRectF(rf, 8f))
                    {
                        using (SolidBrush fb = new SolidBrush(Color.FromArgb(24, 38, 43))) g.FillPath(fb, p);
                        using (Pen bp = new Pen(Color.FromArgb(40, 74, 84), 1f)) g.DrawPath(bp, p);
                    }
                }
                else if (hov)
                {
                    using (GraphicsPath p = HypersTheme.RoundedRectF(rf, 8f))
                    using (SolidBrush fb = new SolidBrush(HypersTheme.BgRaised)) g.FillPath(fb, p);
                }

                Color iconCol = sel ? HypersTheme.AccentCyan : (hov ? HypersTheme.TextPrimary : HypersTheme.TextMuted);
                DrawRailIcon(g, i, r, iconCol);

                // Clean numeric badge on Send Queue when non-empty
                if (i == 2 && _queueBadge > 0)
                {
                    string bText = _queueBadge > 99 ? "99+" : _queueBadge.ToString();
                    int bw = bText.Length > 2 ? 22 : (bText.Length == 2 ? 18 : 15);
                    RectangleF br = new RectangleF(r.Right - bw + 2, r.Y - 2, bw, 15);
                    using (GraphicsPath bp = HypersTheme.RoundedRectF(br, 7f))
                    using (SolidBrush bb = new SolidBrush(HypersTheme.AccentCyan))
                        g.FillPath(bb, bp);
                    TextRenderer.DrawText(g, bText, new Font("Segoe UI", 7F, FontStyle.Bold),
                        Rectangle.Round(br), HypersTheme.BgWindow,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                }
            }
        }

        private static void DrawRailIcon(Graphics g, int idx, Rectangle r, Color col)
        {
            float cx = r.X + r.Width / 2f;
            float cy = r.Y + r.Height / 2f;
            using (Pen p = new Pen(col, 1.65f))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                p.LineJoin = LineJoin.Round;

                switch (idx)
                {
                    case 0: // Live Capture pulse
                        g.DrawLines(p, new[] {
                            new PointF(cx - 9, cy),
                            new PointF(cx - 5, cy),
                            new PointF(cx - 2.5f, cy - 6.5f),
                            new PointF(cx + 2f, cy + 6.5f),
                            new PointF(cx + 5f, cy),
                            new PointF(cx + 9, cy)
                        });
                        break;
                    case 1: // Filters sliders
                        g.DrawLine(p, cx - 8, cy - 5, cx + 8, cy - 5);
                        g.DrawLine(p, cx - 8, cy, cx + 8, cy);
                        g.DrawLine(p, cx - 8, cy + 5, cx + 8, cy + 5);
                        using (SolidBrush b = new SolidBrush(col))
                        {
                            g.FillEllipse(b, cx - 4, cy - 7.1f, 4.4f, 4.4f);
                            g.FillEllipse(b, cx + 1, cy - 2.2f, 4.4f, 4.4f);
                            g.FillEllipse(b, cx - 5, cy + 2.8f, 4.4f, 4.4f);
                        }
                        break;
                    case 2: // Send Queue
                        g.DrawPolygon(p, new[] {
                            new PointF(cx - 8, cy - 1),
                            new PointF(cx + 8, cy - 7),
                            new PointF(cx + 2, cy + 8),
                            new PointF(cx - 1, cy + 2)
                        });
                        break;
                    case 3: // Activity Log terminal
                        g.DrawLines(p, new[] {
                            new PointF(cx - 7, cy - 4.5f),
                            new PointF(cx - 2, cy),
                            new PointF(cx - 7, cy + 4.5f)
                        });
                        g.DrawLine(p, cx + 1, cy + 4.5f, cx + 7.5f, cy + 4.5f);
                        break;
                    case 4: // Auto Replay bolt
                        g.DrawPolygon(p, new[] {
                            new PointF(cx + 1.5f, cy - 8f),
                            new PointF(cx - 5f, cy + 1f),
                            new PointF(cx - 0.5f, cy + 1f),
                            new PointF(cx - 1.5f, cy + 8f),
                            new PointF(cx + 5f, cy - 1f),
                            new PointF(cx + 0.5f, cy - 1f)
                        });
                        break;
                }
            }
        }
    }

    // ---------- Resizable Hairline Splitter for Inspector Drawer ----------
    public class HypersSplitter : Control
    {
        public Panel TargetRightPanel { get; set; }
        public int MinPanelWidth { get; set; } = 320;
        public int MaxPanelWidth { get; set; } = 680;

        private bool _hovered;
        private bool _dragging;
        private int _dragStartX;
        private int _dragStartWidth;

        public HypersSplitter()
        {
            this.Width = 5;
            this.Dock = DockStyle.Right;
            this.Cursor = Cursors.VSplit;
            this.SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hovered = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left && TargetRightPanel != null)
            {
                _dragging = true;
                _dragStartX = Control.MousePosition.X;
                _dragStartWidth = TargetRightPanel.Width;
                Invalidate();
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_dragging && TargetRightPanel != null)
            {
                int dx = _dragStartX - Control.MousePosition.X;
                int maxAllowed = Math.Min(MaxPanelWidth, (this.Parent != null ? this.Parent.Width - 480 : MaxPanelWidth));
                int next = Math.Max(MinPanelWidth, Math.Min(Math.Max(MinPanelWidth, maxAllowed), _dragStartWidth + dx));
                if (next != TargetRightPanel.Width)
                {
                    TargetRightPanel.Width = next;
                }
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_dragging) { _dragging = false; Invalidate(); }
        }

        protected override void OnPaintBackground(PaintEventArgs pevent) { }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.None;
            g.Clear(HypersTheme.BgWindow);
            Color lineCol = _dragging ? HypersTheme.AccentCyan : (_hovered ? HypersTheme.BorderStrong : HypersTheme.BorderSubtle);
            using (Pen p = new Pen(lineCol, _dragging ? 2f : 1f))
                g.DrawLine(p, this.Width / 2, 0, this.Width / 2, this.Height);
        }
    }

    // ---------- Custom Syntax-Highlighted Hex + ASCII Inspector with Interactive Byte Decoder ----------
    public class HypersHexView : Control
    {
        private byte[] _data = new byte[0];
        private readonly VScrollBar _vScroll;
        private int _bytesPerRow = 8;
        private int _selectedOffset = -1;
        private int _hoverOffset = -1;
        private const int HeaderHeight = 26;
        private const int FooterHeight = 26;
        private const int RowHeight = 20;
        private const int MaxDisplayBytes = 8192;

        // Cached column metrics
        private int _hexStartX = 56;
        private int _asciiStartX = 260;
        private int _byteCellW = 20;
        private int _asciiCharW = 8;

        public HypersHexView()
        {
            this.BackColor = HypersTheme.BgWindow;
            this.TabStop = true;
            this.SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

            _vScroll = new VScrollBar
            {
                Dock = DockStyle.Right,
                Visible = false,
                SmallChange = 1,
                LargeChange = 8
            };
            _vScroll.Scroll += (s, e) => Invalidate();
            HypersTheme.ApplyDarkScrollbar(_vScroll);
            this.Controls.Add(_vScroll);
        }

        public void SetData(byte[] bytes)
        {
            _data = bytes ?? new byte[0];
            _selectedOffset = _data.Length > 0 ? 0 : -1;
            _hoverOffset = -1;
            _vScroll.Value = 0;
            RecomputeLayout();
            Invalidate();
        }

        private int DisplayLen => Math.Min(_data.Length, MaxDisplayBytes);
        private int TotalRows => DisplayLen == 0 ? 0 : (DisplayLen + _bytesPerRow - 1) / _bytesPerRow;
        private int VisibleRows => Math.Max(1, (this.Height - HeaderHeight - FooterHeight - 8) / RowHeight);

        private void RecomputeLayout()
        {
            int usableW = this.Width - (_vScroll.Visible ? _vScroll.Width : 0) - 16;
            if (usableW >= 540) _bytesPerRow = 16;
            else if (usableW >= 420) _bytesPerRow = 12;
            else _bytesPerRow = 8;

            _hexStartX = 52;
            _byteCellW = 21;
            _asciiCharW = 8;

            int groupGaps = (_bytesPerRow - 1) / 4;
            _asciiStartX = _hexStartX + _bytesPerRow * _byteCellW + groupGaps * 6 + 10;

            int total = TotalRows;
            int vis = VisibleRows;
            if (total > vis)
            {
                _vScroll.Maximum = total - 1;
                _vScroll.LargeChange = vis;
                _vScroll.Visible = true;
                if (_vScroll.Value > total - vis) _vScroll.Value = Math.Max(0, total - vis);
            }
            else
            {
                _vScroll.Visible = false;
                _vScroll.Value = 0;
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            RecomputeLayout();
        }

        private int ByteX(int col)
        {
            return _hexStartX + col * _byteCellW + (col / 4) * 6;
        }

        private int AsciiX(int col)
        {
            return _asciiStartX + col * _asciiCharW;
        }

        private int HitTestOffset(Point pt)
        {
            if (DisplayLen == 0) return -1;
            if (pt.Y < HeaderHeight + 4 || pt.Y >= this.Height - FooterHeight) return -1;

            int row = _vScroll.Value + (pt.Y - HeaderHeight - 4) / RowHeight;
            if (row < 0 || row >= TotalRows) return -1;

            for (int col = 0; col < _bytesPerRow; col++)
            {
                int off = row * _bytesPerRow + col;
                if (off >= DisplayLen) break;
                int bx = ByteX(col);
                if (pt.X >= bx - 1 && pt.X < bx + _byteCellW) return off;
                int ax = AsciiX(col);
                if (pt.X >= ax && pt.X < ax + _asciiCharW) return off;
            }
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int off = HitTestOffset(e.Location);
            if (off != _hoverOffset)
            {
                _hoverOffset = off;
                this.Cursor = off >= 0 ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hoverOffset != -1) { _hoverOffset = -1; Invalidate(); }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            this.Focus();
            int off = HitTestOffset(e.Location);
            if (off >= 0)
            {
                _selectedOffset = off;
                Invalidate();
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (!_vScroll.Visible) return;
            int step = e.Delta > 0 ? -3 : 3;
            int maxVal = Math.Max(0, TotalRows - VisibleRows);
            _vScroll.Value = Math.Max(0, Math.Min(maxVal, _vScroll.Value + step));
            Invalidate();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.Control && e.KeyCode == Keys.C && _data.Length > 0)
            {
                try
                {
                    StringBuilder sb = new StringBuilder(_data.Length * 3);
                    for (int i = 0; i < _data.Length; i++)
                    {
                        if (i > 0) sb.Append(' ');
                        sb.Append(_data[i].ToString("X2"));
                    }
                    Clipboard.SetText(sb.ToString());
                }
                catch { }
            }
        }

        protected override void OnPaintBackground(PaintEventArgs pevent) { }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.None;
            g.Clear(HypersTheme.BgWindow);

            int contentW = this.Width - (_vScroll.Visible ? _vScroll.Width : 0);

            // 1. Pinned Header Strip
            using (SolidBrush hb = new SolidBrush(HypersTheme.BgCard))
                g.FillRectangle(hb, 0, 0, contentW, HeaderHeight);
            using (Pen hp = new Pen(HypersTheme.BorderSubtle, 1f))
                g.DrawLine(hp, 0, HeaderHeight - 1, contentW, HeaderHeight - 1);

            TextRenderer.DrawText(g, "OFF", HypersTheme.FontMonoTiny, new Rectangle(10, 0, 38, HeaderHeight),
                HypersTheme.TextDim, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding);
            for (int c = 0; c < _bytesPerRow; c++)
            {
                TextRenderer.DrawText(g, c.ToString("X2"), HypersTheme.FontMonoTiny,
                    new Rectangle(ByteX(c), 0, _byteCellW, HeaderHeight),
                    HypersTheme.TextDim, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding);
            }
            TextRenderer.DrawText(g, "ASCII", HypersTheme.FontMonoTiny, new Rectangle(_asciiStartX, 0, 60, HeaderHeight),
                HypersTheme.TextDim, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding);

            // 2. Rows
            int len = DisplayLen;
            if (len == 0)
            {
                TextRenderer.DrawText(g, "No payload bytes", HypersTheme.FontSmall,
                    new Rectangle(0, HeaderHeight, contentW, this.Height - HeaderHeight - FooterHeight),
                    HypersTheme.TextDim, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
            else
            {
                int firstRow = _vScroll.Value;
                int maxRows = VisibleRows + 1;
                int yBase = HeaderHeight + 4;

                for (int r = 0; r < maxRows; r++)
                {
                    int rowIdx = firstRow + r;
                    if (rowIdx >= TotalRows) break;
                    int y = yBase + r * RowHeight;
                    if (y + RowHeight > this.Height - FooterHeight) break;

                    int rowOff = rowIdx * _bytesPerRow;
                    TextRenderer.DrawText(g, rowOff.ToString("X4"), HypersTheme.FontMonoSmall,
                        new Rectangle(10, y, 40, RowHeight),
                        HypersTheme.TextDim, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding);

                    for (int c = 0; c < _bytesPerRow; c++)
                    {
                        int off = rowOff + c;
                        if (off >= len) break;

                        byte b = _data[off];
                        bool isPrintable = (b >= 32 && b <= 126);
                        bool isSel = (off == _selectedOffset);
                        bool isHov = (off == _hoverOffset && !isSel);

                        int bx = ByteX(c);
                        int ax = AsciiX(c);

                        if (isSel)
                        {
                            using (SolidBrush sb = new SolidBrush(Color.FromArgb(26, 58, 68)))
                            {
                                g.FillRectangle(sb, bx - 2, y + 1, _byteCellW - 1, RowHeight - 2);
                                g.FillRectangle(sb, ax - 1, y + 1, _asciiCharW + 1, RowHeight - 2);
                            }
                            using (Pen sp = new Pen(HypersTheme.AccentCyan, 1f))
                                g.DrawRectangle(sp, bx - 2, y + 1, _byteCellW - 2, RowHeight - 3);
                        }
                        else if (isHov)
                        {
                            using (SolidBrush hb2 = new SolidBrush(HypersTheme.BgRaised))
                            {
                                g.FillRectangle(hb2, bx - 2, y + 1, _byteCellW - 1, RowHeight - 2);
                                g.FillRectangle(hb2, ax - 1, y + 1, _asciiCharW + 1, RowHeight - 2);
                            }
                        }

                        Color hexCol = isSel
                            ? HypersTheme.AccentCyan
                            : (b == 0 ? HypersTheme.TextDim : (isPrintable ? HypersTheme.AccentCyanSoft : Color.FromArgb(214, 214, 214)));

                        TextRenderer.DrawText(g, b.ToString("X2"), HypersTheme.FontMonoSmall,
                            new Rectangle(bx, y, _byteCellW, RowHeight),
                            hexCol, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding);

                        char ch = isPrintable ? (char)b : '.';
                        Color ascCol = isSel
                            ? HypersTheme.AccentCyan
                            : (isPrintable ? HypersTheme.TextPrimary : Color.FromArgb(62, 62, 62));

                        TextRenderer.DrawText(g, ch.ToString(), HypersTheme.FontMonoSmall,
                            new Rectangle(ax, y, _asciiCharW + 2, RowHeight),
                            ascCol, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding);
                    }
                }
            }

            // 3. Bottom Interactive Decoder Bar (Offset / u8 / u16LE / u32LE)
            int fy = this.Height - FooterHeight;
            using (SolidBrush fb = new SolidBrush(HypersTheme.BgCard))
                g.FillRectangle(fb, 0, fy, this.Width, FooterHeight);
            using (Pen fp = new Pen(HypersTheme.BorderSubtle, 1f))
                g.DrawLine(fp, 0, fy, this.Width, fy);

            int inspectOff = _hoverOffset >= 0 ? _hoverOffset : _selectedOffset;
            if (inspectOff >= 0 && inspectOff < _data.Length)
            {
                byte u8 = _data[inspectOff];
                string dec = $"Off 0x{inspectOff:X4}   u8 {u8}";
                if (inspectOff + 2 <= _data.Length)
                {
                    ushort u16 = BitConverter.ToUInt16(_data, inspectOff);
                    dec += $"   u16 {u16}";
                }
                if (inspectOff + 4 <= _data.Length)
                {
                    uint u32 = BitConverter.ToUInt32(_data, inspectOff);
                    dec += $"   u32 {u32}";
                }
                TextRenderer.DrawText(g, dec, HypersTheme.FontMonoTiny,
                    new Rectangle(10, fy, this.Width - 20, FooterHeight),
                    HypersTheme.TextSecondary, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            }
            else
            {
                TextRenderer.DrawText(g, "Hover or click a byte to decode LE values", HypersTheme.FontTiny,
                    new Rectangle(10, fy, this.Width - 20, FooterHeight),
                    HypersTheme.TextDim, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding);
            }
        }
    }

    // ---------- Custom Dark Stepper (- [ N ] +) ----------
    public class HypersStepper : Panel
    {
        public int Minimum { get; set; } = 1;
        public int Maximum { get; set; } = 9999;
        private int _value = 1;
        private int _hoverSide = 0; // -1=minus, 1=plus

        public event EventHandler ValueChanged;

        public int Value
        {
            get => _value;
            set
            {
                int clamped = Math.Max(Minimum, Math.Min(Maximum, value));
                if (clamped != _value)
                {
                    _value = clamped;
                    Invalidate();
                    ValueChanged?.Invoke(this, EventArgs.Empty);
                }
            }
        }

        public HypersStepper()
        {
            this.Size = new Size(92, 30);
            this.Cursor = Cursors.Hand;
            this.SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        private Rectangle MinusRect => new Rectangle(1, 1, 26, this.Height - 2);
        private Rectangle PlusRect => new Rectangle(this.Width - 27, 1, 26, this.Height - 2);

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!this.Enabled) return;
            int s = MinusRect.Contains(e.Location) ? -1 : (PlusRect.Contains(e.Location) ? 1 : 0);
            if (s != _hoverSide) { _hoverSide = s; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e) { _hoverSide = 0; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (!this.Enabled || e.Button != MouseButtons.Left) return;
            if (MinusRect.Contains(e.Location)) Value = _value - 1;
            else if (PlusRect.Contains(e.Location)) Value = _value + 1;
        }

        protected override void OnPaintBackground(PaintEventArgs pevent) { }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Color bg = HypersTheme.ResolveParentBg(this, HypersTheme.BgCard);

            g.SmoothingMode = SmoothingMode.None;
            g.Clear(bg);

            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            RectangleF r = new RectangleF(0.5f, 0.5f, this.Width - 1f, this.Height - 1f);
            using (GraphicsPath path = HypersTheme.RoundedRectF(r, 6f))
            {
                using (SolidBrush fb = new SolidBrush(this.Enabled ? HypersTheme.BgInput : HypersTheme.DisabledBg))
                    g.FillPath(fb, path);

                if (this.Enabled && _hoverSide != 0)
                {
                    g.SetClip(path);
                    Rectangle hr = _hoverSide == -1 ? MinusRect : PlusRect;
                    using (SolidBrush hb = new SolidBrush(HypersTheme.BgHover)) g.FillRectangle(hb, hr);
                    g.ResetClip();
                }

                using (Pen bp = new Pen(this.Enabled ? HypersTheme.Border : HypersTheme.DisabledBorder, 1f))
                    g.DrawPath(bp, path);
            }

            g.SmoothingMode = SmoothingMode.None;
            using (Pen sep = new Pen(HypersTheme.BorderSubtle, 1f))
            {
                g.DrawLine(sep, 27, 4, 27, this.Height - 5);
                g.DrawLine(sep, this.Width - 28, 4, this.Width - 28, this.Height - 5);
            }

            Color minusCol = !this.Enabled ? HypersTheme.DisabledText : (_hoverSide == -1 ? HypersTheme.AccentCyan : HypersTheme.TextSecondary);
            Color plusCol  = !this.Enabled ? HypersTheme.DisabledText : (_hoverSide == 1 ? HypersTheme.AccentCyan : HypersTheme.TextSecondary);
            Color valCol   = !this.Enabled ? HypersTheme.DisabledText : HypersTheme.TextPrimary;

            TextRenderer.DrawText(g, "−", HypersTheme.FontUIBold, MinusRect, minusCol,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            TextRenderer.DrawText(g, "+", HypersTheme.FontUIBold, PlusRect, plusCol,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            TextRenderer.DrawText(g, _value.ToString(), HypersTheme.FontMonoBold,
                new Rectangle(27, 0, this.Width - 54, this.Height), valCol,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }

    // ---------- Clean Empty State Overlay ----------
    public class HypersEmptyState : Control
    {
        public string Title { get; set; } = "No packets captured";
        public string Subtitle { get; set; } = "Press Start or F5 to begin intercepting traffic.";
        public bool ShowPulseGlyph { get; set; } = true;

        public HypersEmptyState()
        {
            this.BackColor = HypersTheme.BgInput;
            this.SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaintBackground(PaintEventArgs pevent) { }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.None;
            g.Clear(this.BackColor);

            int cx = this.Width / 2;
            int cy = this.Height / 2 - 12;

            if (ShowPulseGlyph)
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                RectangleF badge = new RectangleF(cx - 22, cy - 52, 44, 44);
                using (GraphicsPath p = HypersTheme.RoundedRectF(badge, 10f))
                {
                    using (SolidBrush b = new SolidBrush(HypersTheme.BgCard)) g.FillPath(b, p);
                    using (Pen pen = new Pen(HypersTheme.Border, 1f)) g.DrawPath(pen, p);
                }
                using (Pen wp = new Pen(HypersTheme.TextMuted, 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                {
                    float iy = cy - 30;
                    g.DrawLines(wp, new[] {
                        new PointF(cx - 10, iy),
                        new PointF(cx - 5.5f, iy),
                        new PointF(cx - 2.5f, iy - 7f),
                        new PointF(cx + 2.2f, iy + 7f),
                        new PointF(cx + 5.5f, iy),
                        new PointF(cx + 10, iy)
                    });
                }
            }

            TextRenderer.DrawText(g, Title, HypersTheme.FontSection,
                new Rectangle(20, cy + 4, this.Width - 40, 24),
                HypersTheme.TextPrimary, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

            TextRenderer.DrawText(g, Subtitle, HypersTheme.FontSmall,
                new Rectangle(20, cy + 28, this.Width - 40, 22),
                HypersTheme.TextMuted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }
    }

    // ---------- Modern Dark Context Menu Renderer ----------
    public class HypersMenuRenderer : ToolStripProfessionalRenderer
    {
        public HypersMenuRenderer() : base(new HypersMenuColors()) { this.RoundedEdges = false; }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            using (Pen pen = new Pen(HypersTheme.BorderStrong, 1f))
                e.Graphics.DrawRectangle(pen, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            Rectangle r = new Rectangle(3, 1, e.Item.Width - 6, e.Item.Height - 2);
            if (e.Item.Selected)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (GraphicsPath p = HypersTheme.RoundedRectF(new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1f, r.Height - 1f), 5f))
                using (SolidBrush b = new SolidBrush(HypersTheme.BgHover))
                    e.Graphics.FillPath(b, p);
            }
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            int y = e.Item.Height / 2;
            using (Pen pen = new Pen(HypersTheme.Border, 1f))
                e.Graphics.DrawLine(pen, 10, y, e.Item.Width - 10, y);
        }
    }

    internal class HypersMenuColors : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground => HypersTheme.BgRaised;
        public override Color MenuBorder => HypersTheme.BorderStrong;
        public override Color MenuItemBorder => Color.Transparent;
        public override Color MenuItemSelected => HypersTheme.BgHover;
        public override Color ImageMarginGradientBegin => HypersTheme.BgRaised;
        public override Color ImageMarginGradientMiddle => HypersTheme.BgRaised;
        public override Color ImageMarginGradientEnd => HypersTheme.BgRaised;
    }
}
