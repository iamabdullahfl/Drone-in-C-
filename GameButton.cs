using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace Drone;

public enum GameIcon { None, Missile, Flare, Crate, Camera, Play, Restart, Exit }

/// <summary>Compact tactile cockpit controls with clear states, icons and keyboard caps.</summary>
public static class GameButton
{
    public static void Draw(Graphics g, Rectangle r, string text, Color accent, string key = "",
        GameIcon icon = GameIcon.None, bool hover = false, bool pressed = false,
        bool selected = false, bool enabled = true, float cooldown = 0f)
    {
        if (r.Width < 12 || r.Height < 18) return;
        if (!enabled)
        {
            accent = Color.FromArgb(105, 112, 118);
            hover = pressed = selected = false;
        }

        int lip = Math.Max(3, r.Height / 10);
        int sink = pressed ? Math.Max(1, lip - 1) : 0;
        var face = new Rectangle(r.X, r.Y + sink, r.Width, r.Height - lip - sink);
        int cut = Math.Clamp(face.Height / 5, 4, 12);

        using (var basePath = Chamfer(new Rectangle(r.X, r.Y + lip, r.Width, r.Height - lip), cut))
        using (var baseBrush = new SolidBrush(Color.FromArgb(255, 7, 12, 17)))
            g.FillPath(baseBrush, basePath);

        using var path = Chamfer(face, cut);
        Color top = hover ? Color.FromArgb(72, 91, 104) : Color.FromArgb(43, 58, 70);
        using (var fill = new LinearGradientBrush(face, top, Color.FromArgb(18, 27, 36), 90f))
            g.FillPath(fill, path);

        using (var inset = new Pen(Color.FromArgb(85, 220, 235, 238), 1f))
            g.DrawLine(inset, face.X + cut + 3, face.Y + 3, face.Right - cut - 3, face.Y + 3);

        using (var strip = new SolidBrush(accent))
            g.FillRectangle(strip, face.X + cut, face.Bottom - 4, Math.Max(1, face.Width - 2 * cut), 3);

        if (cooldown > 0f)
        {
            float amount = Math.Clamp(cooldown, 0f, 1f);
            using var shade = new SolidBrush(Color.FromArgb(105, 0, 0, 0));
            g.FillRectangle(shade, face.X + 2, face.Y + 2,
                Math.Max(0, (int)((face.Width - 4) * amount)), Math.Max(0, face.Height - 4));
        }

        bool lit = hover || selected;
        using (var edge = new Pen(lit ? Color.FromArgb(255, 255, 213, 105) : Color.FromArgb(175, accent), lit ? 2f : 1.2f))
            g.DrawPath(edge, path);

        Color ink = enabled ? Color.FromArgb(242, 247, 247) : Color.FromArgb(150, 158, 163);
        int left = face.X + 9;
        int right = face.Right - 8;

        if (!string.IsNullOrWhiteSpace(key))
        {
            using var keyFont = new Font("Consolas", 10f, FontStyle.Bold, GraphicsUnit.Pixel);
            int kw = (int)Math.Ceiling(g.MeasureString(key, keyFont).Width) + 8;
            kw = Math.Min(kw, Math.Max(18, face.Width / 3));
            var cap = new Rectangle(right - kw, face.Y + 5, kw, Math.Min(16, face.Height - 8));
            using var capBrush = new SolidBrush(Color.FromArgb(230, 226, 233, 230));
            using var capInk = new SolidBrush(Color.FromArgb(255, 20, 31, 39));
            g.FillRectangle(capBrush, cap);
            DrawCentered(g, key, keyFont, capInk, cap);
            right = cap.Left - 5;
        }

        if (icon != GameIcon.None)
        {
            int size = Math.Clamp(Math.Min(18, face.Height - 14), 10, 18);
            DrawIcon(g, icon, new Rectangle(left, face.Y + (face.Height - size) / 2 - 1, size, size), enabled ? accent : ink);
            left += size + 6;
        }

        var labelArea = new RectangleF(left, face.Y + 1, Math.Max(10, right - left), Math.Max(12, face.Height - 4));
        float fontSize = Math.Min(18f, face.Height * 0.42f);
        Font labelFont = new("Bahnschrift", fontSize, FontStyle.Bold, GraphicsUnit.Pixel);
        while (fontSize > 8f && g.MeasureString(text, labelFont).Width > labelArea.Width)
        {
            labelFont.Dispose();
            fontSize -= 0.5f;
            labelFont = new Font("Bahnschrift", fontSize, FontStyle.Bold, GraphicsUnit.Pixel);
        }
        using (labelFont)
        using (var brush = new SolidBrush(ink))
            DrawCentered(g, text, labelFont, brush, labelArea);
    }

