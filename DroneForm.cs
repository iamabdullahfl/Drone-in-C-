using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Drone;

public sealed partial class DroneForm : Form
{
    private readonly PictureBox view = new() { Dock = DockStyle.Fill, BackColor = Color.White };
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 30 };
    private readonly Random random = new();
    private readonly List<Hurdle> hurdles = new();
    private readonly List<Vec3> rockets = new();
    private Bitmap? frame;

    private double droneX;
    private double droneY = 1.9;
    private double droneZ;
    private double pitch;
    private double roll;
    private double yaw;
    private double rotorAngle;
    private double elapsed;

    private bool cruising;
    private bool obstacleWarning;
    private bool collision;
    private bool spaceHeld;
    private bool forwardHeld;
    private bool backHeld;
    private bool upHeld;
    private bool downHeld;
    private bool shopKeyHeld;
    private bool cameraKeyHeld;

    private string algorithmName = "Bresenham";

    private int score;
    private int points;
    private int rocketAmmo = 5;
    private int engineLevel;
    private int shieldCharges;
    private int activeCamera = -1;

    private bool shopOpen;
    private bool paused;
    private double fireCooldown;

    private Rectangle resumeButtonRect;
    private Rectangle restartButtonRect;
    private Rectangle exitButtonRect;
    private Rectangle pausePanelRect;
    private int pauseSelection;

    private double throttle = 0.55;

    private const double MaxSpeed = 0.42;
    private const double MinAlt = 1.5;
    private const double MaxAlt = 7.2;

    private bool dragThrottle, dragKnob;
    private PointF knob;

    private const float KnobMax = 40f;
    private const float PadReach = 95f;

    private Rectangle trackRect;
    private Point padCenter;
    private int lastHoverId = -1;

    private Rectangle shopButtonRect;
    private Rectangle fireButtonRect;
    private Rectangle gameHudRect;
    private Rectangle cameraStatusRect;

    private readonly Rectangle[] cameraButtonRects = new Rectangle[6];
    private Rectangle shopPanelRect;
    private readonly Rectangle[] shopItemRects = new Rectangle[3];

    private static readonly string[] CameraNames =
    {
        "Front Left",
        "Front Right",
        "Left Side",
        "Right Side",
        "Rear Left",
        "Rear Right"
    };

    private static readonly Color[] CameraColors =
    {
        Color.FromArgb(35, 177, 210),
        Color.FromArgb(244, 158, 59),
        Color.FromArgb(94, 171, 98),
        Color.FromArgb(180, 111, 205),
        Color.FromArgb(226, 190, 63),
        Color.FromArgb(75, 127, 215)
    };

    private static readonly double[] CameraXs = { -0.50, 0.50 };
    private static readonly double[] CameraZs = { -0.62, 0.0, 0.62 };

    public DroneForm()
    {
        Text = "Drone";
        MinimumSize = new Size(1080, 760);
        Size = new Size(1440, 900);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(235, 244, 248);
        KeyPreview = true;
        DoubleBuffered = true;

        view.Paint += (_, e) =>
        {
            if (frame != null)
                e.Graphics.DrawImageUnscaled(frame, 0, 0);
        };

        view.MouseDown += OnMouseDownPanel;
        view.MouseMove += OnMouseMovePanel;
        view.MouseUp += (_, _) => ReleaseMouse();
        view.MouseLeave += (_, _) =>
        {
            ReleaseMouse();
            if (lastHoverId != -1)
            {
                lastHoverId = -1;
                Render();
            }
        };

        Controls.Add(view);

        KeyDown += OnKeyDown;
        KeyUp += OnKeyUp;

        Resize += (_, _) => Render();

        GenerateHurdles();
        SpawnBoss();

        timer.Tick += (_, _) => UpdateSimulation();
        timer.Start();

        Shown += (_, _) => Render();
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape)
        {
            if (shopOpen)
            {
                shopOpen = false;
            }
            else
            {
                paused = !paused;
                if (paused)
                {
                    pauseSelection = 0;
                    ClearMovementInput();
                }
            }

            Render();
            e.Handled = true;
            return;
        }

        if (paused)
        {
            switch (e.KeyCode)
            {
                case Keys.Up:
                case Keys.W:
                    pauseSelection = (pauseSelection + 2) % 3;
                    break;

                case Keys.Down:
                case Keys.S:
                    pauseSelection = (pauseSelection + 1) % 3;
                    break;

                case Keys.Enter:
                case Keys.Space:
                    ActivatePauseSelection();
                    break;

                case Keys.D1:
                    pauseSelection = 0;
                    break;

                case Keys.D2:
                    pauseSelection = 1;
                    break;

                case Keys.D3:
                    pauseSelection = 2;
                    break;

                case Keys.R:
                    ResetRun();
                    break;
            }

            Render();
            e.Handled = true;
            return;
        }

        switch (e.KeyCode)
        {
            case Keys.W:
            case Keys.D:
            case Keys.Right:
                forwardHeld = true;
                break;

            case Keys.A:
            case Keys.Left:
                backHeld = true;
                break;

            case Keys.Up:
                upHeld = true;
                break;

            case Keys.Down:
                downHeld = true;
                break;

            case Keys.PageUp:
                throttle = Math.Min(1.0, throttle + 0.05);
                break;

            case Keys.PageDown:
                throttle = Math.Max(0.0, throttle - 0.05);
                break;

            case Keys.Space:
                if (!spaceHeld && !collision)
                    cruising = !cruising;
                spaceHeld = true;
                break;

            case Keys.R:
                ResetRun();
                break;

            case Keys.D1:
                algorithmName = "Basic";
                break;

            case Keys.D2:
                algorithmName = "Incremental";
                break;

            case Keys.D3:
                algorithmName = "DDA";
                break;

            case Keys.D4:
                algorithmName = "Bresenham";
                break;

            case Keys.F1:
                activeCamera = 0;
                break;

            case Keys.F2:
                activeCamera = 1;
                break;

            case Keys.F3:
                activeCamera = 2;
                break;

            case Keys.F4:
                activeCamera = 3;
                break;

            case Keys.F5:
                activeCamera = 4;
                break;

            case Keys.F6:
                activeCamera = 5;
                break;

            case Keys.C:
                if (!cameraKeyHeld)
                    activeCamera = (activeCamera + 1) % 6;
                cameraKeyHeld = true;
                break;

            case Keys.X:
                activeCamera = -1;
                break;

            case Keys.B:
                if (!shopKeyHeld)
                    shopOpen = !shopOpen;
                shopKeyHeld = true;
                break;

            case Keys.G:
                DeployFlare();
                break;

            case Keys.F:
                FireRocket();
                break;
        }

        e.Handled = true;
    }


    private void ActivatePauseSelection()
    {
        switch (pauseSelection)
        {
            case 0:
                paused = false;
                break;
            case 1:
                ResetRun();
                break;
            case 2:
                Close();
                break;
        }
    }

    private void ClearMovementInput()
    {
        forwardHeld = false;
        backHeld = false;
        upHeld = false;
        downHeld = false;
        spaceHeld = false;
        cruising = false;
        knob = PointF.Empty;
        dragKnob = false;
        dragThrottle = false;
    }

    private void ResetRunBase()
    {
        droneX = 0;
        droneY = 1.9;
        droneZ = 0;
        pitch = 0;
        roll = 0;
        yaw = 0;
        rotorAngle = 0;
        elapsed = 0;

        GenerateHurdles();
        rockets.Clear();

        collision = false;
        obstacleWarning = false;
        cruising = false;
        paused = false;
        shopOpen = false;

        score = 0;
        points = 0;
        rocketAmmo = 5;
        engineLevel = 0;
        shieldCharges = 0;
        activeCamera = -1;
        fireCooldown = 0;
        throttle = 0.55;

        ClearMovementInput();
        Render();
    }

    private void OnKeyUp(object? sender, KeyEventArgs e)
    {
        switch (e.KeyCode)
        {
            case Keys.Space:
                spaceHeld = false;
                break;

            case Keys.B:
                shopKeyHeld = false;
                break;

            case Keys.C:
                cameraKeyHeld = false;
                break;

            case Keys.W:
            case Keys.D:
            case Keys.Right:
                forwardHeld = false;
                break;

            case Keys.A:
            case Keys.Left:
                backHeld = false;
                break;

            case Keys.Up:
                upHeld = false;
                break;

            case Keys.Down:
                downHeld = false;
                break;
        }
    }

    private void OnMouseDownBase(object? sender, MouseEventArgs e)
    {
        UpdateLayout();

        if (paused)
        {
            if (e.Button == MouseButtons.Left)
            {
                if (resumeButtonRect.Contains(e.Location))
                {
                    pauseSelection = 0;
                    ActivatePauseSelection();
                }
                else if (restartButtonRect.Contains(e.Location))
                {
                    pauseSelection = 1;
                    ActivatePauseSelection();
                    return;
                }
                else if (exitButtonRect.Contains(e.Location))
                {
                    pauseSelection = 2;
                    ActivatePauseSelection();
                    return;
                }
            }

            Render();
            return;
        }

        if (e.Button == MouseButtons.Right)
        {
            FireRocket();
            return;
        }

        if (e.Button != MouseButtons.Left)
            return;

        if (shopButtonRect.Contains(e.Location))
        {
            shopOpen = !shopOpen;
            Render();
            return;
        }

        if (shopOpen)
        {
            for (int i = 0; i < shopItemRects.Length; i++)
            {
                if (shopItemRects[i].Contains(e.Location))
                {
                    PurchaseShopItem(i);
                    return;
                }
            }

            shopOpen = false;
            Render();
            return;
        }

        for (int i = 0; i < cameraButtonRects.Length; i++)
        {
            if (cameraButtonRects[i].Contains(e.Location))
            {
                activeCamera = i;
                Render();
                return;
            }
        }

        if (fireButtonRect.Contains(e.Location))
        {
            FireRocket();
            Render();
            return;
        }

        if (Rectangle.Inflate(trackRect, 30, 16).Contains(e.Location))
        {
            dragThrottle = true;
            SetThrottleFromMouse(e.Y);
            return;
        }

        double dx = e.X - padCenter.X;
        double dy = e.Y - padCenter.Y;

        if (Math.Sqrt(dx * dx + dy * dy) <= PadReach)
        {
            dragKnob = true;
            MoveKnob(e.Location);
        }
    }


    private void OnMouseMovePanel(object? sender, MouseEventArgs e)
    {
        if (paused)
        {
            int selection = resumeButtonRect.Contains(e.Location) ? 0 :
                            restartButtonRect.Contains(e.Location) ? 1 :
                            exitButtonRect.Contains(e.Location) ? 2 : pauseSelection;
            if (selection != pauseSelection)
            {
                pauseSelection = selection;
                Render();
            }
            return;
        }

        if (dragThrottle)
            SetThrottleFromMouse(e.Y);
        else if (dragKnob)
            MoveKnob(e.Location);
        else
        {
            int hoverId = GetHudHoverId(e.Location);
            if (hoverId != lastHoverId)
            {
                lastHoverId = hoverId;
                Render();
            }
        }
    }

    private void ReleaseMouse()
    {
        dragThrottle = false;
        dragKnob = false;
        knob = PointF.Empty;
    }

    private void MoveKnob(Point p)
    {
        float dx = p.X - padCenter.X;
        float dy = p.Y - padCenter.Y;

        float d = (float)Math.Sqrt(dx * dx + dy * dy);

        if (d > KnobMax)
        {
            dx *= KnobMax / d;
            dy *= KnobMax / d;
        }

        knob = new PointF(dx, dy);
    }

    private void SetThrottleFromMouse(int y)
    {
        double t = 1.0 - (y - trackRect.Top) / (double)trackRect.Height;
        throttle = Math.Clamp(t, 0.0, 1.0);
    }

    private (double ix, double iy) ReadInput()
    {
        double ix = 0;
        double iy = 0;

        if (forwardHeld) ix += 1;
        if (backHeld) ix -= 1;
        if (upHeld) iy -= 1;
        if (downHeld) iy += 1;

        double ax = knob.X / KnobMax;
        double ay = knob.Y / KnobMax;

        double mag = Math.Sqrt(ax * ax + ay * ay);
        const double dead = 0.18;

        if (mag > dead)
        {
            double k = (mag - dead) / (1 - dead) / mag;

            ix += ax * k;
            iy += ay * k;
        }

        return (
            Math.Clamp(ix, -1, 1),
            Math.Clamp(iy, -1, 1)
        );
    }

    private void UpdateSimulationBase()
    {
        if (paused)
        {
            Render();
            return;
        }

        double dt = timer.Interval / 1000.0;
        elapsed += dt;

        var (ix, iy) = ReadInput();
        double moveX = Math.Abs(ix) > 0.01 ? ix : (cruising ? 1.0 : 0.0);
        bool moving = Math.Abs(moveX) > 0.01 || Math.Abs(iy) > 0.01;

        rotorAngle += moving ? 0.35 + 0.45 * throttle : 0.20;

        double speed = throttle * MaxSpeed * (1.0 + engineLevel * 0.14);
        if (!collision || moveX < 0)
            droneX += moveX * speed;

        fireCooldown = Math.Max(0, fireCooldown - dt);
        droneY = Math.Clamp(droneY - iy * 0.065, MinAlt, MaxAlt);

        obstacleWarning = false;
        bool touchingObstacle = false;

        foreach (var h in hurdles)
        {
            double dx = h.X - droneX;
            bool sameFlightPath = Math.Abs(h.Z - droneZ) < h.Depth * 0.5 + 0.55;
            bool near = dx > -3.0 && dx < 14.0 && sameFlightPath;
            if (near)
                obstacleWarning = true;

            double droneBottom = droneY - 1.1;
            double droneTop = droneY + 0.9;
            double hurdleTop = h.Bottom + h.Height;
            bool horizontalOverlap = Math.Abs(dx) < h.Width * 0.5 + 1.65;
            bool verticalOverlap = droneTop > h.Bottom && droneBottom < hurdleTop;

            if (horizontalOverlap && sameFlightPath && verticalOverlap)
                touchingObstacle = true;
        }

        if (touchingObstacle && shieldCharges > 0)
        {
            shieldCharges--;
            droneX -= 4.5;
            touchingObstacle = false;
        }

        collision = touchingObstacle;
        if (collision)
            cruising = false;

        for (int i = 0; i < hurdles.Count; i++)
        {
            var h = hurdles[i];
            if (h.X < droneX - 14.0)
            {
                h.Reset(random, droneX + random.Next(60, 130));
                hurdles[i] = h;
                score++;
                points += 10;
            }
        }

        UpdateRockets();
        Render();
    }


    private void GenerateHurdles()
    {
        hurdles.Clear();

        for (int i = 0; i < 10; i++)
        {
            var h = new Hurdle();

            h.Reset(
                random,
                droneX + 18 + i * 16 + random.NextDouble() * 5.0
            );

            hurdles.Add(h);
        }
    }

    private void FireRocket()
    {
        if (DroneDown || rocketAmmo <= 0 ||
            fireCooldown > 0 ||
            collision)
            return;

        rockets.Add(
            new Vec3(
                droneX + 3.0,
                droneY,
                droneZ
            )
        );

        rocketAmmo--;
        fireCooldown = 0.35;
        Say("MISSILE AWAY");
    }

    private void UpdateRockets()
    {
        for (int i = rockets.Count - 1; i >= 0; i--)
        {
            Vec3 rocket = rockets[i];

            Vec3 next = new Vec3(
                rocket.X + 0.55,
                rocket.Y,
                rocket.Z
            );

            bool hit = false;

            for (int j = 0; j < hurdles.Count; j++)
            {
                Hurdle h = hurdles[j];

                bool hitX =
                    next.X + 1.38 >= h.X - h.Width * 0.5 &&
                    rocket.X - 0.65 <= h.X + h.Width * 0.5;

                bool hitZ =
                    Math.Abs(next.Z - h.Z) <= h.Depth * 0.5 + 0.25;

                bool hitY =
                    next.Y >= h.Bottom - 0.2 &&
                    next.Y <= h.Bottom + h.Height + 0.2;

                if (!hitX || !hitZ || !hitY)
                    continue;

                h.Reset(
                    random,
                    droneX + random.Next(75, 125)
                );

                hurdles[j] = h;

                points += 5;
                hit = true;
                break;
            }

            if (hit || next.X > droneX + 100)
                rockets.RemoveAt(i);
            else
                rockets[i] = next;
        }
    }

    private void PurchaseShopItem(int item)
    {
        switch (item)
        {
            case 0:
                if (points >= 20)
                {
                    points -= 20;
                    rocketAmmo += 5;
                }
                break;

            case 1:
                if (points >= 50 && engineLevel < 3)
                {
                    points -= 50;
                    engineLevel++;
                }
                break;

            case 2:
                if (points >= 35)
                {
                    points -= 35;
                    shieldCharges++;
                }
                break;
        }

        Render();
    }

    private void Render()
    {
        int w = Math.Max(1, view.ClientSize.Width);
        int h = Math.Max(1, view.ClientSize.Height);

        if (w < 2 || h < 2)
            return;

        UpdateLayout();
        var next = new Bitmap(w, h);

        using (Graphics g = Graphics.FromImage(next))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            DrawEnvironment(g, next, w, h);
            DrawHurdles(g, next);
            DrawRockets(g, next);
            DrawCombatWorld(g, next);

            if (activeCamera < 0)
                DrawDrone(g, next);

            if (paused)
            {
                DrawPauseMenu(g);
            }
            else
            {
                DrawControls(g);
                DrawGameHud(g);

                if (shopOpen)
                    DrawShop(g);
            }
        }

        var old = frame;
        frame = next;
        view.Invalidate();
        old?.Dispose();
    }

    private const double RoadHalf = 8.5;

    private void DrawEnvironment(Graphics g, Bitmap b, int w, int h)
    {
        if (activeCamera >= 0)
        {
            DrawCameraEnvironment(g, b, w, h);
            return;
        }

        using (var sky = new LinearGradientBrush(
            new Rectangle(0, 0, w, h),
            Color.FromArgb(249, 253, 255),
            Color.FromArgb(176, 218, 239),
            90f))
        {
            g.FillRectangle(sky, 0, 0, w, h);
        }

        var farPt = Project(new Vec3(droneX, 0, RoadHalf));

        float far = farPt.HasValue
            ? farPt.Value.Y
            : h * 0.5f;

        far = Math.Clamp(far, 60f, h - 60f);

        PointF[] farHill =
        {
            new(0, far - h * 0.09f),
            new(w * 0.10f, far - h * 0.16f),
            new(w * 0.22f, far - h * 0.10f),
            new(w * 0.38f, far - h * 0.19f),
            new(w * 0.53f, far - h * 0.11f),
            new(w * 0.72f, far - h * 0.18f),
            new(w * 0.87f, far - h * 0.12f),
            new(w, far - h * 0.17f),
            new(w, far + h * 0.02f),
            new(0, far + h * 0.02f)
        };

        using (var hillBrush = new SolidBrush(
            Color.FromArgb(176, 211, 183)))
        {
            g.FillPolygon(hillBrush, farHill);
        }

        PointF[] nearHill =
        {
            new(0, far - h * 0.02f),
            new(w * 0.14f, far - h * 0.06f),
            new(w * 0.31f, far - h * 0.01f),
            new(w * 0.49f, far - h * 0.07f),
            new(w * 0.68f, far - h * 0.02f),
            new(w * 0.86f, far - h * 0.08f),
            new(w, far - h * 0.03f),
            new(w, h),
            new(0, h)
        };

        using (var hillBrush = new SolidBrush(
            Color.FromArgb(127, 190, 126)))
        {
            g.FillPolygon(hillBrush, nearHill);
        }

        using (var grass = new LinearGradientBrush(
            new Rectangle(0, (int)far, w, Math.Max(2, h - (int)far)),
            Color.FromArgb(117, 185, 111),
            Color.FromArgb(66, 139, 83),
            90f))
        {
            g.FillRectangle(grass, 0, far, w, h - far);
        }

        DrawScenery(g, w, h, far);

        DrawWorldPolygon(g, new[]
        {
            new Vec3(droneX - 16, -0.06, -RoadHalf),
            new Vec3(droneX + 50, -0.06, -RoadHalf),
            new Vec3(droneX + 50, -0.06, RoadHalf),
            new Vec3(droneX - 16, -0.06, RoadHalf)
        }, Color.FromArgb(255, 181, 193, 199));

        Color edge = Color.FromArgb(255, 121, 145, 151);
        Color lane = Color.FromArgb(255, 242, 248, 248);

        double lanePos = RoadHalf - 1.6;

        DrawWorldLine(b,
            new Vec3(droneX - 16, 0, -RoadHalf),
            new Vec3(droneX + 50, 0, -RoadHalf),
            edge);

        DrawWorldLine(b,
            new Vec3(droneX - 16, 0, RoadHalf),
            new Vec3(droneX + 50, 0, RoadHalf),
            edge);

        DrawWorldLine(b,
            new Vec3(droneX - 16, 0.015, -lanePos),
            new Vec3(droneX + 50, 0.015, -lanePos),
            lane);

        DrawWorldLine(b,
            new Vec3(droneX - 16, 0.015, lanePos),
            new Vec3(droneX + 50, 0.015, lanePos),
            lane);

        double firstMark = Math.Floor(droneX / 6.0) * 6.0;

        for (int i = -4; i < 11; i++)
        {
            double x = firstMark + i * 6.0;

            DrawWorldLine(b,
                new Vec3(x, 0.025, -0.30),
                new Vec3(x + 2.6, 0.025, -0.30),
                Color.FromArgb(255, 247, 205, 90));

            DrawWorldLine(b,
                new Vec3(x, 0.025, 0.30),
                new Vec3(x + 2.6, 0.025, 0.30),
                Color.FromArgb(255, 247, 205, 90));
        }
    }

    private void DrawCameraEnvironment(Graphics g, Bitmap b, int w, int h)
    {
        using (var sky = new LinearGradientBrush(
            new Rectangle(0, 0, w, h),
            Color.FromArgb(248, 253, 255),
            Color.FromArgb(169, 211, 232),
            90f))
        {
            g.FillRectangle(sky, 0, 0, w, h);
        }

        float horizon = h * 0.42f;

        PointF[] distantHill =
        {
            new(0, horizon + 5),
            new(w * 0.16f, horizon - h * 0.10f),
            new(w * 0.34f, horizon - h * 0.025f),
            new(w * 0.56f, horizon - h * 0.12f),
            new(w * 0.78f, horizon - h * 0.035f),
            new(w, horizon - h * 0.09f),
            new(w, h),
            new(0, h)
        };

        using (var hill = new SolidBrush(Color.FromArgb(165, 204, 175)))
            g.FillPolygon(hill, distantHill);

        PointF[] nearHill =
        {
            new(0, horizon + h * 0.06f),
            new(w * 0.22f, horizon + h * 0.015f),
            new(w * 0.48f, horizon + h * 0.05f),
            new(w * 0.72f, horizon + h * 0.005f),
            new(w, horizon + h * 0.055f),
            new(w, h),
            new(0, h)
        };

        using (var hill = new SolidBrush(Color.FromArgb(113, 177, 119)))
            g.FillPolygon(hill, nearHill);

        bool rearCamera = activeCamera >= 4;
        double roadStart = rearCamera ? droneX - 90 : droneX + 4;
        double roadEnd = rearCamera ? droneX - 4 : droneX + 90;

        DrawWorldPolygon(g, new[]
        {
            new Vec3(roadStart, -0.06, -RoadHalf),
            new Vec3(roadEnd, -0.06, -RoadHalf),
            new Vec3(roadEnd, -0.06, RoadHalf),
            new Vec3(roadStart, -0.06, RoadHalf)
        }, Color.FromArgb(255, 181, 193, 199));

        Color edge = Color.FromArgb(255, 105, 132, 141);
        Color lane = Color.FromArgb(255, 244, 247, 241);

        DrawWorldLine(b, new Vec3(roadStart, 0, -RoadHalf), new Vec3(roadEnd, 0, -RoadHalf), edge);
        DrawWorldLine(b, new Vec3(roadStart, 0, RoadHalf), new Vec3(roadEnd, 0, RoadHalf), edge);
        DrawWorldLine(b, new Vec3(roadStart, 0.02, -1.6), new Vec3(roadEnd, 0.02, -1.6), lane);
        DrawWorldLine(b, new Vec3(roadStart, 0.02, 1.6), new Vec3(roadEnd, 0.02, 1.6), lane);

        for (int i = 1; i < 13; i++)
        {
            double x = rearCamera
                ? droneX - 5 - i * 6.5
                : droneX + 5 + i * 6.5;

            DrawWorldLine(b,
                new Vec3(x, 0.025, -0.25),
                new Vec3(x + (rearCamera ? -2.8 : 2.8), 0.025, -0.25),
                Color.FromArgb(255, 247, 205, 90));

            DrawWorldLine(b,
                new Vec3(x, 0.025, 0.25),
                new Vec3(x + (rearCamera ? -2.8 : 2.8), 0.025, 0.25),
                Color.FromArgb(255, 247, 205, 90));
        }

        using var centerGuide = new Pen(Color.FromArgb(65, 255, 255, 255), 1f);
        g.DrawLine(centerGuide, w * 0.5f - 18, horizon, w * 0.5f + 18, horizon);
        g.DrawLine(centerGuide, w * 0.5f, horizon - 18, w * 0.5f, horizon + 18);
    }


    private void DrawScenery(Graphics g, int w, int h, float far)
    {
        const float k = 1.7f;

        using var treePen = new Pen(
            Color.FromArgb(78, 132, 92), 2);

        using var trunkBrush = new SolidBrush(
            Color.FromArgb(134, 117, 87));

        using var leafBrush = new SolidBrush(
            Color.FromArgb(91, 155, 99));

        for (int i = 0; i < 12; i++)
        {
            float x = (float)(
                (i * 190 - droneX * 4.5) % (w + 220)
            );

            if (x < -130)
                x += w + 220;

            float y = far + 8 + (i % 3) * 3;

            g.FillRectangle(
                trunkBrush,
                x + 13 * k,
                y - 37 * k,
                8 * k,
                42 * k);

            g.FillEllipse(
                leafBrush,
                x,
                y - 64 * k,
                35 * k,
                41 * k);

            g.FillEllipse(
                leafBrush,
                x + 15 * k,
                y - 75 * k,
                38 * k,
                45 * k);

            g.DrawEllipse(
                treePen,
                x,
                y - 64 * k,
                35 * k,
                41 * k);
        }
    }

    private void DrawHurdles(Graphics g, Bitmap b)
    {
        hurdles.Sort((a, c) => c.Z.CompareTo(a.Z));

        foreach (var h in hurdles)
        {
            if (h.X < droneX - 14 ||
                h.X > droneX + 32)
                continue;

            Vec3 center = new(
                h.X,
                h.Bottom + h.Height * 0.5,
                h.Z
            );

            Color baseColor = h.Kind switch
            {
                0 => Color.FromArgb(230, 133, 61),
                1 => Color.FromArgb(207, 80, 72),
                _ => Color.FromArgb(68, 137, 174)
            };

            DrawWorldBox(
                g,
                b,
                center,
                new Vec3(h.Width, h.Height, h.Depth),
                Lighten(baseColor, 1.24f),
                baseColor,
                Darken(baseColor, 0.70f)
            );

            Vec3 stripeA = new(
                h.X - h.Width * 0.40,
                h.Bottom + h.Height * 0.60,
                h.Z + h.Depth * 0.505
            );

            Vec3 stripeB = new(
                h.X + h.Width * 0.40,
                h.Bottom + h.Height * 0.60,
                h.Z + h.Depth * 0.505
            );

            DrawWorldLine(
                b,
                stripeA,
                stripeB,
                Color.FromArgb(255, 255, 224, 151)
            );

            DrawWorldCircle(
                b,
                new Vec3(
                    h.X,
                    h.Bottom + h.Height + 0.25,
                    h.Z
                ),
                0.20,
                Color.FromArgb(255, 255, 245, 214)
            );
        }
    }

    private void DrawRockets(Graphics g, Bitmap b)
    {
        foreach (Vec3 rocket in rockets)
        {
            const int sides = 6;
            const double bodyRadius = 0.135;
            const double rearX = 0.0;
            const double frontX = 0.92;
            const double noseX = 1.38;

            Vec3[] rear = new Vec3[sides];
            Vec3[] front = new Vec3[sides];

            for (int i = 0; i < sides; i++)
            {
                double a = i * Math.PI * 2.0 / sides;
                double y = Math.Cos(a) * bodyRadius;
                double z = Math.Sin(a) * bodyRadius;
                rear[i] = new Vec3(rocket.X + rearX, rocket.Y + y, rocket.Z + z);
                front[i] = new Vec3(rocket.X + frontX, rocket.Y + y, rocket.Z + z);
            }

            Vec3 exhaustTip = new(rocket.X - 0.62, rocket.Y, rocket.Z);
            DrawWorldCircle(
                b,
                new Vec3(rocket.X - 0.08, rocket.Y, rocket.Z),
                0.12,
                Color.FromArgb(255, 255, 164, 55)
            );

            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides;
                Vec3[] exhaustFace = { rear[i], rear[next], exhaustTip };
                DrawWorldPolygon(g, exhaustFace,
                    i % 2 == 0
                        ? Color.FromArgb(235, 255, 190, 72)
                        : Color.FromArgb(220, 242, 91, 48));
            }

            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides;
                Color bodyColor = i % 2 == 0
                    ? Color.FromArgb(255, 190, 202, 211)
                    : Color.FromArgb(255, 112, 132, 148);

                Vec3[] bodyFace = { rear[i], rear[next], front[next], front[i] };
                DrawWorldPolygon(g, bodyFace, bodyColor);
                for (int j = 0; j < 4; j++)
                    DrawWorldLine(b, bodyFace[j], bodyFace[(j + 1) % 4], Color.FromArgb(255, 45, 58, 70));

                Vec3 tip = new(rocket.X + noseX, rocket.Y, rocket.Z);
                Vec3[] noseFace = { front[i], front[next], tip };
                DrawWorldPolygon(g, noseFace,
                    i % 2 == 0
                        ? Color.FromArgb(255, 232, 92, 65)
                        : Color.FromArgb(255, 190, 59, 48));
                for (int j = 0; j < 3; j++)
                    DrawWorldLine(b, noseFace[j], noseFace[(j + 1) % 3], Color.FromArgb(255, 75, 40, 38));
            }

            DrawMissileFin(g, b, rocket, 0, 1);
            DrawMissileFin(g, b, rocket, 0, -1);
            DrawMissileFin(g, b, rocket, 1, 0);
            DrawMissileFin(g, b, rocket, -1, 0);

            DrawWorldLine(
                b,
                new Vec3(rocket.X - 0.58, rocket.Y, rocket.Z),
                new Vec3(rocket.X - 1.10, rocket.Y, rocket.Z),
                Color.FromArgb(255, 255, 185, 65)
            );
        }
    }

    private void DrawMissileFin(Graphics g, Bitmap b, Vec3 rocket, double yDirection, double zDirection)
    {
        Vec3 rootA = new(rocket.X + 0.10, rocket.Y + yDirection * 0.08, rocket.Z + zDirection * 0.08);
        Vec3 rootB = new(rocket.X + 0.52, rocket.Y + yDirection * 0.08, rocket.Z + zDirection * 0.08);
        Vec3 tip = new(rocket.X - 0.26, rocket.Y + yDirection * 0.34, rocket.Z + zDirection * 0.34);
        Vec3[] fin = { rootA, rootB, tip };
        DrawWorldPolygon(g, fin, Color.FromArgb(255, 213, 76, 58));
        DrawWorldLine(b, rootA, rootB, Color.FromArgb(255, 73, 44, 42));
        DrawWorldLine(b, rootB, tip, Color.FromArgb(255, 73, 44, 42));
        DrawWorldLine(b, tip, rootA, Color.FromArgb(255, 73, 44, 42));
    }


    private void DrawDrone(Graphics g, Bitmap b)
    {
        var shadowPoint = Project(
            new Vec3(droneX, 0.015, droneZ)
        );

        if (shadowPoint.HasValue)
        {
            using var shadowBrush = new SolidBrush(
                Color.FromArgb(65, 50, 69, 79));

            g.FillEllipse(
                shadowBrush,
                shadowPoint.Value.X - 220,
                shadowPoint.Value.Y - 20,
                440,
                40
            );
        }

        Vec3[] motors =
        {
            new(-1.62, 0.10, -1.38),
            new(-1.62, 0.10, 1.38),
            new(1.62, 0.10, -1.38),
            new(1.62, 0.10, 1.38)
        };

        for (int i = 0; i < motors.Length; i++)
        {
            DrawDroneArm(
                g,
                b,
                new Vec3(0, 0.02, 0),
                motors[i],
                i
            );
        }

        DrawLocalBox(
            g, b,
            new Vec3(0, -0.04, 0),
            new Vec3(2.10, 0.40, 2.10),
            Color.FromArgb(255, 74, 91, 113),
            Color.FromArgb(255, 40, 56, 76),
            Color.FromArgb(255, 29, 43, 62)
        );

        DrawLocalBox(
            g, b,
            new Vec3(0, 0.205, 0),
            new Vec3(2.04, 0.16, 2.04),
            Color.FromArgb(255, 43, 148, 190),
            Color.FromArgb(255, 29, 103, 151),
            Color.FromArgb(255, 21, 78, 123)
        );

        DrawLocalBox(
            g, b,
            new Vec3(0, 0.30, 0),
            new Vec3(1.96, 0.045, 1.96),
            Color.FromArgb(255, 29, 62, 86),
            Color.FromArgb(255, 26, 56, 81),
            Color.FromArgb(255, 21, 46, 68)
        );

        DrawTopTrim(g, b);
        DrawSixDisplays(g, b);
        DrawSixCameras(g, b);
        DrawStatusLights(g, b);

        for (int i = 0; i < motors.Length; i++)
        {
            DrawLocalBox(
                g, b,
                motors[i],
                new Vec3(0.43, 0.27, 0.43),
                Color.FromArgb(255, 90, 107, 125),
                Color.FromArgb(255, 58, 74, 91),
                Color.FromArgb(255, 39, 53, 70)
            );

            DrawFan(g, b, motors[i], i);
        }

        DrawLocalCircle(
            b,
            new Vec3(0, -0.26, 0),
            0.16,
            Color.FromArgb(255, 24, 41, 57)
        );

        DrawLocalCircle(
            b,
            new Vec3(0, -0.27, 0),
            0.10,
            Color.FromArgb(255, 82, 190, 221)
        );
    }

    private void DrawDroneArm(
        Graphics g,
        Bitmap b,
        Vec3 a,
        Vec3 end,
        int index)
    {
        double dx = end.X - a.X;
        double dz = end.Z - a.Z;

        double len = Math.Sqrt(dx * dx + dz * dz);

        double px = -dz / len;
        double pz = dx / len;

        double width = 0.145;
        double yTop = 0.16;
        double yBottom = -0.02;

        Vec3[] v =
        {
            new(a.X + px * width, yBottom, a.Z + pz * width),
            new(end.X + px * width, yBottom, end.Z + pz * width),
            new(end.X - px * width, yBottom, end.Z - pz * width),
            new(a.X - px * width, yBottom, a.Z - pz * width),

            new(a.X + px * width, yTop, a.Z + pz * width),
            new(end.X + px * width, yTop, end.Z + pz * width),
            new(end.X - px * width, yTop, end.Z - pz * width),
            new(a.X - px * width, yTop, a.Z - pz * width)
        };

        Vec3[] world = new Vec3[v.Length];

        for (int i = 0; i < v.Length; i++)
            world[i] = DronePoint(v[i]);

        DrawWorldPolygon(
            g,
            new[] { world[4], world[5], world[6], world[7] },
            index % 2 == 0
                ? Color.FromArgb(255, 48, 151, 197)
                : Color.FromArgb(255, 61, 123, 181)
        );

        DrawWorldPolygon(
            g,
            new[] { world[1], world[2], world[6], world[5] },
            Color.FromArgb(255, 37, 69, 98)
        );

        DrawWorldPolygon(
            g,
            new[] { world[4], world[7], world[3], world[0] },
            Color.FromArgb(255, 75, 91, 110)
        );

        int[,] edges =
        {
            { 0, 1 }, { 1, 2 }, { 2, 3 }, { 3, 0 },
            { 4, 5 }, { 5, 6 }, { 6, 7 }, { 7, 4 },
            { 0, 4 }, { 1, 5 }, { 2, 6 }, { 3, 7 }
        };

        for (int i = 0; i < edges.GetLength(0); i++)
        {
            DrawWorldLine(
                b,
                world[edges[i, 0]],
                world[edges[i, 1]],
                Color.FromArgb(255, 31, 61, 81)
            );
        }
    }

    private void DrawTopTrim(Graphics g, Bitmap b)
    {
        Color c = Color.FromArgb(255, 105, 208, 225);

        DrawLocalLine(
            b,
            new Vec3(-0.96, 0.34, -0.97),
            new Vec3(0.96, 0.34, -0.97),
            c
        );

        DrawLocalLine(
            b,
            new Vec3(-0.96, 0.34, 0.97),
            new Vec3(0.96, 0.34, 0.97),
            c
        );

        DrawLocalLine(
            b,
            new Vec3(-0.96, 0.34, -0.97),
            new Vec3(-0.96, 0.34, 0.97),
            c
        );

        DrawLocalLine(
            b,
            new Vec3(0.96, 0.34, -0.97),
            new Vec3(0.96, 0.34, 0.97),
            c
        );
    }

    private Vec3 CameraLocalPosition(int id)
    {
        return id switch
        {
            0 => new Vec3(0.58, -0.525, -0.72),
            1 => new Vec3(0.58, -0.525, 0.72),
            2 => new Vec3(0.00, -0.525, -0.82),
            3 => new Vec3(0.00, -0.525, 0.82),
            4 => new Vec3(-0.58, -0.525, -0.72),
            5 => new Vec3(-0.58, -0.525, 0.72),
            _ => new Vec3(0.58, -0.525, 0.0)
        };
    }

    private Vec3 CameraWorldPosition(int id)
    {
        return DronePoint(CameraLocalPosition(id));
    }

    private void DrawSixDisplays(Graphics g, Bitmap b)
    {
        var p00 = Project(
            DronePoint(new Vec3(CameraXs[0], 0.342, CameraZs[0]))
        );

        var p01 = Project(
            DronePoint(new Vec3(CameraXs[0], 0.342, CameraZs[1]))
        );

        var p10 = Project(
            DronePoint(new Vec3(CameraXs[1], 0.342, CameraZs[0]))
        );

        if (!p00.HasValue ||
            !p01.HasValue ||
            !p10.HasValue)
            return;

        float rowPx = Math.Abs(
            p01.Value.Y - p00.Value.Y
        );

        float colPx = Math.Abs(
            p10.Value.X - p00.Value.X
        );

        float fontPx = Math.Clamp(
            Math.Min(rowPx * 0.40f, colPx * 0.115f),
            7f,
            18f
        );

        float lineH = fontPx * 1.25f;

        using var font = new Font(
            "Consolas",
            fontPx,
            FontStyle.Bold,
            GraphicsUnit.Pixel
        );

        using var idBrush = new SolidBrush(Color.White);

        using var textBrush = new SolidBrush(
            Color.FromArgb(255, 141, 245, 220)
        );

        using var format = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
            FormatFlags =
                StringFormatFlags.NoWrap |
                StringFormatFlags.NoClip
        };

        for (int id = 0; id < 6; id++)
        {
            double x = CameraXs[id % 2];
            double z = CameraZs[id / 2];

            Color accent = CameraColors[id];

            Vec3[] screen =
            {
                new(x - 0.45, 0.335, z - 0.27),
                new(x + 0.45, 0.335, z - 0.27),
                new(x + 0.45, 0.335, z + 0.27),
                new(x - 0.45, 0.335, z + 0.27)
            };

            DrawLocalPolygon(
                g,
                screen,
                Color.FromArgb(255, 9, 26, 37)
            );

            Color border = id == activeCamera
                ? Color.FromArgb(255, 255, 226, 95)
                : accent;

            for (int p = 0; p < 4; p++)
            {
                DrawLocalLine(
                    b,
                    screen[p],
                    screen[(p + 1) % 4],
                    border
                );
            }

            Vec3 camera = CameraWorldPosition(id);

            var center = Project(
                DronePoint(new Vec3(x, 0.342, z))
            );

            if (!center.HasValue)
                continue;

            string firstLine =
                $"{id + 1:00} X{camera.X:0.00;-0.00}";

            string secondLine =
                $"Y{camera.Y:0.00;-0.00} Z{camera.Z:0.00;-0.00}";

            g.DrawString(
                firstLine,
                font,
                idBrush,
                new RectangleF(
                    center.Value.X - colPx * 0.5f,
                    center.Value.Y - lineH,
                    colPx,
                    lineH
                ),
                format
            );

            g.DrawString(
                secondLine,
                font,
                textBrush,
                new RectangleF(
                    center.Value.X - colPx * 0.5f,
                    center.Value.Y,
                    colPx,
                    lineH
                ),
                format
            );
        }
    }

    private void DrawSixCameras(Graphics g, Bitmap b)
    {
        for (int id = 0; id < 6; id++)
        {
            Vec3 camera = CameraLocalPosition(id);

            Color accent = CameraColors[id];

            DrawLocalBox(
                g, b,
                new Vec3(camera.X, -0.39, camera.Z),
                new Vec3(0.28, 0.22, 0.28),
                Color.FromArgb(255, 85, 104, 123),
                Color.FromArgb(255, 49, 65, 83),
                Color.FromArgb(255, 34, 48, 66)
            );

            DrawLocalCircle(
                b,
                new Vec3(camera.X, -0.515, camera.Z),
                0.105,
                Color.FromArgb(255, 18, 32, 49)
            );

            DrawLocalCircle(
                b,
                new Vec3(camera.X, -0.52, camera.Z),
                0.070,
                id == activeCamera
                    ? Color.FromArgb(255, 255, 226, 95)
                    : accent
            );

            DrawLocalCircle(
                b,
                new Vec3(camera.X, -0.525, camera.Z),
                0.032,
                Color.FromArgb(255, 203, 240, 250)
            );
        }
    }

    private void DrawFan(Graphics g, Bitmap b, Vec3 motor, int index)
    {
        Vec3 hub = new(
            motor.X,
            motor.Y + 0.19,
            motor.Z
        );

        Color bladeA = index % 2 == 0
            ? Color.FromArgb(242, 31, 157, 199)
            : Color.FromArgb(242, 225, 134, 58);

        Color bladeB = index % 2 == 0
            ? Color.FromArgb(230, 76, 181, 211)
            : Color.FromArgb(230, 244, 177, 91);

        double angle = rotorAngle + index * Math.PI * 0.41;

        DrawRotorBlade(g, b, hub, angle, bladeA);
        DrawRotorBlade(g, b, hub, angle + Math.PI, bladeB);

        DrawLocalRing(
            g,
            b,
            hub,
            0.17,
            Color.FromArgb(255, 39, 60, 78)
        );

        DrawLocalCircle(
            b,
            hub,
            0.115,
            Color.FromArgb(255, 47, 66, 84)
        );

        DrawLocalCircle(
            b,
            new Vec3(hub.X, hub.Y + 0.025, hub.Z),
            0.055,
            Color.FromArgb(255, 231, 240, 242)
        );
    }

    private void DrawRotorBlade(
        Graphics g,
        Bitmap b,
        Vec3 hub,
        double angle,
        Color color)
    {
        double dx = Math.Cos(angle);
        double dz = Math.Sin(angle);

        double px = -dz;
        double pz = dx;

        Vec3[] blade =
        {
            new(
                hub.X + dx * 0.13 + px * 0.075,
                hub.Y,
                hub.Z + dz * 0.13 + pz * 0.075
            ),

            new(
                hub.X + dx * 0.80 + px * 0.14,
                hub.Y,
                hub.Z + dz * 0.80 + pz * 0.14
            ),

            new(
                hub.X + dx * 0.85 - px * 0.14,
                hub.Y,
                hub.Z + dz * 0.85 - pz * 0.14
            ),

            new(
                hub.X + dx * 0.18 - px * 0.075,
                hub.Y,
                hub.Z + dz * 0.18 - pz * 0.075
            )
        };

        DrawLocalPolygon(g, blade, color);

        for (int i = 0; i < 4; i++)
        {
            DrawLocalLine(
                b,
                blade[i],
                blade[(i + 1) % 4],
                Color.FromArgb(255, 41, 68, 82)
            );
        }
    }

    private void DrawStatusLights(Graphics g, Bitmap b)
    {
        var (ix, iy) = ReadInput();

        bool moving =
            cruising ||
            Math.Abs(ix) > 0.01 ||
            Math.Abs(iy) > 0.01;

        bool greenOn =
            !moving &&
            !obstacleWarning &&
            !collision;

        bool redOn =
            (obstacleWarning || collision) &&
            ((int)(elapsed * 4.0) % 2 == 0);

        DrawBeacon(
            g, b,
            new Vec3(-0.84, 0.40, -0.96),
            greenOn
                ? Color.FromArgb(255, 41, 191, 105)
                : Color.FromArgb(255, 81, 108, 91),
            greenOn
        );

        DrawBeacon(
            g, b,
            new Vec3(0.84, 0.40, -0.96),
            redOn
                ? Color.FromArgb(255, 237, 54, 55)
                : Color.FromArgb(255, 113, 73, 75),
            redOn
        );
    }

    private void DrawBeacon(
        Graphics g,
        Bitmap b,
        Vec3 local,
        Color color,
        bool glowing)
    {
        Vec3 world = DronePoint(local);

        var p = Project(world);

        if (!p.HasValue)
            return;

        int radius = 12;

        if (glowing)
        {
            using var glow = new SolidBrush(
                Color.FromArgb(55, color)
            );

            g.FillEllipse(
                glow,
                p.Value.X - 26,
                p.Value.Y - 26,
                52,
                52
            );
        }

        using (var brush = new SolidBrush(color))
        {
            g.FillEllipse(
                brush,
                p.Value.X - radius,
                p.Value.Y - radius,
                radius * 2,
                radius * 2
            );
        }

        using (var shine = new SolidBrush(
            Color.FromArgb(225, 255, 255, 255)))
        {
            g.FillEllipse(
                shine,
                p.Value.X - 6,
                p.Value.Y - 8,
                7,
                7
            );
        }

        CircleRectangular.Draw(
            b,
            p.Value.X,
            p.Value.Y,
            radius,
            Color.FromArgb(255, 55, 71, 83),
            CircleMethod.Midpoint
        );
    }

    private void UpdateLayoutBase()
    {
        int w = Math.Max(1, view.ClientSize.Width);
        int h = Math.Max(1, view.ClientSize.Height);
        const int top = 14;
        int margin = Math.Clamp(w / 70, 12, 18);

        padCenter = new Point(w / 2, h - 82);
        trackRect = new Rectangle(margin + 28, h - 166, 12, 112);

        int hudWidth = Math.Clamp((int)(w * 0.23), 174, 224);
        int hudHeight = 96;
        gameHudRect = new Rectangle(margin, top, hudWidth, hudHeight);

        int actionWidth = Math.Clamp(w / 10, 74, 96);
        const int actionGap = 8;
        const int actionHeight = 40;

        shopButtonRect = new Rectangle(
            w - margin - actionWidth,
            top + 22,
            actionWidth,
            actionHeight
        );

        fireButtonRect = new Rectangle(
            shopButtonRect.Left - actionGap - actionWidth,
            top + 22,
            actionWidth,
            actionHeight
        );

        int cameraLeft = gameHudRect.Right + 12;
        int cameraRight = fireButtonRect.Left - 12;
        int cameraAvailable = Math.Max(0, cameraRight - cameraLeft);
        const int cameraGap = 5;
        const int minimumCameraWidth = 42;
        int minimumCameraTotal = 6 * minimumCameraWidth + 5 * cameraGap;

        bool camerasOnSecondRow = cameraAvailable < minimumCameraTotal;
        int cameraWidth;
        int cameraY;

        if (!camerasOnSecondRow)
        {
            cameraWidth = Math.Clamp(
                (cameraAvailable - 5 * cameraGap) / 6,
                minimumCameraWidth,
                68
            );
            int cameraTotal = 6 * cameraWidth + 5 * cameraGap;
            int cameraStart = cameraLeft + Math.Max(0, (cameraAvailable - cameraTotal) / 2);
            cameraY = top + 22;

            for (int i = 0; i < cameraButtonRects.Length; i++)
            {
                cameraButtonRects[i] = new Rectangle(
                    cameraStart + i * (cameraWidth + cameraGap),
                    cameraY,
                    cameraWidth,
                    actionHeight
                );
            }

            cameraStatusRect = new Rectangle(
                margin,
                gameHudRect.Bottom + 8,
                Math.Max(1, w - 2 * margin),
                36
            );
        }
        else
        {
            cameraWidth = Math.Clamp(
                (w - 2 * margin - 5 * 5) / 6,
                minimumCameraWidth,
                58
            );
            int cameraTotal = 6 * cameraWidth + 5 * cameraGap;
            int cameraStart = margin + Math.Max(0, (w - 2 * margin - cameraTotal) / 2);
            cameraY = gameHudRect.Bottom + 9;

            for (int i = 0; i < cameraButtonRects.Length; i++)
            {
                cameraButtonRects[i] = new Rectangle(
                    cameraStart + i * (cameraWidth + cameraGap),
                    cameraY,
                    cameraWidth,
                    39
                );
            }

            cameraStatusRect = new Rectangle(
                margin,
                cameraY + 39 + 7,
                Math.Max(1, w - 2 * margin),
                36
            );
        }

        int shopWidth = Math.Min(470, Math.Max(300, w - 32));
        int shopHeight = Math.Min(330, Math.Max(260, h - 32));
        shopPanelRect = new Rectangle(
            (w - shopWidth) / 2,
            (h - shopHeight) / 2,
            shopWidth,
            shopHeight
        );

        if (shopOpen)
        {
            shopButtonRect = new Rectangle(
                shopPanelRect.Right - actionWidth - 18,
                shopPanelRect.Y + 14,
                actionWidth,
                36
            );
        }

        int itemTop = shopPanelRect.Y + 94;
        int itemGap = 10;
        int itemHeight = Math.Clamp((shopPanelRect.Height - 150) / 3, 42, 58);
        for (int i = 0; i < shopItemRects.Length; i++)
        {
            shopItemRects[i] = new Rectangle(
                shopPanelRect.X + 20,
                itemTop + i * (itemHeight + itemGap),
                shopPanelRect.Width - 40,
                itemHeight
            );
        }

        int pauseWidth = Math.Min(520, w - 32);
        int pauseHeight = Math.Min(390, h - 32);
        pausePanelRect = new Rectangle(
            (w - pauseWidth) / 2,
            (h - pauseHeight) / 2,
            pauseWidth,
            pauseHeight
        );

        int pauseButtonWidth = Math.Min(360, pauseWidth - 56);
        int pauseButtonHeight = Math.Clamp(pauseHeight / 9, 34, 46);
        int pauseButtonGap = Math.Clamp(pauseHeight / 34, 7, 12);
        int pauseButtonsHeight = 3 * pauseButtonHeight + 2 * pauseButtonGap;
        int pauseButtonStart = pausePanelRect.Bottom - 28 - pauseButtonsHeight;
        int pauseButtonX = pausePanelRect.X + (pauseWidth - pauseButtonWidth) / 2;

        resumeButtonRect = new Rectangle(
            pauseButtonX, pauseButtonStart, pauseButtonWidth, pauseButtonHeight);
        restartButtonRect = new Rectangle(
            pauseButtonX, pauseButtonStart + pauseButtonHeight + pauseButtonGap,
            pauseButtonWidth, pauseButtonHeight);
        exitButtonRect = new Rectangle(
            pauseButtonX,
            pauseButtonStart + 2 * (pauseButtonHeight + pauseButtonGap),
            pauseButtonWidth,
            pauseButtonHeight);
    }

    private void DrawGameHudOld(Graphics g)
    {
        UpdateLayout();

        using (var panel = new SolidBrush(Color.FromArgb(238, 17, 32, 47)))
        using (var border = new Pen(Color.FromArgb(220, 73, 145, 166), 1f))
        using (GraphicsPath path = RoundedRectanglePath(gameHudRect, 9))
        {
            g.FillPath(panel, path);
            g.DrawPath(border, path);
        }

        using var titleFont = new Font("Segoe UI", 9.2f, FontStyle.Bold);
        using var bodyFont = new Font("Segoe UI", 8.0f, FontStyle.Bold);
        using var white = new SolidBrush(Color.FromArgb(245, 249, 252));
        using var gold = new SolidBrush(Color.FromArgb(255, 246, 205, 103));
        using var muted = new SolidBrush(Color.FromArgb(255, 160, 186, 199));

        g.DrawString("DRONE  /  FLIGHT RUN", titleFont, white,
            gameHudRect.X + 11, gameHudRect.Y + 8);
        g.DrawString($"CLEARED  {score:000}", bodyFont, muted,
            gameHudRect.X + 11, gameHudRect.Y + 31);
        g.DrawString($"POINTS  {points:0000}", bodyFont, gold,
            gameHudRect.X + 11, gameHudRect.Y + 51);
        g.DrawString($"MISSILES  {rocketAmmo:00}     SHIELDS  {shieldCharges}", bodyFont, white,
            gameHudRect.X + 11, gameHudRect.Y + 72);

        for (int i = 0; i < cameraButtonRects.Length; i++)
            DrawCameraButton(g, cameraButtonRects[i], i, i == activeCamera);

        DrawGameButton(g, fireButtonRect, $"FIRE  {rocketAmmo:00}",
            Color.FromArgb(255, 165, 69, 56));
        DrawGameButton(g, shopButtonRect, "SHOP  [B]",
            Color.FromArgb(255, 32, 119, 108));

        using (var statusPanel = new SolidBrush(Color.FromArgb(213, 17, 32, 47)))
        using (var statusBorder = new Pen(Color.FromArgb(135, 73, 145, 166), 1f))
        using (GraphicsPath statusPath = RoundedRectanglePath(cameraStatusRect, 7))
        {
            g.FillPath(statusPanel, statusPath);
            g.DrawPath(statusBorder, statusPath);
        }

        using var statusFont = new Font("Segoe UI", 8f, FontStyle.Bold);
        using var statusMuted = new SolidBrush(Color.FromArgb(255, 178, 199, 210));
        string cameraText = activeCamera >= 0
            ? $"LIVE CAMERA  {activeCamera + 1:00}  /  {CameraNames[activeCamera].ToUpperInvariant()}"
            : "EXTERNAL FLIGHT VIEW";
        string instructionText = "MOVE  WASD / ARROWS     FIRE  F     SHOP  B     PAUSE  ESC";

        g.DrawString(cameraText, statusFont, white,
            cameraStatusRect.X + 10, cameraStatusRect.Y + 4);
        g.DrawString(instructionText, statusFont, statusMuted,
            cameraStatusRect.X + 10, cameraStatusRect.Y + 19);
    }

    private void DrawCameraButton(Graphics g, Rectangle rect, int index, bool selected)
    {
        Color top = selected
            ? Color.FromArgb(255, 153, 112, 43)
            : Color.FromArgb(255, 46, 70, 87);
        Color bottom = selected
            ? Color.FromArgb(255, 107, 78, 34)
            : Color.FromArgb(255, 28, 46, 62);

        using var fill = new LinearGradientBrush(rect, top, bottom, 90f);
        using var border = new Pen(
            selected ? Color.FromArgb(255, 255, 219, 125) : Color.FromArgb(210, 105, 145, 163),
            selected ? 1.6f : 1f);
        using var labelFont = new Font("Segoe UI", 6.8f, FontStyle.Bold);
        using var numberFont = new Font("Segoe UI", 10.2f, FontStyle.Bold);
        using var white = new SolidBrush(Color.FromArgb(255, 245, 249, 251));
        using var numberBrush = new SolidBrush(selected
            ? Color.FromArgb(255, 255, 236, 190)
            : Color.FromArgb(255, 220, 233, 239));
        using GraphicsPath path = RoundedRectanglePath(rect, 6);

        g.FillPath(fill, path);
        g.DrawPath(border, path);

        using var centered = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
            FormatFlags = StringFormatFlags.NoWrap
        };

        g.DrawString("CAM", labelFont, white,
            new RectangleF(rect.X + 2, rect.Y + 3, rect.Width - 4, 12), centered);
        g.DrawString((index + 1).ToString("00"), numberFont, numberBrush,
            new RectangleF(rect.X + 2, rect.Y + 14, rect.Width - 4, rect.Height - 15), centered);
    }

    private static void DrawGameButtonOld(Graphics g, Rectangle rect, string text, Color color)
    {
        using var brush = new SolidBrush(color);
        using var border = new Pen(Color.FromArgb(220, 230, 242, 246), 1f);
        using var font = new Font("Segoe UI", rect.Width < 84 ? 7.4f : 8.8f, FontStyle.Bold);
        using var format = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
            FormatFlags = StringFormatFlags.NoWrap,
            Trimming = StringTrimming.EllipsisCharacter
        };
        using GraphicsPath path = RoundedRectanglePath(rect, 7);
        g.FillPath(brush, path);
        g.DrawPath(border, path);
        g.DrawString(text, font, Brushes.White,
            RectangleF.Inflate(rect, -5, -3), format);
    }

    private void DrawPauseMenu(Graphics g)
    {
        UpdateLayout();

        using var overlay = new SolidBrush(Color.FromArgb(198, 5, 12, 20));
        g.FillRectangle(overlay, view.ClientRectangle);

        using var panelFill = new LinearGradientBrush(
            pausePanelRect,
            Color.FromArgb(255, 25, 46, 63),
            Color.FromArgb(255, 13, 27, 41),
            90f);
        using var panelBorder = new Pen(Color.FromArgb(255, 73, 181, 190), 1.6f);
        using GraphicsPath panelPath = RoundedRectanglePath(pausePanelRect, 14);
        g.FillPath(panelFill, panelPath);
        g.DrawPath(panelBorder, panelPath);

        using (var accent = new SolidBrush(Color.FromArgb(255, 65, 201, 194)))
            g.FillRectangle(accent, pausePanelRect.X + 16, pausePanelRect.Y + 13,
                Math.Max(42, pausePanelRect.Width - 32), 3);

        using var eyebrowFont = new Font("Segoe UI", 8f, FontStyle.Bold);
        using var titleFont = new Font("Segoe UI", 22f, FontStyle.Bold);
        using var subtitleFont = new Font("Segoe UI", 9.2f, FontStyle.Regular);
        using var statLabelFont = new Font("Segoe UI", 6.8f, FontStyle.Bold);
        using var statValueFont = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        using var white = new SolidBrush(Color.FromArgb(255, 245, 249, 251));
        using var muted = new SolidBrush(Color.FromArgb(255, 172, 194, 205));
        using var accentText = new SolidBrush(Color.FromArgb(255, 104, 220, 207));

        g.DrawString("DRONE  /  MISSION CONTROL", eyebrowFont, accentText,
            pausePanelRect.X + 27, pausePanelRect.Y + 23);

        using (var titleFormat = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
            FormatFlags = StringFormatFlags.NoWrap,
            Trimming = StringTrimming.EllipsisCharacter
        })
        {
            g.DrawString("FLIGHT PAUSED", titleFont, white,
                new RectangleF(pausePanelRect.X + 20, pausePanelRect.Y + 43,
                    pausePanelRect.Width - 40, 36), titleFormat);
        }

        using (var subtitleFormat = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
            Trimming = StringTrimming.EllipsisCharacter
        })
        {
            g.DrawString("Your flight is on hold. Your progress is safe.", subtitleFont, muted,
                new RectangleF(pausePanelRect.X + 26, pausePanelRect.Y + 83,
                    pausePanelRect.Width - 52, 32), subtitleFormat);
        }

        int statGap = 8;
        int statWidth = (pausePanelRect.Width - 52 - 2 * statGap) / 3;
        int statY = pausePanelRect.Y + 127;
        string[] labels = { "CLEARED", "POINTS", "MISSILES" };
        string[] values = { score.ToString("000"), points.ToString("0000"), rocketAmmo.ToString("00") };

        for (int i = 0; i < 3; i++)
        {
            Rectangle statRect = new Rectangle(
                pausePanelRect.X + 26 + i * (statWidth + statGap),
                statY,
                statWidth,
                42);
            using var statFill = new SolidBrush(Color.FromArgb(255, 17, 35, 50));
            using var statBorder = new Pen(Color.FromArgb(145, 89, 130, 149), 1f);
            using GraphicsPath statPath = RoundedRectanglePath(statRect, 6);
            g.FillPath(statFill, statPath);
            g.DrawPath(statBorder, statPath);

            using var statFormat = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center,
                FormatFlags = StringFormatFlags.NoWrap
            };
            g.DrawString(labels[i], statLabelFont, muted,
                new RectangleF(statRect.X + 2, statRect.Y + 4, statRect.Width - 4, 12), statFormat);
            g.DrawString(values[i], statValueFont, white,
                new RectangleF(statRect.X + 2, statRect.Y + 17, statRect.Width - 4, 20), statFormat);
        }

        DrawPauseButton(g, resumeButtonRect, "RESUME FLIGHT", Color.FromArgb(255, 34, 134, 112), pauseSelection == 0);
        DrawPauseButton(g, restartButtonRect, "RESTART RUN", Color.FromArgb(255, 55, 94, 122), pauseSelection == 1);
        DrawPauseButton(g, exitButtonRect, "EXIT DRONE", Color.FromArgb(255, 145, 65, 59), pauseSelection == 2);

        using var hintFont = new Font("Segoe UI", 7.2f, FontStyle.Bold);
        using var hintFormat = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
            FormatFlags = StringFormatFlags.NoWrap,
            Trimming = StringTrimming.EllipsisCharacter
        };
        g.DrawString("↑ / ↓ SELECT     ENTER CONFIRM     ESC RESUME", hintFont, muted,
            new RectangleF(pausePanelRect.X + 18, pausePanelRect.Bottom - 23,
                pausePanelRect.Width - 36, 14), hintFormat);
    }

    private static void DrawPauseButtonOld(Graphics g, Rectangle rect, string text, Color color, bool selected)
    {
        Color top = ControlPaint.Light(color, 0.12f);
        using var fill = new LinearGradientBrush(rect, top, color, 90f);
        using var border = new Pen(
            selected ? Color.FromArgb(255, 255, 219, 124) : Color.FromArgb(225, 224, 237, 241),
            selected ? 2.2f : 1f);
        using var font = new Font("Segoe UI", 9.4f, FontStyle.Bold);
        using var textBrush = new SolidBrush(Color.White);
        using var path = RoundedRectanglePath(rect, 7);
        g.FillPath(fill, path);
        g.DrawPath(border, path);

        using var format = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
            FormatFlags = StringFormatFlags.NoWrap,
            Trimming = StringTrimming.EllipsisCharacter
        };
        g.DrawString(text, font, textBrush,
            RectangleF.Inflate(rect, -8, -3), format);
    }

    private static GraphicsPath RoundedRectanglePath(Rectangle rect, int radius)
    {
        int diameter = Math.Max(2, radius * 2);
        diameter = Math.Min(diameter, Math.Min(rect.Width, rect.Height));
        GraphicsPath path = new GraphicsPath();
        path.AddArc(rect.X, rect.Y, diameter, diameter, 180, 90);
        path.AddArc(rect.Right - diameter, rect.Y, diameter, diameter, 270, 90);
        path.AddArc(rect.Right - diameter, rect.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(rect.X, rect.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }

    private void DrawShop(Graphics g)
    {
        UpdateLayout();

        using var overlay = new SolidBrush(Color.FromArgb(190, 5, 12, 20));
        g.FillRectangle(overlay, view.ClientRectangle);

        using var panelFill = new LinearGradientBrush(
            shopPanelRect,
            Color.FromArgb(255, 25, 46, 63),
            Color.FromArgb(255, 13, 27, 41),
            90f);
        using var panelBorder = new Pen(Color.FromArgb(255, 73, 181, 190), 1.6f);
        using GraphicsPath panelPath = RoundedRectanglePath(shopPanelRect, 13);
        g.FillPath(panelFill, panelPath);
        g.DrawPath(panelBorder, panelPath);

        using (var accent = new SolidBrush(Color.FromArgb(255, 65, 201, 194)))
            g.FillRectangle(accent, shopPanelRect.X + 16, shopPanelRect.Y + 13,
                Math.Max(42, shopPanelRect.Width - 32), 3);

        using var eyebrowFont = new Font("Segoe UI", 7.8f, FontStyle.Bold);
        using var titleFont = new Font("Segoe UI", 17f, FontStyle.Bold);
        using var balanceFont = new Font("Segoe UI", 9f, FontStyle.Bold);
        using var itemFont = new Font("Segoe UI", 9.4f, FontStyle.Bold);
        using var detailFont = new Font("Segoe UI", 8f, FontStyle.Regular);
        using var smallFont = new Font("Segoe UI", 7f, FontStyle.Bold);
        using var white = new SolidBrush(Color.FromArgb(255, 245, 249, 251));
        using var muted = new SolidBrush(Color.FromArgb(255, 172, 194, 205));
        using var accentText = new SolidBrush(Color.FromArgb(255, 104, 220, 207));
        using var gold = new SolidBrush(Color.FromArgb(255, 255, 220, 135));

        g.DrawString("DRONE  /  FIELD SUPPLIES", eyebrowFont, accentText,
            shopPanelRect.X + 23, shopPanelRect.Y + 23);
        g.DrawString("SUPPLY DEPOT", titleFont, white,
            shopPanelRect.X + 22, shopPanelRect.Y + 40);

        Rectangle balanceRect = new Rectangle(
            shopPanelRect.X + 22,
            shopPanelRect.Y + 72,
            Math.Max(120, shopPanelRect.Width - 44),
            28);
        using (var balanceFill = new SolidBrush(Color.FromArgb(255, 17, 35, 50)))
        using (var balanceBorder = new Pen(Color.FromArgb(145, 89, 130, 149), 1f))
        using (GraphicsPath balancePath = RoundedRectanglePath(balanceRect, 6))
        {
            g.FillPath(balanceFill, balancePath);
            g.DrawPath(balanceBorder, balancePath);
        }
        g.DrawString("AVAILABLE CREDITS", smallFont, muted,
            balanceRect.X + 10, balanceRect.Y + 7);
        using (var balanceFormat = new StringFormat
        {
            Alignment = StringAlignment.Far,
            LineAlignment = StringAlignment.Center,
            FormatFlags = StringFormatFlags.NoWrap
        })
        {
            g.DrawString(points.ToString("0000") + " PTS", balanceFont, gold,
                new RectangleF(balanceRect.X + 112, balanceRect.Y + 2,
                    balanceRect.Width - 122, balanceRect.Height - 4), balanceFormat);
        }

        string[] names = { "ROCKET PACK", "ENGINE UPGRADE", "SHIELD CHARGE" };
        string[] details =
        {
            "Adds five missiles to your launcher.",
            engineLevel >= 3
                ? "Maximum engine level reached."
                : $"Improves flight speed. Current level {engineLevel} of 3.",
            "Absorbs one collision and pushes the drone clear."
        };
        string[] current =
        {
            $"OWNED  {rocketAmmo:00}",
            $"LEVEL  {engineLevel}/3",
            $"OWNED  {shieldCharges:00}"
        };
        int[] costs = { 20, 50, 35 };

        for (int i = 0; i < shopItemRects.Length; i++)
        {
            Rectangle r = shopItemRects[i];
            bool available = points >= costs[i] && !(i == 1 && engineLevel >= 3);
            Color itemFillColor = available
                ? Color.FromArgb(255, 35, 60, 77)
                : Color.FromArgb(255, 30, 43, 55);
            using var itemFill = new SolidBrush(itemFillColor);
            using var itemBorder = new Pen(
                available ? Color.FromArgb(255, 76, 153, 162) : Color.FromArgb(120, 91, 115, 127),
                1f);
            using GraphicsPath itemPath = RoundedRectanglePath(r, 7);
            g.FillPath(itemFill, itemPath);
            g.DrawPath(itemBorder, itemPath);

            Rectangle iconRect = new Rectangle(r.X + 11, r.Y + 10, 32, 32);
            Color iconColor = i switch
            {
                0 => Color.FromArgb(255, 174, 81, 61),
                1 => Color.FromArgb(255, 49, 125, 153),
                _ => Color.FromArgb(255, 53, 143, 112)
            };
            using (var iconBrush = new SolidBrush(iconColor))
            using (GraphicsPath iconPath = RoundedRectanglePath(iconRect, 7))
                g.FillPath(iconBrush, iconPath);

            using var iconFont = new Font("Segoe UI", 11f, FontStyle.Bold);
            using var iconFormat = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center
            };
            string symbol = i == 0 ? "+" : i == 1 ? "↑" : "◇";
            g.DrawString(symbol, iconFont, white, iconRect, iconFormat);

            int textX = iconRect.Right + 11;
            int costWidth = 74;
            int textWidth = Math.Max(80, r.Right - costWidth - 24 - textX);
            g.DrawString(names[i], itemFont, white, textX, r.Y + 6);
            using (var detailFormat = new StringFormat
            {
                FormatFlags = StringFormatFlags.NoWrap,
                Trimming = StringTrimming.EllipsisCharacter
            })
            {
                g.DrawString(details[i], detailFont, muted,
                    new RectangleF(textX, r.Y + 25, textWidth, 17), detailFormat);
            }

            using var costFill = new SolidBrush(available
                ? Color.FromArgb(255, 83, 113, 71)
                : Color.FromArgb(255, 59, 68, 75));
            Rectangle costRect = new Rectangle(r.Right - 82, r.Y + 12, 72, 30);
            using GraphicsPath costPath = RoundedRectanglePath(costRect, 6);
            g.FillPath(costFill, costPath);

            using var costFormat = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center,
                FormatFlags = StringFormatFlags.NoWrap
            };
            string costText = i == 1 && engineLevel >= 3 ? "MAX" : costs[i] + " PTS";
            g.DrawString(costText, smallFont, white, costRect, costFormat);

            g.DrawString(current[i], smallFont, accentText,
                r.Right - 87, r.Y + 44);
        }

        using var hintFont = new Font("Segoe UI", 7.6f, FontStyle.Bold);
        using var hintFormat = new StringFormat
        {
            Alignment = StringAlignment.Near,
            LineAlignment = StringAlignment.Center,
            FormatFlags = StringFormatFlags.NoWrap,
            Trimming = StringTrimming.EllipsisCharacter
        };
        g.DrawString("SELECT AN ITEM TO UPGRADE YOUR AIRCRAFT", hintFont, muted,
            new RectangleF(shopPanelRect.X + 22, shopPanelRect.Bottom - 27,
                shopPanelRect.Width - 145, 16), hintFormat);

        DrawGameButton(g, shopButtonRect, "CLOSE  [B]",
            Color.FromArgb(255, 35, 119, 108));
    }

    private void DrawControls(Graphics g)
    {
        Color dark = Color.FromArgb(255, 22, 36, 50);
        Color white = Color.FromArgb(255, 250, 252, 253);
        Color cyan = Color.FromArgb(255, 40, 205, 230);

        float cx = trackRect.X + trackRect.Width / 2f;

        DrawOutlinedText(
            g,
            "THROTTLE",
            14f,
            white,
            dark,
            new RectangleF(cx - 70, trackRect.Y - 40, 140, 24)
        );

        g.FillRectangle(
            new SolidBrush(white),
            Rectangle.Inflate(trackRect, 3, 3)
        );

        g.FillRectangle(
            new SolidBrush(dark),
            trackRect
        );

        int hy = trackRect.Bottom -
            (int)(trackRect.Height * throttle);

        if (trackRect.Bottom - hy > 0)
        {
            g.FillRectangle(
                new SolidBrush(cyan),
                trackRect.X,
                hy,
                trackRect.Width,
                trackRect.Bottom - hy
            );
        }

        using (var tickDark = new Pen(dark, 4f))
        using (var tickWhite = new Pen(white, 2f))
        {
            for (int i = 0; i <= 4; i++)
            {
                int ty = trackRect.Bottom -
                    (int)(trackRect.Height * i / 4.0);

                foreach (var pen in new[] { tickDark, tickWhite })
                {
                    g.DrawLine(
                        pen,
                        trackRect.X - 18,
                        ty,
                        trackRect.X - 9,
                        ty
                    );

                    g.DrawLine(
                        pen,
                        trackRect.Right + 9,
                        ty,
                        trackRect.Right + 18,
                        ty
                    );
                }
            }
        }

        var handle = new Rectangle(
            trackRect.X - 17,
            hy - 10,
            trackRect.Width + 34,
            20
        );

        g.FillRectangle(new SolidBrush(white), handle);

        using (var hp = new Pen(dark, 3f))
        {
            g.DrawRectangle(hp, handle);
        }

        using (var grip = new Pen(dark, 2f))
        {
            g.DrawLine(
                grip,
                handle.X + 8,
                hy,
                handle.Right - 8,
                hy
            );
        }

        DrawOutlinedText(
            g,
            $"{throttle * 100:0}%",
            14f,
            white,
            dark,
            new RectangleF(
                cx - 40,
                trackRect.Bottom + 12,
                80,
                22
            )
        );

        var (ix, iy) = ReadInput();

        int activeIdx = -1;

        if (Math.Sqrt(ix * ix + iy * iy) > 0.3)
        {
            activeIdx =
                ((int)Math.Round(
                    Math.Atan2(iy, ix) / (Math.PI / 4)
                ) + 8) % 8;
        }

        Color idle = white;
        Color active = cyan;

        for (int i = 0; i < 8; i++)
        {
            double a = i * Math.PI / 4;

            double r0 = 28;
            double r1 = (i % 2 == 0) ? 68 : 52;

            DrawArrow(
                g,
                padCenter.X + Math.Cos(a) * r0,
                padCenter.Y + Math.Sin(a) * r0,
                padCenter.X + Math.Cos(a) * r1,
                padCenter.Y + Math.Sin(a) * r1,
                i == activeIdx ? active : idle
            );
        }

        float kx = padCenter.X + knob.X;
        float ky = padCenter.Y + knob.Y;

        Color knobColor = cruising
            ? Color.FromArgb(255, 60, 205, 110)
            : (dragKnob ? cyan : white);

        using (var kb = new SolidBrush(knobColor))
        using (var kp = new Pen(dark, 3f))
        {
            g.FillEllipse(
                kb,
                kx - 17,
                ky - 17,
                34,
                34
            );

            g.DrawEllipse(
                kp,
                kx - 17,
                ky - 17,
                34,
                34
            );
        }
    }

    private static void DrawArrow(
        Graphics g,
        double x1,
        double y1,
        double x2,
        double y2,
        Color color)
    {
        using (var outline = new Pen(
            Color.FromArgb(235, 22, 36, 50),
            9f)
        {
            StartCap = LineCap.Round
        })

        using (var capO = new AdjustableArrowCap(2.2f, 2.2f))
        {
            outline.CustomEndCap = capO;

            g.DrawLine(
                outline,
                (float)x1,
                (float)y1,
                (float)x2,
                (float)y2
            );
        }

        using (var pen = new Pen(color, 4.5f)
        {
            StartCap = LineCap.Round
        })

        using (var cap = new AdjustableArrowCap(2.6f, 2.6f))
        {
            pen.CustomEndCap = cap;

            g.DrawLine(
                pen,
                (float)x1,
                (float)y1,
                (float)x2,
                (float)y2
            );
        }
    }

    private static void DrawOutlinedText(
        Graphics g,
        string text,
        float emPx,
        Color fill,
        Color outline,
        RectangleF rect)
    {
        using var path = new GraphicsPath();

        using var family = new FontFamily("Segoe UI");

        using var sf = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center
        };

        path.AddString(
            text,
            family,
            (int)FontStyle.Bold,
            emPx,
            rect,
            sf
        );

        using var pen = new Pen(outline, 4f)
        {
            LineJoin = LineJoin.Round
        };

        g.DrawPath(pen, path);

        using var brush = new SolidBrush(fill);

        g.FillPath(brush, path);
    }

    private void DrawWorldBox(
        Graphics g,
        Bitmap b,
        Vec3 center,
        Vec3 size,
        Color top,
        Color front,
        Color side)
    {
        Vec3[] v = MakeBox(center, size);

        DrawBoxFaces(g, b, v, top, front, side);
    }

    private void DrawLocalBox(
        Graphics g,
        Bitmap b,
        Vec3 center,
        Vec3 size,
        Color top,
        Color front,
        Color side)
    {
        Vec3[] v = MakeBox(center, size);

        for (int i = 0; i < v.Length; i++)
            v[i] = DronePoint(v[i]);

        DrawBoxFaces(g, b, v, top, front, side);
    }

    private Vec3[] MakeBox(Vec3 c, Vec3 s)
    {
        double x = s.X * 0.5;
        double y = s.Y * 0.5;
        double z = s.Z * 0.5;

        return new[]
        {
            new Vec3(c.X - x, c.Y - y, c.Z - z),
            new Vec3(c.X + x, c.Y - y, c.Z - z),
            new Vec3(c.X + x, c.Y + y, c.Z - z),
            new Vec3(c.X - x, c.Y + y, c.Z - z),

            new Vec3(c.X - x, c.Y - y, c.Z + z),
            new Vec3(c.X + x, c.Y - y, c.Z + z),
            new Vec3(c.X + x, c.Y + y, c.Z + z),
            new Vec3(c.X - x, c.Y + y, c.Z + z)
        };
    }

    private void DrawBoxFaces(
        Graphics g,
        Bitmap b,
        Vec3[] v,
        Color top,
        Color front,
        Color side)
    {
        DrawWorldPolygon(
            g,
            new[] { v[3], v[2], v[6], v[7] },
            top
        );

        DrawWorldPolygon(
            g,
            new[] { v[1], v[5], v[6], v[2] },
            side
        );

        DrawWorldPolygon(
            g,
            new[] { v[4], v[5], v[6], v[7] },
            front
        );

        int[,] edges =
        {
            { 0, 1 }, { 1, 2 }, { 2, 3 }, { 3, 0 },
            { 4, 5 }, { 5, 6 }, { 6, 7 }, { 7, 4 },
            { 0, 4 }, { 1, 5 }, { 2, 6 }, { 3, 7 }
        };

        for (int i = 0; i < edges.GetLength(0); i++)
        {
            DrawWorldLine(
                b,
                v[edges[i, 0]],
                v[edges[i, 1]],
                Color.FromArgb(255, 46, 63, 75)
            );
        }
    }

    private void DrawLocalPolygon(
        Graphics g,
        Vec3[] points,
        Color color)
    {
        Vec3[] world = new Vec3[points.Length];

        for (int i = 0; i < points.Length; i++)
            world[i] = DronePoint(points[i]);

        DrawWorldPolygon(g, world, color);
    }

    private void DrawWorldPolygon(
        Graphics g,
        Vec3[] vertices,
        Color color)
    {
        PointF[] points = new PointF[vertices.Length];

        for (int i = 0; i < vertices.Length; i++)
        {
            var p = Project(vertices[i]);

            if (!p.HasValue)
                return;

            points[i] = new PointF(
                p.Value.X,
                p.Value.Y
            );
        }

        using var brush = new SolidBrush(color);

        g.FillPolygon(brush, points);
    }

    private void DrawWorldLine(
        Bitmap b,
        Vec3 a,
        Vec3 c,
        Color color)
    {
        var p1 = Project(a);
        var p2 = Project(c);

        if (!p1.HasValue || !p2.HasValue)
            return;

        List<Point> points = algorithmName switch
        {
            "Basic" => Algorithms.Basic(
                p1.Value.X,
                p1.Value.Y,
                p2.Value.X,
                p2.Value.Y
            ),

            "Incremental" => Algorithms.Incremental(
                p1.Value.X,
                p1.Value.Y,
                p2.Value.X,
                p2.Value.Y
            ),

            "DDA" => Algorithms.DDA(
                p1.Value.X,
                p1.Value.Y,
                p2.Value.X,
                p2.Value.Y
            ),

            _ => Algorithms.Bresenham(
                p1.Value.X,
                p1.Value.Y,
                p2.Value.X,
                p2.Value.Y
            )
        };

        foreach (Point p in points)
        {
            if (p.X >= 0 &&
                p.X < b.Width &&
                p.Y >= 0 &&
                p.Y < b.Height)
            {
                b.SetPixel(p.X, p.Y, color);
            }
        }
    }

    private void DrawLocalLine(
        Bitmap b,
        Vec3 a,
        Vec3 c,
        Color color)
    {
        DrawWorldLine(
            b,
            DronePoint(a),
            DronePoint(c),
            color
        );
    }

    private void DrawWorldCircle(
        Bitmap b,
        Vec3 center,
        double radius,
        Color color)
    {
        var p = Project(center);

        if (!p.HasValue)
            return;

        int r = Math.Clamp(
            (int)Math.Round(radius * ProjectionScale * 0.72),
            2,
            28
        );

        CircleRectangular.Draw(
            b,
            p.Value.X,
            p.Value.Y,
            r,
            color,
            CircleMethod.Midpoint
        );
    }

    private void DrawLocalCircle(
        Bitmap b,
        Vec3 local,
        double radius,
        Color color)
    {
        DrawWorldCircle(
            b,
            DronePoint(local),
            radius * DroneVisualScale,
            color
        );
    }

    private void DrawLocalRing(
        Graphics g,
        Bitmap b,
        Vec3 center,
        double radius,
        Color color)
    {
        const int segments = 28;

        Vec3? previous = null;

        for (int i = 0; i <= segments; i++)
        {
            double angle = i * Math.PI * 2 / segments;

            Vec3 local = new(
                center.X + Math.Cos(angle) * radius,
                center.Y,
                center.Z + Math.Sin(angle) * radius
            );

            Vec3 world = DronePoint(local);

            if (previous.HasValue)
            {
                DrawWorldLine(
                    b,
                    previous.Value,
                    world,
                    color
                );
            }

            previous = world;
        }
    }

    private const double DroneVisualScale = 2.6;

    private Vec3 DronePoint(Vec3 local)
    {
        Vec3 rotated = Rotate(local, pitch, roll, yaw);

        return new Vec3(
            droneX + rotated.X * DroneVisualScale,
            droneY + rotated.Y * DroneVisualScale,
            droneZ + rotated.Z * DroneVisualScale
        );
    }

    private double ProjectionScale =>
        Math.Clamp(
            Math.Min(
                view.ClientSize.Width / 25.5,
                view.ClientSize.Height / 17.0
            ),
            31.0,
            47.0
        );

    private ScreenPoint? Project(Vec3 world)
    {
        if (activeCamera >= 0)
        {
            Vec3 camera = CameraWorldPosition(activeCamera);
            double cameraOffset = activeCamera switch
            {
                0 => -0.16,
                1 => 0.16,
                2 => -Math.PI / 2.0,
                3 => Math.PI / 2.0,
                4 => Math.PI - 0.16,
                5 => Math.PI + 0.16,
                _ => 0.0
            };

            double cameraYaw = yaw + cameraOffset;
            double dx = world.X - camera.X;
            double dz = world.Z - camera.Z;

            double forward = dx * Math.Cos(cameraYaw) + dz * Math.Sin(cameraYaw);
            double lateral = -dx * Math.Sin(cameraYaw) + dz * Math.Cos(cameraYaw);
            if (forward <= 0.20)
                return null;

            double focal = Math.Min(view.ClientSize.Width, view.ClientSize.Height) * 0.78;
            double sxCamera = view.ClientSize.Width * 0.5 + lateral * focal / forward;
            double syCamera = view.ClientSize.Height * 0.46 - (world.Y - camera.Y) * focal / forward;

            if (double.IsNaN(sxCamera) || double.IsNaN(syCamera) ||
                double.IsInfinity(sxCamera) || double.IsInfinity(syCamera) ||
                Math.Abs(sxCamera) > view.ClientSize.Width * 5 ||
                Math.Abs(syCamera) > view.ClientSize.Height * 5)
                return null;

            return new ScreenPoint((int)Math.Round(sxCamera), (int)Math.Round(syCamera));
        }

        double scale = ProjectionScale;
        double anchorX = view.ClientSize.Width * 0.31;
        double anchorY = view.ClientSize.Height * 0.505;
        double depth = Math.Max(8.0, 24.0 + (world.Z - droneZ));
        double depthScale = 24.0 / depth;
        double sx = anchorX + (world.X - droneX) * scale * depthScale + (world.Z - droneZ) * scale * 0.52;
        double sy = anchorY - (world.Y - droneY) * scale * depthScale - (world.Z - droneZ) * scale * 0.43;

        if (double.IsNaN(sx) || double.IsNaN(sy) ||
            double.IsInfinity(sx) || double.IsInfinity(sy) ||
            Math.Abs(sx) > view.ClientSize.Width * 5 ||
            Math.Abs(sy) > view.ClientSize.Height * 5)
            return null;

        return new ScreenPoint((int)Math.Round(sx), (int)Math.Round(sy));
    }


    private static Vec3 Rotate(
        Vec3 p,
        double pitch,
        double roll,
        double yaw)
    {
        double cp = Math.Cos(pitch);
        double sp = Math.Sin(pitch);

        double cr = Math.Cos(roll);
        double sr = Math.Sin(roll);

        double cy = Math.Cos(yaw);
        double sy = Math.Sin(yaw);

        double y1 = p.Y * cp - p.Z * sp;
        double z1 = p.Y * sp + p.Z * cp;

        double x2 = p.X * cr - y1 * sr;
        double y2 = p.X * sr + y1 * cr;

        double x3 = x2 * cy + z1 * sy;
        double z3 = -x2 * sy + z1 * cy;

        return new Vec3(x3, y2, z3);
    }

    private static Color Lighten(Color c, float amount) =>
        Color.FromArgb(
            c.A,
            Math.Clamp((int)(c.R * amount), 0, 255),
            Math.Clamp((int)(c.G * amount), 0, 255),
            Math.Clamp((int)(c.B * amount), 0, 255)
        );

    private static Color Darken(Color c, float amount) =>
        Color.FromArgb(
            c.A,
            Math.Clamp((int)(c.R * amount), 0, 255),
            Math.Clamp((int)(c.G * amount), 0, 255),
            Math.Clamp((int)(c.B * amount), 0, 255)
        );

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            timer.Stop();
            timer.Dispose();
            frame?.Dispose();
        }

        base.Dispose(disposing);
    }

    private struct Hurdle
    {
        public double X;
        public double Bottom;
        public double Z;
        public double Width;
        public double Height;
        public double Depth;
        public int Kind;

        public void Reset(Random random, double x)
        {
            X = x;
            Z = 0.0;

            Width = 2.2 + random.NextDouble() * 1.4;
            Height = 2.0 + random.NextDouble() * 1.6;

            Depth = 3.0;
            Bottom = 0.05;

            Kind = random.Next(0, 3);
        }
    }

    private readonly struct Vec3
    {
        public readonly double X;
        public readonly double Y;
        public readonly double Z;

        public Vec3(double x, double y, double z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public static Vec3 operator +(
            Vec3 a,
            Vec3 b) =>
            new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);

        public static Vec3 operator -(
            Vec3 a,
            Vec3 b) =>
            new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);

        public static Vec3 operator *(
            Vec3 a,
            double scale) =>
            new(a.X * scale, a.Y * scale, a.Z * scale);
    }

    private readonly struct ScreenPoint
    {
        public readonly int X;
        public readonly int Y;

        public ScreenPoint(int x, int y)
        {
            X = x;
            Y = y;
        }
    }
}