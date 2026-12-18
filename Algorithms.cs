using System;
using System.Collections.Generic;
using System.Drawing;

namespace Drone;

public static class Algorithms
{
    public static List<Point> Basic(int x1, int y1, int x2, int y2)
    {
        var pts = new List<Point>();
        int dx = x2 - x1;
        int dy = y2 - y1;

        if (dx == 0)
        {
            if (dy == 0) { pts.Add(new Point(x1, y1)); return pts; }
            int vs = dy > 0 ? 1 : -1;
            for (int y = y1; y != y2 + vs; y += vs) pts.Add(new Point(x1, y));
            return pts;
        }

        double m = (double)dy / dx;
        double c = y1 - m * x1;
        if (Math.Abs(m) <= 1)
        {
            int step = x2 >= x1 ? 1 : -1;
            for (int x = x1; x != x2 + step; x += step)
            {
                double y = m * x + c;
                pts.Add(new Point(x, (int)Math.Round(y, MidpointRounding.AwayFromZero)));
            }
        }
        else
        {
            int step = y2 >= y1 ? 1 : -1;
            for (int y = y1; y != y2 + step; y += step)
            {
                double x = (y - c) / m;
                pts.Add(new Point((int)Math.Round(x, MidpointRounding.AwayFromZero), y));
            }
        }
        return pts;
    }

    public static List<Point> Incremental(int x1, int y1, int x2, int y2)
    {
        var pts = new List<Point>();
        int dx = x2 - x1, dy = y2 - y1;
        if (dx == 0 && dy == 0) { pts.Add(new Point(x1, y1)); return pts; }
        if (dx == 0)
        {
            int step = y2 > y1 ? 1 : -1;
            for (int y = y1; y != y2 + step; y += step) pts.Add(new Point(x1, y));
            return pts;
        }

        double m = (double)dy / dx;
        if (Math.Abs(m) <= 1)
        {
            int step = dx > 0 ? 1 : -1;
            double y = y1;
            for (int x = x1; x != x2 + step; x += step)
            {
                pts.Add(new Point(x, (int)Math.Round(y, MidpointRounding.AwayFromZero)));
                y += m * step;
            }
        }
        else
        {
            int step = dy > 0 ? 1 : -1;
            double invM = 1.0 / m, x = x1;
            for (int y = y1; y != y2 + step; y += step)
            {
                pts.Add(new Point((int)Math.Round(x, MidpointRounding.AwayFromZero), y));
                x += invM * step;
            }
        }
        return pts;
    }

    public static List<Point> DDA(int x1, int y1, int x2, int y2)
    {
        var pts = new List<Point>();
        int dx = x2 - x1, dy = y2 - y1;
        int steps = Math.Max(Math.Abs(dx), Math.Abs(dy));
        if (steps == 0) { pts.Add(new Point(x1, y1)); return pts; }

        double xInc = (double)dx / steps, yInc = (double)dy / steps;
        double x = x1, y = y1;
        for (int i = 0; i <= steps; i++)
        {
            pts.Add(new Point((int)Math.Round(x, MidpointRounding.AwayFromZero),
                              (int)Math.Round(y, MidpointRounding.AwayFromZero)));
            x += xInc; y += yInc;
        }
        return pts;
    }

    public static List<Point> Bresenham(int x1, int y1, int x2, int y2)
    {
        var pts = new List<Point>();
        int dx = Math.Abs(x2 - x1), dy = Math.Abs(y2 - y1);
        int sx = x2 >= x1 ? 1 : -1, sy = y2 >= y1 ? 1 : -1;
        int x = x1, y = y1;

        if (dx >= dy)
        {
            int p = 2 * dy - dx;
            for (int i = 0; i <= dx; i++)
            {
                pts.Add(new Point(x, y));
                if (p < 0) p += 2 * dy;
                else { y += sy; p += 2 * (dy - dx); }
                x += sx;
            }
        }
        else
        {
            int p = 2 * dx - dy;
            for (int i = 0; i <= dy; i++)
            {
                pts.Add(new Point(x, y));
                if (p < 0) p += 2 * dx;
                else { x += sx; p += 2 * (dx - dy); }
                y += sy;
            }
        }
        return pts;
    }
}
