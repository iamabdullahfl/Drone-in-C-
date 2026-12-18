using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace Drone;

public sealed partial class DroneForm
{
    private sealed class Shot
    {
        public double X, Y, Vx, Vy, Life = 6;
    }

    private sealed class Crate
    {
        public double X, Y;
        public int Kind;
    }

    private readonly List<Shot> enemyShots = new();
    private readonly List<Shot> flares = new();
    private Crate? crate;

    // Regular ground hostiles are deliberately uncommon. The boss is the main combat encounter.
    private double soldierX, soldierCooldown, muzzleFlash, nextSoldierAt = 34;
    private int soldierHealth = 3, soldierKills, combo;
    private bool soldierActive;

    private double bossX, bossY, bossZ, bossCooldown, bossFlash, bossRotor, bossNextAt = 0;
    private int bossHealth, bossDefeats;
    private const int BossMaxHealth = 10;
    private bool bossActive;

    private int hull = 100, flareAmmo = 3;
    private double flareCooldown, crateTimer = 6, noticeTimer;
    private string notice = "";
    private bool DroneDown => hull <= 0;

    private void Say(string text)
    {
        notice = text;
        noticeTimer = 2.0;
    }

    private void ResetRun()
    {
        enemyShots.Clear();
        flares.Clear();
        crate = null;
        notice = "";

        soldierX = soldierCooldown = muzzleFlash = 0;
        nextSoldierAt = 34;
        soldierHealth = 3;
        soldierKills = combo = 0;
        soldierActive = false;

        bossX = bossY = bossZ = bossCooldown = bossFlash = bossRotor = 0;
        bossHealth = bossDefeats = 0;
        bossNextAt = 0;
        bossActive = false;

        hull = 100;
        flareAmmo = 3;
        flareCooldown = noticeTimer = 0;
        crateTimer = 6;

        ResetRunBase();
        SpawnBoss();
        Render();
    }

    private void UpdateSimulation()
    {
        if (DroneDown)
        {
            Render();
            return;
        }

        if (!paused && !shopOpen)
            UpdateCombat(timer.Interval / 1000.0);

        if (DroneDown)
        {
            Render();
            return;
        }

        if (!shopOpen)
            UpdateSimulationBase();
        else
            Render();
    }

    private void DeployFlare()
    {
        if (paused || shopOpen || DroneDown || flareAmmo <= 0 || flareCooldown > 0)
            return;

        flareAmmo--;
        flareCooldown = 1.5;
        for (int i = -1; i <= 1; i++)
        {
            flares.Add(new Shot
            {
                X = droneX - 1,
                Y = droneY,
                Vx = 0.04 * i,
                Vy = -0.05 + 0.03 * i,
                Life = 2.2
            });
        }
        Say("COUNTERMEASURES DEPLOYED");
    }

    private void UpdateCombat(double dt)
    {
        noticeTimer = Math.Max(0, noticeTimer - dt);
        flareCooldown = Math.Max(0, flareCooldown - dt);
        muzzleFlash = Math.Max(0, muzzleFlash - dt);
        bossFlash = Math.Max(0, bossFlash - dt);
        bossRotor += dt * (bossHealth <= BossMaxHealth / 2 ? 15.0 : 10.0);

        // Boss encounter takes priority; ordinary patrols stay sparse and never stack with it.
        if (!bossActive && droneX >= bossNextAt)
            SpawnBoss();

        if (bossActive)
            UpdateBoss(dt);
        else
            UpdatePatrol(dt);

        UpdatePlayerMissileHits();
        UpdateFlares(dt);
        UpdateEnemyShots(dt);
        UpdateSupplyCrate(dt);
    }

    private void UpdatePatrol(double dt)
    {
        if (bossActive)
            return;

        if (!soldierActive)
        {
            if (droneX >= nextSoldierAt)
                SpawnSoldier();
            return;
        }

        if (soldierX < droneX - 9)
        {
            soldierActive = false;
            nextSoldierAt = droneX + 64;
            return;
        }

        soldierCooldown -= dt;
        double range = soldierX - droneX;
        if (soldierCooldown <= 0 && range > 5 && range < 28)
        {
            double dx = droneX - soldierX;
            double dy = droneY - 2.4;
            double len = Math.Max(0.001, Math.Sqrt(dx * dx + dy * dy));
            enemyShots.Add(new Shot
            {
                X = soldierX - 0.8,
                Y = 2.4,
                Vx = dx / len * 0.19,
                Vy = dy / len * 0.19
            });
            soldierCooldown = 4.6;
            muzzleFlash = 0.18;
            Say("PATROL FIRING");
        }
    }

