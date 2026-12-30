using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace HZInjector
{
    public enum HypersButtonKind
    {
        Primary,
        Secondary,
        Ghost
    }

    public enum HypersGlyph
    {
        None,
        Play,
        Folder,
        Refresh,
        Search,
        Clear
    }

    public static class HypersTheme
    {
        // Authentic HYPERS Carbon/Obsidian Palette (pure neutral, aligned with HYPERS Client)
        public static readonly Color BgWindow       = Color.FromArgb(10, 10, 10);      // #0A0A0A
        public static readonly Color BgPanel        = Color.FromArgb(18, 18, 18);      // #121212
        public static readonly Color BgCard         = Color.FromArgb(22, 22, 22);      // #161616
        public static readonly Color BgInput        = Color.FromArgb(14, 14, 14);      // #0E0E0E
        public static readonly Color BgRaised       = Color.FromArgb(28, 28, 28);      // #1C1C1C
        public static readonly Color BgHover        = Color.FromArgb(37, 37, 37);      // #252525
        public static readonly Color BgRowAlt       = Color.FromArgb(16, 16, 16);      // #101010
        public static readonly Color BgRowHover     = Color.FromArgb(23, 23, 23);      // #171717
        public static readonly Color BgSelect       = Color.FromArgb(20, 39, 45);      // #14272D
        public static readonly Color BorderSubtle   = Color.FromArgb(27, 27, 27);      // #1B1B1B
        public static readonly Color Border         = Color.FromArgb(38, 38, 38);      // #262626
        public static readonly Color BorderStrong   = Color.FromArgb(58, 58, 58);      // #3A3A3A

        public static readonly Color AccentCyan     = Color.FromArgb(34, 211, 238);    // #22D3EE
        public static readonly Color AccentCyanHov  = Color.FromArgb(66, 224, 246);    // #42E0F6
        public static readonly Color AccentCyanPrs  = Color.FromArgb(20, 184, 212);    // #14B8D4
        public static readonly Color AccentLime     = Color.FromArgb(124, 232, 91);    // #7CE85B
        public static readonly Color AccentRed      = Color.FromArgb(255, 90, 90);     // #FF5A5A
        public static readonly Color AccentAmber    = Color.FromArgb(245, 158, 11);    // #F59E0B

        public static readonly Color TextPrimary    = Color.FromArgb(245, 245, 245);   // #F5F5F5
        public static readonly Color TextSecondary  = Color.FromArgb(168, 168, 168);   // #A8A8A8
        public static readonly Color TextMuted      = Color.FromArgb(110, 110, 110);   // #6E6E6E
        public static readonly Color TextDim        = Color.FromArgb(76, 76, 76);      // #4C4C4C
        public static readonly Color DisabledBg     = Color.FromArgb(20, 20, 20);
        public static readonly Color DisabledText   = Color.FromArgb(76, 76, 76);
        public static readonly Color DisabledBorder = Color.FromArgb(30, 30, 30);

        private static readonly string MonoFamily = ResolveMonoFamily();

        public static readonly Font FontTitle       = new Font("Segoe UI", 13.5F, FontStyle.Bold);
        public static readonly Font FontSection     = new Font("Segoe UI", 10F, FontStyle.Bold);
        public static readonly Font FontUIBold      = new Font("Segoe UI", 9F, FontStyle.Bold);
        public static readonly Font FontUI          = new Font("Segoe UI", 9F, FontStyle.Regular);
        public static readonly Font FontSmallBold   = new Font("Segoe UI", 8.25F, FontStyle.Bold);
        public static readonly Font FontSmall       = new Font("Segoe UI", 8.25F, FontStyle.Regular);
        public static readonly Font FontMono        = new Font(MonoFamily, 8.75F, FontStyle.Regular);
        public static readonly Font FontMonoBold    = new Font(MonoFamily, 8.75F, FontStyle.Bold);
        public static readonly Font FontMonoSmall   = new Font(MonoFamily, 8.25F, FontStyle.Regular);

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
                            if (s != null) { _icon = new Icon(s); return _icon; }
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
                    int roundPref = 2;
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
            dg.ColumnHeadersDefaultCellStyle.Padding = new Padding(10, 0, 10, 0);

            dg.DefaultCellStyle.BackColor = BgInput;
            dg.DefaultCellStyle.ForeColor = TextPrimary;
            dg.DefaultCellStyle.SelectionBackColor = BgSelect;
            dg.DefaultCellStyle.SelectionForeColor = TextPrimary;
            dg.DefaultCellStyle.Font = FontUI;
            dg.DefaultCellStyle.Padding = new Padding(10, 0, 10, 0);

            dg.AlternatingRowsDefaultCellStyle.BackColor = BgRowAlt;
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
                        g.FillPolygon(b, new[] {
                            new PointF(cx - 3.2f, cy - 4.6f),
                            new PointF(cx - 3.2f, cy + 4.6f),
                            new PointF(cx + 4.6f, cy)
                        });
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
                case HypersGlyph.Refresh:
                    using (Pen p = new Pen(color, 1.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    {
                        g.DrawArc(p, cx - 4.8f, cy - 4.8f, 9.6f, 9.6f, 35, 285);
                        g.DrawLine(p, cx + 2.6f, cy - 5.1f, cx + 4.8f, cy - 2.2f);
                        g.DrawLine(p, cx + 4.8f, cy - 2.2f, cx + 1.5f, cy - 1.9f);
                    }
                    break;
                case HypersGlyph.Clear:
                    using (Pen p = new Pen(color, 1.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    {
                        g.DrawLine(p, cx - 3.8f, cy - 3.8f, cx + 3.8f, cy + 3.8f);
                        g.DrawLine(p, cx + 3.8f, cy - 3.8f, cx - 3.8f, cy + 3.8f);
                    }
                    break;
            }
        }
    }

    public class HypersForm : Form
    {
        protected int ChromeHeight { get; set; } = 44;
        protected string ChromeTitle { get; set; } = "";
        protected string ChromeRightNote { get; set; } = "";
        protected bool ShowMinimizeButton { get; set; } = true;
        private int _hoverWinBtn = 0;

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
        private Rectangle MinBtnRect => ShowMinimizeButton ? new Rectangle(this.Width - 87, 1, 43, ChromeHeight - 2) : Rectangle.Empty;

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int hit = CloseBtnRect.Contains(e.Location) ? 3 : ((ShowMinimizeButton && MinBtnRect.Contains(e.Location)) ? 1 : 0);
            if (hit != _hoverWinBtn) { _hoverWinBtn = hit; Invalidate(new Rectangle(this.Width - 100, 0, 100, ChromeHeight)); }
        }

        protected override void OnMouseLeave(EventArgs e) { _hoverWinBtn = 0; Invalidate(new Rectangle(this.Width - 100, 0, 100, ChromeHeight)); base.OnMouseLeave(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            if (CloseBtnRect.Contains(e.Location)) { this.Close(); return; }
            if (ShowMinimizeButton && MinBtnRect.Contains(e.Location)) { this.WindowState = FormWindowState.Minimized; return; }
            if (e.Y <= ChromeHeight) { ReleaseCapture(); SendMessage(this.Handle, 0xA1, 0x2, 0); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.None;
            g.Clear(HypersTheme.BgWindow);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;

            using (Pen sep = new Pen(HypersTheme.BorderSubtle, 1f))
                g.DrawLine(sep, 0, ChromeHeight - 1, this.Width, ChromeHeight - 1);

            int x = 18;
            Image wm = HypersTheme.GetWordmark();
            if (wm != null)
            {
                int h = 18;
                int w = (int)Math.Round(wm.Width * (h / (double)wm.Height));
                g.DrawImage(wm, new Rectangle(x, (ChromeHeight - h) / 2, w, h));
                x += w + 12;
            }
            if (!string.IsNullOrEmpty(ChromeTitle))
            {
                using (Pen vp = new Pen(HypersTheme.Border, 1f))
                    g.DrawLine(vp, x, 13, x, ChromeHeight - 13);
                x += 12;
                TextRenderer.DrawText(g, ChromeTitle, HypersTheme.FontUI,
                    new Rectangle(x, 0, 220, ChromeHeight), HypersTheme.TextSecondary,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix);
            }
            if (!string.IsNullOrEmpty(ChromeRightNote))
            {
                int rightLim = ShowMinimizeButton ? 96 : 52;
                TextRenderer.DrawText(g, ChromeRightNote, HypersTheme.FontMonoSmall,
                    new Rectangle(x + 10, 0, this.Width - x - rightLim - 18, ChromeHeight), HypersTheme.TextMuted,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.NoPrefix);
            }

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

            g.SmoothingMode = SmoothingMode.None;
            using (Pen frame = new Pen(HypersTheme.Border, 1f))
                g.DrawRectangle(frame, 0, 0, this.Width - 1, this.Height - 1);
        }
    }

    public class HypersButton : Button
    {
        public HypersButtonKind Kind { get; set; } = HypersButtonKind.Secondary;
        public HypersGlyph Glyph { get; set; } = HypersGlyph.None;
        public int CornerRadius { get; set; } = 7;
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
        protected override void OnPaintBackground(PaintEventArgs pevent) { }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Color parentBg = HypersTheme.ResolveParentBg(this, HypersTheme.BgWindow);

            g.SmoothingMode = SmoothingMode.None;
            g.Clear(parentBg);

            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            Color fill, border, fg;
            Font font = (Kind == HypersButtonKind.Primary) ? HypersTheme.FontUIBold : HypersTheme.FontUI;
            if (!this.Enabled)
            {
                fill = HypersTheme.DisabledBg; border = HypersTheme.DisabledBorder; fg = HypersTheme.DisabledText;
            }
            else if (Kind == HypersButtonKind.Primary)
            {
                fill = _pressed ? HypersTheme.AccentCyanPrs : (_hovered ? HypersTheme.AccentCyanHov : HypersTheme.AccentCyan);
                border = fill; fg = HypersTheme.BgWindow;
            }
            else if (Kind == HypersButtonKind.Ghost)
            {
                fill = _pressed ? HypersTheme.BgHover : (_hovered ? HypersTheme.BgRaised : parentBg);
                border = _hovered ? HypersTheme.Border : parentBg;
                fg = _hovered ? HypersTheme.TextPrimary : HypersTheme.TextSecondary;
            }
            else
            {
                fill = _pressed ? HypersTheme.BorderStrong : (_hovered ? HypersTheme.BgHover : HypersTheme.BgRaised);
                border = _hovered ? HypersTheme.BorderStrong : HypersTheme.Border;
                fg = HypersTheme.TextPrimary;
            }

            RectangleF rect = new RectangleF(0.5f, 0.5f, this.Width - 1f, this.Height - 1f);
            using (GraphicsPath path = HypersTheme.RoundedRectF(rect, CornerRadius))
            {
                using (SolidBrush b = new SolidBrush(fill)) g.FillPath(b, path);
                if (border != fill) using (Pen p = new Pen(border, 1f)) g.DrawPath(p, path);
            }

            string cleanText = this.Text ?? string.Empty;
            if (Glyph != HypersGlyph.None)
            {
                Size textSz = TextRenderer.MeasureText(g, cleanText, font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                int iconW = 14;
                int gap = string.IsNullOrEmpty(cleanText) ? 0 : 7;
                int totalW = iconW + gap + textSz.Width;
                int startX = (this.Width - totalW) / 2;
                HypersTheme.DrawGlyph(g, Glyph, new RectangleF(startX, (this.Height - 14) / 2f, 14, 14), fg);
                if (!string.IsNullOrEmpty(cleanText))
                    TextRenderer.DrawText(g, cleanText, font, new Rectangle(startX + iconW + gap, 0, textSz.Width + 6, this.Height),
                        fg, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            }
            else
            {
                TextRenderer.DrawText(g, cleanText, font, this.ClientRectangle, fg,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            }
        }
    }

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
            this.Height = 36;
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
            int leftPad = _showSearchIcon ? 34 : 12;
            int rightPad = (_showClearButton && !string.IsNullOrEmpty(InnerBox.Text)) ? 30 : 10;
            int innerH = InnerBox.PreferredHeight;
            int y = Math.Max(4, (this.Height - innerH) / 2);
            int w = Math.Max(20, this.Width - leftPad - rightPad);
            InnerBox.Location = new Point(leftPad, y);
            InnerBox.Width = w;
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

            Color brd = _focused ? HypersTheme.AccentCyan : (_hovered ? HypersTheme.BorderStrong : HypersTheme.Border);
            RectangleF r = new RectangleF(0.5f, 0.5f, this.Width - 1f, this.Height - 1f);
            using (GraphicsPath path = HypersTheme.RoundedRectF(r, 7f))
            {
                using (SolidBrush b = new SolidBrush(HypersTheme.BgInput)) g.FillPath(b, path);
                using (Pen p = new Pen(brd, 1f)) g.DrawPath(p, path);
            }

            if (_showSearchIcon)
                HypersTheme.DrawGlyph(g, HypersGlyph.Search, new RectangleF(11, (this.Height - 14) / 2f, 14, 14),
                    _focused ? HypersTheme.AccentCyan : HypersTheme.TextMuted);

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
}