    private static void DrawCentered(Graphics g, string text, Font font, Brush brush, RectangleF area)
    {
        using var format = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
            FormatFlags = StringFormatFlags.NoWrap,
            Trimming = StringTrimming.EllipsisCharacter
        };
        g.DrawString(text, font, brush, area, format);
    }

    public static GraphicsPath Chamfer(Rectangle r, int c)
    {
        var p = new GraphicsPath();
        if (r.Width <= 0 || r.Height <= 0) return p;
        c = Math.Clamp(c, 1, Math.Max(1, Math.Min(r.Width, r.Height) / 2));
        p.AddPolygon(new[]
        {
            new Point(r.X + c, r.Y), new Point(r.Right, r.Y), new Point(r.Right, r.Bottom - c),
            new Point(r.Right - c, r.Bottom), new Point(r.X, r.Bottom), new Point(r.X, r.Y + c)
        });
        return p;
    }

    private static void DrawIcon(Graphics g, GameIcon icon, Rectangle r, Color c)
    {
        using var b = new SolidBrush(c);
        using var p = new Pen(c, 2f);
        int x = r.X, y = r.Y, s = r.Width, m = s / 2;
        switch (icon)
        {
            case GameIcon.Missile:
                g.FillPolygon(b, new[] { new Point(x + s - 1, y), new Point(x + s - 4, y + m), new Point(x + m, y + 4) });
                g.DrawLine(p, x + 3, y + s - 3, x + s - 4, y + 4);
                g.DrawLine(p, x, y + s - 7, x + 7, y + s - 1);
                break;
            case GameIcon.Flare:
                for (int i = 0; i < 8; i++)
                {
                    double a = i * Math.PI / 4;
                    g.DrawLine(p, x + m, y + m, x + m + (float)Math.Cos(a) * m, y + m + (float)Math.Sin(a) * m);
                }
                break;
            case GameIcon.Crate:
                g.DrawRectangle(p, x + 1, y + 1, s - 3, s - 3);
                g.DrawLine(p, x + 1, y + 1, x + s - 2, y + s - 2);
                g.DrawLine(p, x + s - 2, y + 1, x + 1, y + s - 2);
                break;
            case GameIcon.Camera:
                g.FillRectangle(b, x, y + 4, s - 5, s - 8);
                g.FillPolygon(b, new[] { new Point(x + s - 6, y + m), new Point(x + s - 1, y + 3), new Point(x + s - 1, y + s - 3) });
                break;
            case GameIcon.Play:
                g.FillPolygon(b, new[] { new Point(x + 3, y + 1), new Point(x + s - 1, y + m), new Point(x + 3, y + s - 1) });
                break;
            case GameIcon.Restart:
                g.DrawArc(p, x + 2, y + 2, Math.Max(1, s - 4), Math.Max(1, s - 4), 30, 290);
                g.FillPolygon(b, new[] { new Point(x + s - 6, y + 2), new Point(x + s - 1, y + 3), new Point(x + s - 2, y + 9) });
                break;
            case GameIcon.Exit:
                g.DrawLine(p, x + 3, y + 3, x + s - 3, y + s - 3);
                g.DrawLine(p, x + s - 3, y + 3, x + 3, y + s - 3);
                break;
        }
    }
}