    private void SpawnSoldier()
    {
        if (bossActive)
            return;

        soldierX = droneX + 15;
        int attempts = 0;
        while (attempts++ < 16 && hurdles.Exists(h => Math.Abs(h.X - soldierX) < 4.0))
            soldierX += 2;

        soldierHealth = 3;
        soldierCooldown = 2.2;
        soldierActive = true;
        Say("GROUND PATROL DETECTED");
    }

    private void SpawnBoss()
    {
        bossActive = true;
        bossNextAt = double.PositiveInfinity;
        bossHealth = BossMaxHealth;
        bossX = droneX + 12;
        bossY = 4.1;
        bossZ = 0;
        bossCooldown = 2.7;
        bossFlash = 0;
        soldierActive = false;
        nextSoldierAt = droneX + 55;
        Say("WARNING  /  HOSTILE DRONE BOSS");
    }

    private void UpdateBoss(double dt)
    {
        int phase = bossHealth <= BossMaxHealth / 2 ? 2 : 1;
        bossX = droneX + 12.0 + Math.Sin(elapsed * 0.72) * 0.9;
        bossY = Math.Clamp(4.0 + Math.Sin(elapsed * (phase == 2 ? 1.55 : 1.05)) * (phase == 2 ? 1.35 : 0.95), 2.0, 6.4);
        bossZ = Math.Sin(elapsed * 0.82) * 1.15;

        bossCooldown -= dt;
        if (bossCooldown > 0)
            return;

        FireBossSalvo(phase);
        bossCooldown = phase == 2 ? 1.65 : 2.65;
        Say(phase == 2 ? "BOSS OVERDRIVE  /  INCOMING SALVO" : "BOSS TARGETING  /  EVADE");
    }

    private void FireBossSalvo(int phase)
    {
        double originX = bossX - 1.6;
        double originY = bossY;
        double dx = droneX - originX;
        double dy = droneY - originY;
        double len = Math.Max(0.001, Math.Sqrt(dx * dx + dy * dy));
        double speed = phase == 2 ? 0.30 : 0.235;
        double spread = phase == 2 ? 0.105 : 0.075;

        for (int i = -1; i <= 1; i++)
        {
            enemyShots.Add(new Shot
            {
                X = originX,
                Y = originY,
                Vx = dx / len * speed,
                Vy = dy / len * speed + i * spread,
                Life = 6.5
            });
        }
    }

    private void UpdatePlayerMissileHits()
    {
        for (int i = rockets.Count - 1; i >= 0; i--)
        {
            Vec3 r = rockets[i];
            int intercepted = enemyShots.FindIndex(s =>
                s.X >= r.X - 0.25 && s.X <= r.X + 1.55 && Math.Abs(s.Y - r.Y) < 0.8);

            if (intercepted >= 0)
            {
                enemyShots.RemoveAt(intercepted);
                rockets.RemoveAt(i);
                points += 8;
                Say("AIR INTERCEPT  +8");
                continue;
            }

            if (bossActive &&
                r.X + 1.38 >= bossX - 2.15 && r.X <= bossX + 2.0 &&
                Math.Abs(r.Y - bossY) <= 1.85)
            {
                rockets.RemoveAt(i);
                bossHealth = Math.Max(0, bossHealth - 2);
                bossFlash = 0.22;
                points += 5;

                if (bossHealth <= 0)
                {
                    bossActive = false;
                    bossDefeats++;
                    points += 120;
                    rocketAmmo += 4;
                    enemyShots.Clear();
                    bossNextAt = droneX + 220;
                    nextSoldierAt = droneX + 64;
                    crateTimer = Math.Min(crateTimer, 2.5);
                    combo++;
                    Say("BOSS DESTROYED  /  +125  /  +4 MISSILES");
                }
                else
                {
                    Say(bossHealth <= BossMaxHealth / 2 ? "BOSS ARMOR BREACHED  /  PHASE 02" : "BOSS ARMOR HIT");
                }
                continue;
            }

            if (!bossActive && soldierActive &&
                r.X + 1.38 >= soldierX - 0.65 && r.X <= soldierX + 0.8 &&
                r.Y >= 0.4 && r.Y <= 3.5)
            {
                rockets.RemoveAt(i);
                if (--soldierHealth > 0)
                {
                    Say("PATROL HIT");
                    continue;
                }

                soldierKills++;
                combo++;
                int reward = 20 * Math.Min(combo, 4);
                points += reward;
                soldierActive = false;
                nextSoldierAt = droneX + 64;
                Say($"PATROL CLEARED  +{reward}");
            }
        }
    }

