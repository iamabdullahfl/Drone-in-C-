using System;
using System.Drawing;

namespace Drone;

public enum CircleMethod { Rectangular = 0, Polar = 1, Symmetric = 2, Midpoint = 3, Bresenham = 4 }

public static class CircleRectangular
{
    public static void Draw(Bitmap canvas, int xc, int yc, int r, Color color,
        CircleMethod method = CircleMethod.Midpoint)
    {
        switch (method)
        {
            case CircleMethod.Polar: DrawPolar(canvas, xc, yc, r, color); break;
            case CircleMethod.Symmetric: DrawSymmetric(canvas, xc, yc, r, color); break;
            case CircleMethod.Midpoint: DrawMidpoint(canvas, xc, yc, r, color); break;
            case CircleMethod.Bresenham: DrawBresenham(canvas, xc, yc, r, color); break;
            default: DrawRectangular(canvas, xc, yc, r, color); break;
        }
    }

    public static void DrawRectangular(Bitmap canvas, int xc, int yc, int r, Color color, double step = 0.01)
    {
        if (r <= 0) { Plot(canvas, xc, yc, color); return; }
        double rSquared = (double)r * r;
        for (double x = -r; x <= r; x += Math.Max(0.001, step))
        {
            double y = Math.Sqrt(Math.Max(0.0, rSquared - x * x));
            Plot(canvas, xc + x, yc + y, color); Plot(canvas, xc + x, yc - y, color);
        }
        for (double y = -r; y <= r; y += Math.Max(0.001, step))
        {
            double x = Math.Sqrt(Math.Max(0.0, rSquared - y * y));
            Plot(canvas, xc + x, yc + y, color); Plot(canvas, xc - x, yc + y, color);
        }
    }

    public static void DrawPolar(Bitmap canvas, int xc, int yc, int r, Color color)
    {
        if (r <= 0) { Plot(canvas, xc, yc, color); return; }
        double step = 1.0 / r;
        for (double theta = 0; theta <= 2 * Math.PI; theta += step)
            Plot(canvas, xc + r * Math.Cos(theta), yc + r * Math.Sin(theta), color);
    }

    public static void DrawSymmetric(Bitmap canvas, int xc, int yc, int r, Color color)
    {
        if (r <= 0) { Plot(canvas, xc, yc, color); return; }
        double stepDegrees = (180.0 / Math.PI) / r;
        for (double theta = 0; theta <= 45; theta += stepDegrees)
        {
            double a = theta * Math.PI / 180.0;
            PlotSymmetric(canvas, xc, yc, (int)Math.Round(r * Math.Cos(a)),
                (int)Math.Round(r * Math.Sin(a)), color);
        }
    }

    public static void DrawMidpoint(Bitmap canvas, int xc, int yc, int r, Color color)
    {
        if (r <= 0) { Plot(canvas, xc, yc, color); return; }
        int x = 0, y = r, p = 1 - r;
        PlotSymmetric(canvas, xc, yc, x, y, color);
        while (x < y)
        {
            x++;
            if (p < 0) p += 2 * x + 1;
            else { y--; p += 2 * x + 1 - 2 * y; }
            PlotSymmetric(canvas, xc, yc, x, y, color);
        }
    }

    public static void DrawBresenham(Bitmap canvas, int xc, int yc, int r, Color color)
    {
        if (r <= 0) { Plot(canvas, xc, yc, color); return; }
        int x = 0, y = r, d = 3 - 2 * r;
        while (x <= y)
        {
            PlotSymmetric(canvas, xc, yc, x, y, color);
            if (d < 0) d += 4 * x + 6;
            else { d += 4 * (x - y) + 10; y--; }
            x++;
        }
    }

    private static void PlotSymmetric(Bitmap canvas, int xc, int yc, int x, int y, Color color)
    {
        Plot(canvas, xc + x, yc + y, color); Plot(canvas, xc - x, yc + y, color);
        Plot(canvas, xc + x, yc - y, color); Plot(canvas, xc - x, yc - y, color);
        Plot(canvas, xc + y, yc + x, color); Plot(canvas, xc - y, yc + x, color);
        Plot(canvas, xc + y, yc - x, color); Plot(canvas, xc - y, yc - x, color);
    }

    private static void Plot(Bitmap canvas, double x, double y, Color color)
    {
        int px = (int)Math.Round(x), py = (int)Math.Round(y);
        if (px >= 0 && px < canvas.Width && py >= 0 && py < canvas.Height)
            canvas.SetPixel(px, py, color);
    }
}
