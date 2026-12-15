using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace JamaatHush.Widget
{
    static class Ui
    {
        public static readonly Color Bg = Color.FromArgb(24, 26, 33);
        public static readonly Color Card = Color.FromArgb(36, 39, 49);
        public static readonly Color CardHover = Color.FromArgb(50, 54, 67);
        public static readonly Color Fg = Color.FromArgb(240, 243, 250);
        public static readonly Color Dim = Color.FromArgb(150, 158, 176);
        public static readonly Color Accent = Color.FromArgb(76, 141, 246);
        public static readonly Color Danger = Color.FromArgb(179, 38, 30);
        public static readonly Color DangerHover = Color.FromArgb(206, 52, 44);
        public static readonly Color Amber = Color.FromArgb(245, 166, 35);
        public static readonly Color Green = Color.FromArgb(46, 204, 113);
        public static readonly Color Red = Color.FromArgb(231, 76, 60);

        public static string Glyph(int codePoint) { return char.ConvertFromUtf32(codePoint); }
        public static readonly string SpeakerIcon = char.ConvertFromUtf32(0x1F50A);
        public static readonly string MutedIcon = char.ConvertFromUtf32(0x1F507);

        public static GraphicsPath Round(RectangleF r, float radius)
        {
            GraphicsPath p = new GraphicsPath();
            float d = radius * 2;
            if (d > r.Width) d = r.Width;
            if (d > r.Height) d = r.Height;
            if (d <= 0.1f) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void FillRound(Graphics g, Color color, RectangleF r, float radius)
        {
            using (GraphicsPath p = Round(r, radius))
            using (SolidBrush b = new SolidBrush(color))
                g.FillPath(b, p);
        }

        public static void DrawRound(Graphics g, Color color, float width, RectangleF r, float radius)
        {
            using (GraphicsPath p = Round(r, radius))
            using (Pen pen = new Pen(color, width))
                g.DrawPath(pen, p);
        }

        public static Font MakeFont(float size, FontStyle style)
        {
            try { return new Font("Segoe UI", size, style); }
            catch { return new Font(FontFamily.GenericSansSerif, size, style); }
        }

        public static Font MakeMono(float size, FontStyle style)
        {
            try { return new Font("Consolas", size, style); }
            catch { return new Font(FontFamily.GenericMonospace, size, style); }
        }

        public static Font MakeEmoji(float size)
        {
            try { return new Font("Segoe UI Emoji", size, FontStyle.Regular); }
            catch
            {
                try { return new Font("Segoe UI Symbol", size, FontStyle.Regular); }
                catch { return new Font(FontFamily.GenericSansSerif, size, FontStyle.Regular); }
            }
        }

        // Dialog styling helpers
        public static Label Lbl(string text, int x, int y, int w, int h, Font f, Color? color)
        {
            Label l = new Label();
            l.Text = text;
            l.AutoSize = false;
            l.Location = new Point(x, y);
            l.Size = new Size(w, h);
            l.Font = f;
            l.ForeColor = color.HasValue ? color.Value : Color.FromArgb(30, 30, 30);
            l.BackColor = Color.Transparent;
            return l;
        }

        public static TextBox Txt(int x, int y, int w, string text)
        {
            TextBox t = new TextBox();
            t.Location = new Point(x, y);
            t.Width = w;
            t.Text = text ?? "";
            t.Font = MakeFont(9.5f, FontStyle.Regular);
            return t;
        }

        public static Button Btn(string text, int x, int y, int w, int h)
        {
            Button b = new Button();
            b.Text = text;
            b.Location = new Point(x, y);
            b.Size = new Size(w, h);
            b.Font = MakeFont(9.5f, FontStyle.Regular);
            b.FlatStyle = FlatStyle.System;
            b.UseVisualStyleBackColor = true;
            return b;
        }

        public static string ValidatePin(string pin, string confirm)
        {
            if (pin == null) pin = "";
            if (pin.Length < 4 || pin.Length > 10) return "PIN must be 4 to 10 digits";
            foreach (char c in pin) if (c < '0' || c > '9') return "PIN must use digits only";
            if (pin != confirm) return "The two PINs do not match";
            return "";
        }
    }
}