    private void UpdateFlares(double dt)
    {
        foreach (Shot flare in flares)
        {
            flare.X += flare.Vx;
            flare.Y += flare.Vy;
            flare.Life -= dt;
        }
        flares.RemoveAll(f => f.Life <= 0 || f.Y < 0);
    }

    private void UpdateEnemyShots(double dt)
    {
        for (int i = enemyShots.Count - 1; i >= 0; i--)
        {
            Shot shot = enemyShots[i];
            Shot? decoy = flares.Count > 0 ? flares[0] : null;
            double targetX = decoy?.X ?? droneX;
            double targetY = decoy?.Y ?? droneY;
            double dx = targetX - shot.X;
            double dy = targetY - shot.Y;
            double distance = Math.Max(0.001, Math.Sqrt(dx * dx + dy * dy));

            // Flares pull incoming rounds off course. Homing is intentionally gentle and dodgeable.
            if (decoy != null || distance > 6)
            {
                double turn = decoy != null ? 0.20 : 0.025;
                double desiredSpeed = 0.22;
                shot.Vx += (dx / distance * desiredSpeed - shot.Vx) * turn;
                shot.Vy += (dy / distance * desiredSpeed - shot.Vy) * turn;
            }

            shot.X += shot.Vx;
            shot.Y += shot.Vy;
            shot.Life -= dt;

            if (decoy != null && distance < 0.8)
            {
                enemyShots.RemoveAt(i);
                Say("MISSILE DECOYED");
            }
            else if (Math.Abs(shot.X - droneX) < 2.2 && Math.Abs(shot.Y - droneY) < 0.9)
            {
                enemyShots.RemoveAt(i);
                combo = 0;
                if (shieldCharges > 0)
                {
                    shieldCharges--;
                    Say("SHIELD ABSORBED HIT");
                }
                else
                {
                    hull = Math.Max(0, hull - 25);
                    Say("HULL HIT  /  -25%");
                    if (DroneDown)
                    {
                        cruising = false;
                        ClearMovementInput();
                    }
                }
            }
            else if (shot.Life <= 0 || shot.Y < 0 || shot.Y > 9 || shot.X < droneX - 4)
            {
                enemyShots.RemoveAt(i);
            }
        }
    }

    private void UpdateSupplyCrate(double dt)
    {
        if (crate == null && (crateTimer -= dt) <= 0)
        {
            crate = new Crate
            {
                X = droneX + 17,
                Y = 2.5 + random.NextDouble() * 3.5,
                Kind = random.Next(3)
            };
        }

        if (crate == null)
            return;

        crate.Y = Math.Max(1.0, crate.Y - 0.35 * dt);
        if (Math.Abs(crate.X - droneX) < 2.4 && Math.Abs(crate.Y - droneY) < 1.4)
        {
            if (crate.Kind == 0)
            {
                rocketAmmo += 4;
                Say("SUPPLY ACQUIRED  /  +4 MISSILES");
            }
            else if (crate.Kind == 1)
            {
                flareAmmo += 2;
                Say("SUPPLY ACQUIRED  /  +2 FLARES");
            }
            else
            {
                hull = Math.Min(100, hull + 30);
                Say("FIELD REPAIR  /  +30 HULL");
            }
            crate = null;
            crateTimer = 9;
        }
        else if (crate.X < droneX - 9)
        {
            crate = null;
            crateTimer = 5;
        }
    }

