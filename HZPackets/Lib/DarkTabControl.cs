using System;
using System.Drawing;
using System.Windows.Forms;

namespace HZPackets.Lib
{
    public class DarkTabControl : TabControl
    {
        private int _hoverIndex = -1;

        public DarkTabControl()
        {
            this.SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            this.DrawMode = TabDrawMode.Normal;
            this.SizeMode = TabSizeMode.Fixed;
            this.ItemSize = new Size(76, 28);
            this.Padding = new Point(10, 4);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int idx = -1;
            for (int i = 0; i < this.TabCount; i++)
            {
                if (this.GetTabRect(i).Contains(e.Location))
                {
                    idx = i;
                    break;
                }
            }
            if (idx != _hoverIndex)
            {
                _hoverIndex = idx;
                this.Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hoverIndex != -1)
            {
                _hoverIndex = -1;
                this.Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            using (SolidBrush bg = new SolidBrush(HypersTheme.BgRaised))
            {
                g.FillRectangle(bg, this.ClientRectangle);
            }

            // Content body frame
            Rectangle pageArea = this.DisplayRectangle;
            Rectangle frameRect = new Rectangle(
                Math.Max(0, pageArea.X - 1),
                Math.Max(0, pageArea.Y - 1),
                Math.Min(this.Width - 1, pageArea.Width + 2),
                Math.Min(this.Height - 1, pageArea.Height + 2));

            using (SolidBrush bodyBg = new SolidBrush(HypersTheme.BgInput))
            {
                g.FillRectangle(bodyBg, frameRect);
            }
            using (Pen borderPen = new Pen(HypersTheme.Border, 1F))
            {
                g.DrawRectangle(borderPen, frameRect);
            }

            for (int i = 0; i < this.TabCount; i++)
            {
                Rectangle tabRect = this.GetTabRect(i);
                bool selected = (i == this.SelectedIndex);
                bool hovered = (i == _hoverIndex && !selected);

                Color tabBg = selected ? HypersTheme.BgCard : (hovered ? Color.FromArgb(26, 26, 30) : HypersTheme.BgRaised);
                Color tabFg = selected ? HypersTheme.TextPrimary : (hovered ? Color.FromArgb(212, 212, 216) : HypersTheme.TextSecondary);

                using (SolidBrush tb = new SolidBrush(tabBg))
                {
                    g.FillRectangle(tb, tabRect);
                }

                if (selected)
                {
                    // Clean 2px solid HYPERS cyan underline (no glow)
                    using (SolidBrush accent = new SolidBrush(HypersTheme.AccentCyan))
                    {
                        g.FillRectangle(accent, tabRect.X, tabRect.Bottom - 2, tabRect.Width, 2);
                    }
                }

                Font f = selected ? HypersTheme.FontSmallBold : HypersTheme.FontUI;
                TextRenderer.DrawText(
                    g,
                    this.TabPages[i].Text,
                    f,
                    tabRect,
                    tabFg,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            }
        }
    }
}