    private void DrawCombatWorld(Graphics g, Bitmap b)
    {
        if (!bossActive && soldierActive)
            DrawSoldier(g);

        if (bossActive)
            DrawBossDrone(g);

        foreach (Shot shot in enemyShots)
        {
            ScreenPoint? head = Project(new Vec3(shot.X, shot.Y, 0));
            ScreenPoint? tail = Project(new Vec3(shot.X - shot.Vx * 6, shot.Y - shot.Vy * 6, 0));
            if (head == null || tail == null)
                continue;

            PointF h = new(head.Value.X, head.Value.Y);
            PointF t = new(tail.Value.X, tail.Value.Y);
            float dx = h.X - t.X;
            float dy = h.Y - t.Y;
            float length = Math.Max(1f, (float)Math.Sqrt(dx * dx + dy * dy));
            float ux = dx / length;
            float uy = dy / length;
            float px = -uy;
            float py = ux;
            PointF nose = new(h.X + ux * 5f, h.Y + uy * 5f);
            PointF rear = new(h.X - ux * 8f, h.Y - uy * 8f);

            using var smoke = new Pen(Color.FromArgb(105, 255, 130, 55), 8f);
            using var trail = new Pen(Color.FromArgb(225, 238, 77, 58), 3f);
            using var casing = new SolidBrush(Color.FromArgb(255, 64, 75, 86));
            using var outline = new Pen(Color.FromArgb(255, 22, 29, 37), 1.2f);
            g.DrawLine(smoke, t, rear);
            g.DrawLine(trail, t, rear);

            PointF[] bodyPoints =
            {
                nose,
                new(rear.X + px * 3f, rear.Y + py * 3f),
                new(rear.X - px * 3f, rear.Y - py * 3f)
            };
            g.FillPolygon(casing, bodyPoints);
            g.DrawPolygon(outline, bodyPoints);
            using var glow = new SolidBrush(Color.FromArgb(135, 255, 94, 55));
            g.FillEllipse(glow, h.X - 7, h.Y - 7, 14, 14);
            g.FillEllipse(Brushes.OrangeRed, h.X - 3, h.Y - 3, 6, 6);
        }

        foreach (Shot flare in flares)
        {
            ScreenPoint? p = Project(new Vec3(flare.X, flare.Y, 0));
            if (p == null)
                continue;

            using var glow = new SolidBrush(Color.FromArgb(75, 255, 194, 65));
            using var core = new SolidBrush(Color.FromArgb(235, 255, 238, 190));
            g.FillEllipse(glow, p.Value.X - 17, p.Value.Y - 17, 34, 34);
            g.FillEllipse(core, p.Value.X - 4, p.Value.Y - 4, 8, 8);
        }

        if (crate != null && Project(new Vec3(crate.X, crate.Y, 0)) is ScreenPoint c)
        {
            Rectangle box = new(c.X - 30, c.Y - 22, 60, 44);
            Color tone = crate.Kind == 0 ? Color.FromArgb(190, 80, 55)
                       : crate.Kind == 1 ? Color.FromArgb(200, 145, 40)
                       : Color.FromArgb(50, 140, 90);
            using var chute = new SolidBrush(Color.FromArgb(220, 238, 240, 230));
            using var chord = new Pen(Color.FromArgb(180, 45, 58, 65), 1.2f);
            g.FillPie(chute, c.X - 34, c.Y - 68, 68, 44, 180, 180);
            g.DrawLine(chord, c.X - 34, c.Y - 46, box.Left, box.Top);
            g.DrawLine(chord, c.X + 34, c.Y - 46, box.Right, box.Top);
            string label = crate.Kind == 0 ? "AMMO" : crate.Kind == 1 ? "FLARE" : "REPAIR";
            GameButton.Draw(g, box, label, tone);
        }
    }

    private void DrawBossDrone(Graphics g)
    {
        if (Project(new Vec3(bossX, bossY, bossZ)) is not ScreenPoint center)
            return;

        float scale = Math.Clamp((float)(ProjectionScale * 1.18), 34f, 58f);
        float cx = center.X;
        float cy = center.Y;
        float s = scale;
        bool flashing = bossFlash > 0;

        using (var shadow = new SolidBrush(Color.FromArgb(75, 0, 0, 0)))
            g.FillEllipse(shadow, cx - s * 1.35f, cy + s * 0.36f, s * 2.7f, s * 0.42f);

        // Rotor pods and spinning blades establish a different silhouette from the player's quadcopter.
        for (int side = -1; side <= 1; side += 2)
        {
            float podX = cx + side * s * 0.92f;
            float podY = cy - s * 0.03f;
            using var podGlow = new SolidBrush(Color.FromArgb(65, 255, 63, 57));
            using var podFill = new SolidBrush(Color.FromArgb(255, 33, 42, 55));
            using var podEdge = new Pen(Color.FromArgb(255, 183, 75, 66), 2.2f);
            g.FillEllipse(podGlow, podX - s * 0.42f, podY - s * 0.42f, s * 0.84f, s * 0.84f);
            g.FillEllipse(podFill, podX - s * 0.30f, podY - s * 0.30f, s * 0.60f, s * 0.60f);
            g.DrawEllipse(podEdge, podX - s * 0.30f, podY - s * 0.30f, s * 0.60f, s * 0.60f);

            float bladeAngle = (float)bossRotor * side;
            using var bladePen = new Pen(Color.FromArgb(220, 180, 196, 205), Math.Max(2f, s * 0.055f));
            g.DrawLine(bladePen,
                podX - (float)Math.Cos(bladeAngle) * s * 0.40f,
                podY - (float)Math.Sin(bladeAngle) * s * 0.40f,
                podX + (float)Math.Cos(bladeAngle) * s * 0.40f,
                podY + (float)Math.Sin(bladeAngle) * s * 0.40f);
        }

        PointF[] leftWing =
        {
            new(cx - s * 0.72f, cy - s * 0.10f),
            new(cx - s * 1.45f, cy - s * 0.54f),
            new(cx - s * 1.18f, cy + s * 0.25f),
            new(cx - s * 0.55f, cy + s * 0.30f)
        };
        PointF[] rightWing =
        {
            new(cx + s * 0.48f, cy - s * 0.10f),
            new(cx + s * 1.38f, cy - s * 0.44f),
            new(cx + s * 1.17f, cy + s * 0.29f),
            new(cx + s * 0.38f, cy + s * 0.30f)
        };

        using (var wingFill = new SolidBrush(Color.FromArgb(255, 88, 45, 50)))
        using (var wingEdge = new Pen(Color.FromArgb(255, 203, 91, 72), 2f))
        {
            g.FillPolygon(wingFill, leftWing);
            g.FillPolygon(wingFill, rightWing);
            g.DrawPolygon(wingEdge, leftWing);
            g.DrawPolygon(wingEdge, rightWing);
        }

        PointF[] body =
        {
            new(cx - s * 0.95f, cy),
            new(cx - s * 0.55f, cy - s * 0.43f),
            new(cx + s * 0.45f, cy - s * 0.42f),
            new(cx + s * 0.95f, cy),
            new(cx + s * 0.48f, cy + s * 0.40f),
            new(cx - s * 0.56f, cy + s * 0.40f)
        };

        using (var bodyFill = new SolidBrush(flashing ? Color.FromArgb(255, 224, 119, 91) : Color.FromArgb(255, 46, 57, 72)))
        using (var bodyEdge = new Pen(Color.FromArgb(255, 220, 104, 82), 2.5f))
        using (var inner = new SolidBrush(Color.FromArgb(255, 24, 32, 44)))
        {
            g.FillPolygon(bodyFill, body);
            g.DrawPolygon(bodyEdge, body);
            PointF[] armor =
            {
                new(cx - s * 0.46f, cy - s * 0.21f),
                new(cx + s * 0.38f, cy - s * 0.21f),
                new(cx + s * 0.58f, cy),
                new(cx + s * 0.33f, cy + s * 0.22f),
                new(cx - s * 0.39f, cy + s * 0.22f),
                new(cx - s * 0.63f, cy)
            };
            g.FillPolygon(inner, armor);
        }

        using (var eyeGlow = new SolidBrush(Color.FromArgb(85, 255, 58, 49)))
        using (var eye = new SolidBrush(Color.FromArgb(255, 255, 74, 61)))
        using (var eyeCore = new SolidBrush(Color.FromArgb(255, 255, 220, 178)))
        {
            g.FillEllipse(eyeGlow, cx - s * 0.27f, cy - s * 0.23f, s * 0.54f, s * 0.46f);
            g.FillEllipse(eye, cx - s * 0.17f, cy - s * 0.105f, s * 0.34f, s * 0.21f);
            g.FillEllipse(eyeCore, cx - s * 0.055f, cy - s * 0.055f, s * 0.11f, s * 0.11f);
        }

        using var labelFont = new Font("Bahnschrift", 10f, FontStyle.Bold, GraphicsUnit.Pixel);
        using var labelBrush = new SolidBrush(Color.FromArgb(240, 255, 211, 170));
        using var labelFormat = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap };
        RectangleF label = new(cx - s * 1.25f, cy - s * 0.92f, s * 2.5f, 15f);
        g.DrawString("WARDEN  /  HOSTILE DRONE", labelFont, labelBrush, label, labelFormat);

        // Small world-space health strip remains visible even when the main HUD is busy.
        float barWidth = s * 1.65f;
        RectangleF barBack = new(cx - barWidth / 2, cy + s * 0.60f, barWidth, 5f);
        using var barBg = new SolidBrush(Color.FromArgb(210, 16, 22, 30));
        using var barFill = new SolidBrush(Color.FromArgb(255, 225, 73, 62));
        g.FillRectangle(barBg, barBack);
        g.FillRectangle(barFill, barBack.X, barBack.Y, barBack.Width * bossHealth / BossMaxHealth, barBack.Height);
    }

    private void DrawSoldier(Graphics g)
    {
        if (Project(new Vec3(soldierX, 0, 0)) is not ScreenPoint foot ||
            Project(new Vec3(soldierX, 3.2, 0)) is not ScreenPoint top)
            return;

        float u = (foot.Y - top.Y) / 100f;
        if (u <= 0 || float.IsNaN(u) || float.IsInfinity(u))
            return;

        PointF P(float x, float y) => new(foot.X + x * u, foot.Y - y * u);
        void Poly(Color color, params PointF[] pts)
        {
            using var brush = new SolidBrush(color);
            g.FillPolygon(brush, pts);
        }
        void Limb(Color color, float width, params PointF[] pts)
        {
            using var pen = new Pen(color, width * u)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round
            };
            g.DrawLines(pen, pts);
        }

        Color uniform = Color.FromArgb(92, 104, 60);
        Color dark = Color.FromArgb(48, 56, 36);
        Color skin = Color.FromArgb(205, 160, 120);
        Color metal = Color.FromArgb(30, 34, 38);

        using (var shadow = new SolidBrush(Color.FromArgb(70, 0, 0, 0)))
            g.FillEllipse(shadow, foot.X - 26 * u, foot.Y - 4 * u, 52 * u, 9 * u);

        Limb(uniform, 10, P(-4, 44), P(-12, 24), P(-14, 5));
        Limb(uniform, 10, P(4, 44), P(12, 25), P(13, 5));
        Limb(metal, 8, P(-18, 3), P(-11, 3));
        Limb(metal, 8, P(8, 3), P(16, 3));
        Poly(uniform, P(-13, 74), P(11, 74), P(9, 42), P(-9, 42));
        Poly(dark, P(-10, 70), P(8, 70), P(7, 50), P(-8, 50));
        Limb(metal, 3, P(-9, 45), P(8, 45));
        using (var skinBrush = new SolidBrush(skin))
            g.FillEllipse(skinBrush, foot.X - 8 * u, foot.Y - 92 * u, 16 * u, 17 * u);
        Poly(dark, P(-12, 85), P(-8, 95), P(1, 98), P(9, 93), P(11, 85));
        Limb(metal, 9, P(-28, 77), P(18, 70));
        Limb(dark, 12, P(-27, 77), P(-22, 76));
        Limb(uniform, 7, P(-10, 69), P(-19, 58), P(-16, 72));
        Limb(uniform, 7, P(8, 69), P(8, 56), P(1, 72));

        if (muzzleFlash > 0)
            g.FillEllipse(Brushes.Gold, foot.X - 44 * u, foot.Y - 87 * u, 18 * u, 18 * u);

        for (int i = 0; i < 3; i++)
        {
            using var health = new SolidBrush(i < soldierHealth ? Color.FromArgb(230, 190, 60, 49) : Color.FromArgb(120, 70, 70, 70));
            g.FillRectangle(health, foot.X + (-17 + i * 12) * u, foot.Y - 110 * u, 10 * u, 5 * u);
        }

        using var targetFont = new Font("Bahnschrift", Math.Clamp(10f * u, 8f, 14f), FontStyle.Bold, GraphicsUnit.Pixel);
        RectangleF tag = new(foot.X - 34 * u, top.Y - 27 * u, 68 * u, 15 * u);
        using (var tagFill = new SolidBrush(Color.FromArgb(190, 16, 26, 34)))
            g.FillRectangle(tagFill, tag);
        using var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap };
        using var label = new SolidBrush(Color.FromArgb(255, 255, 220, 145));
        g.DrawString("PATROL", targetFont, label, tag, format);
    }
}
