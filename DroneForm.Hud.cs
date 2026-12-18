using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Drone;

public sealed partial class DroneForm
{
    private Rectangle flareButtonRect;

    private void UpdateLayout()
    {
        UpdateLayoutBase();
        int w = Math.Max(1, view.ClientSize.Width);
        int h = Math.Max(1, view.ClientSize.Height);

        const int margin = 14;
        gameHudRect = new Rectangle(margin, margin, 294, 176);

        const int cameraWidth = 62;
        const int cameraGap = 7;
        int cameraTotal = 6 * cameraWidth + 5 * cameraGap;
        int cameraStart = Math.Max(margin, w - margin - cameraTotal);
        for (int i = 0; i < cameraButtonRects.Length; i++)
        {
            cameraButtonRects[i] = new Rectangle(
                cameraStart + i * (cameraWidth + cameraGap), margin,
                cameraWidth, 46);
        }

        const int actionWidth = 112;
        const int actionHeight = 58;
        const int actionGap = 8;
        int actionX = Math.Max(margin, w - margin - (3 * actionWidth + 2 * actionGap));
        int actionY = Math.Max(margin, h - actionHeight - 16);
        flareButtonRect = new Rectangle(actionX, actionY, actionWidth, actionHeight);

        if (!shopOpen)
            shopButtonRect = new Rectangle(actionX + actionWidth + actionGap, actionY, actionWidth, actionHeight);
        fireButtonRect = new Rectangle(actionX + 2 * (actionWidth + actionGap), actionY, actionWidth, actionHeight);
    }

    private Rectangle DownButtonRect =>
        new(Math.Max(12, view.ClientSize.Width / 2 - 110),
            Math.Max(12, view.ClientSize.Height / 2 + 20), 220, 54);

    private void OnMouseDownPanel(object? sender, MouseEventArgs e)
    {
        UpdateLayout();
        if (DroneDown)
        {
            if (e.Button == MouseButtons.Left && DownButtonRect.Contains(e.Location))
                ResetRun();
            return;
        }

        if (!paused && !shopOpen && e.Button == MouseButtons.Left && flareButtonRect.Contains(e.Location))
        {
            DeployFlare();
            Render();
            return;
        }

        OnMouseDownBase(sender, e);
    }

    private bool Hover(Rectangle r) => r.Contains(view.PointToClient(Cursor.Position));
    private bool Held(Rectangle r) => Hover(r) && (MouseButtons & MouseButtons.Left) != 0;

    private int GetHudHoverId(Point p)
    {
        if (DroneDown)
            return DownButtonRect.Contains(p) ? 100 : -1;
        if (paused)
            return resumeButtonRect.Contains(p) ? 101
                : restartButtonRect.Contains(p) ? 102
                : exitButtonRect.Contains(p) ? 103 : -1;

        if (flareButtonRect.Contains(p)) return 20;
        if (fireButtonRect.Contains(p)) return 21;
        if (shopButtonRect.Contains(p)) return 22;
        for (int i = 0; i < cameraButtonRects.Length; i++)
            if (cameraButtonRects[i].Contains(p)) return 30 + i;
        if (shopOpen)
            for (int i = 0; i < shopItemRects.Length; i++)
                if (shopItemRects[i].Contains(p)) return 40 + i;
        return -1;
    }

    private void DrawGameHud(Graphics g)
    {
        UpdateLayout();
        using var head = new Font("Bahnschrift", 15f, FontStyle.Bold, GraphicsUnit.Pixel);
        using var body = new Font("Bahnschrift", 12f, FontStyle.Bold, GraphicsUnit.Pixel);
        using var small = new Font("Bahnschrift", 10.5f, FontStyle.Bold, GraphicsUnit.Pixel);
        using var panel = new SolidBrush(Color.FromArgb(235, 11, 21, 30));
        using var border = new Pen(Color.FromArgb(205, 70, 137, 157), 1f);
        using (var path = GameButton.Chamfer(gameHudRect, 14))
        {
            g.FillPath(panel, path);
            g.DrawPath(border, path);
        }

        // A restrained edge highlight gives the status card a finished, machined HUD feel.
        using (var accent = new LinearGradientBrush(
            new Rectangle(gameHudRect.X + 14, gameHudRect.Y + 4, gameHudRect.Width - 28, 3),
            Color.FromArgb(30, 93, 161, 178), Color.FromArgb(235, 72, 190, 198), 0f))
        {
            g.FillRectangle(accent, gameHudRect.X + 14, gameHudRect.Y + 4, gameHudRect.Width - 28, 2);
        }

        int x = gameHudRect.X + 14;
        int y = gameHudRect.Y;
        using var muted = new SolidBrush(Color.FromArgb(255, 153, 179, 192));
        using var bright = new SolidBrush(Color.FromArgb(255, 241, 247, 248));
        using var gold = new SolidBrush(Color.FromArgb(255, 255, 216, 128));
        using var cyan = new SolidBrush(Color.FromArgb(255, 103, 219, 220));

        g.DrawString("DRONE  /  COMBAT FLIGHT", head, bright, x, y + 9);
        g.DrawString($"SCORE  {points:0000}     CLEARED  {score:000}", body, gold, x, y + 32);
        g.DrawString($"PATROLS  {soldierKills:00}   BOSSES  {bossDefeats:00}   COMBO  x{Math.Min(combo, 4)}", small, bright, x, y + 53);

        string targetStatus = bossActive
            ? $"WARDEN BOSS  /  ARMOR  {bossHealth:00}/{BossMaxHealth:00}"
            : soldierActive
                ? $"GROUND PATROL  /  ARMOR  {soldierHealth}/3"
                : "AIRSPACE CLEAR  /  NO ACTIVE TARGET";
        g.DrawString(targetStatus, small, bossActive ? gold : soldierActive ? cyan : muted, x, y + 74);

        double bossDistance = Math.Max(0, bossNextAt - droneX);
        string radar = bossActive ? "BOSS CONTACT  /  ENGAGEMENT LIVE" : $"WARDEN RADAR  /  CONTACT IN  {bossDistance:000}";
        using var radarBrush = new SolidBrush(bossActive
            ? Color.FromArgb(255, 255, 118, 92)
            : Color.FromArgb(255, 153, 179, 192));
        g.DrawString(radar, small, radarBrush, x, y + 93);

        g.DrawString($"MISSILES  {rocketAmmo:00}     FLARES  {flareAmmo:00}     SHIELDS  {shieldCharges:00}", small, bright, x, y + 113);
        g.DrawString($"HULL  {hull:000}%", body, hull > 50 ? cyan : hull > 25 ? gold : Brushes.OrangeRed, x, y + 134);

        int barX = x;
        int barY = y + 157;
        const int segmentWidth = 10;
        const int segmentGap = 2;
        using var depleted = new SolidBrush(Color.FromArgb(55, 61, 72));
        using var healthy = new SolidBrush(Color.FromArgb(255, 56, 178, 132));
        using var damaged = new SolidBrush(Color.FromArgb(255, 225, 154, 65));
        using var critical = new SolidBrush(Color.FromArgb(255, 218, 69, 65));
        for (int i = 0; i < 20; i++)
        {
            Brush segment = i * 5 >= hull ? depleted
                : hull > 50 ? healthy
                : hull > 25 ? damaged
                : critical;
            g.FillRectangle(segment, barX + i * (segmentWidth + segmentGap), barY, segmentWidth, 9);
        }

        for (int i = 0; i < cameraButtonRects.Length; i++)
        {
            GameButton.Draw(g, cameraButtonRects[i], $"{i + 1:00}", Color.FromArgb(73, 190, 205),
                icon: GameIcon.Camera, hover: Hover(cameraButtonRects[i]), pressed: Held(cameraButtonRects[i]),
                selected: i == activeCamera);
        }

        DrawActionDeck(g);

        GameButton.Draw(g, flareButtonRect, $"FLARE  {flareAmmo:00}", Color.FromArgb(245, 177, 62),
            "G", GameIcon.Flare, Hover(flareButtonRect), Held(flareButtonRect),
            enabled: flareAmmo > 0 && flareCooldown <= 0, cooldown: (float)(flareCooldown / 1.5));

        if (!shopOpen)
        {
            GameButton.Draw(g, shopButtonRect, "SUPPLY", Color.FromArgb(62, 183, 144),
                "B", GameIcon.Crate, Hover(shopButtonRect), Held(shopButtonRect));
        }

        GameButton.Draw(g, fireButtonRect, $"FIRE  {rocketAmmo:00}", Color.FromArgb(235, 88, 69),
            "F", GameIcon.Missile, Hover(fireButtonRect), Held(fireButtonRect),
            enabled: rocketAmmo > 0 && fireCooldown <= 0, cooldown: (float)(fireCooldown / 0.35));

        DrawBossStatusBar(g);

        using var center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        if (activeCamera >= 0)
        {
            g.DrawString($"LIVE CAMERA  /  {CameraNames[activeCamera].ToUpperInvariant()}   (X TO EXIT)", small, bright,
                new RectangleF(Math.Max(gameHudRect.Right + 8, view.ClientSize.Width - 350), 66,
                    Math.Max(120, view.ClientSize.Width - Math.Max(gameHudRect.Right + 8, view.ClientSize.Width - 350) - 14), 20), center);
        }

        if (noticeTimer > 0)
        {
            Rectangle banner = new(Math.Max(8, view.ClientSize.Width / 2 - 205), 145, 410, 38);
            using var bannerFill = new SolidBrush(Color.FromArgb(238, 10, 19, 27));
            using var bannerBorder = new Pen(Color.FromArgb(215, 230, 166, 80), 1.2f);
            using var bannerPath = GameButton.Chamfer(banner, 9);
            g.FillPath(bannerFill, bannerPath);
            g.DrawPath(bannerBorder, bannerPath);
            using var noticeFont = new Font("Bahnschrift", 13f, FontStyle.Bold, GraphicsUnit.Pixel);
            using var noticeBrush = new SolidBrush(Color.FromArgb(255, 255, 220, 153));
            g.DrawString(notice, noticeFont, noticeBrush, banner, center);
        }

        if (DroneDown)
        {
            using var dim = new SolidBrush(Color.FromArgb(218, 5, 10, 16));
            g.FillRectangle(dim, view.ClientRectangle);
            using var panelFill = new SolidBrush(Color.FromArgb(245, 12, 23, 33));
            using var panelEdge = new Pen(Color.FromArgb(235, 193, 83, 69), 1.5f);
            Rectangle panelRect = new(view.ClientSize.Width / 2 - 235, view.ClientSize.Height / 2 - 126, 470, 220);
            using (var panelPath = GameButton.Chamfer(panelRect, 18))
            {
                g.FillPath(panelFill, panelPath);
                g.DrawPath(panelEdge, panelPath);
            }
            using var big = new Font("Bahnschrift", 40f, FontStyle.Bold, GraphicsUnit.Pixel);
            using var subtitle = new Font("Bahnschrift", 15f, FontStyle.Bold, GraphicsUnit.Pixel);
            g.DrawString("DRONE DOWN", big, Brushes.White,
                new RectangleF(panelRect.X + 12, panelRect.Y + 30, panelRect.Width - 24, 54), center);
            g.DrawString($"Score  {points:0000}     Patrols  {soldierKills:00}     Bosses  {bossDefeats:00}", subtitle, gold,
                new RectangleF(panelRect.X + 16, panelRect.Y + 94, panelRect.Width - 32, 28), center);
            GameButton.Draw(g, DownButtonRect, "FLY AGAIN", Color.FromArgb(62, 183, 144),
                "R", GameIcon.Restart, Hover(DownButtonRect), Held(DownButtonRect));
        }
    }

    private void DrawActionDeck(Graphics g)
    {
        Rectangle deck = Rectangle.FromLTRB(
            flareButtonRect.Left - 8,
            flareButtonRect.Top - 13,
            fireButtonRect.Right + 8,
            flareButtonRect.Bottom + 7);
        using var fill = new SolidBrush(Color.FromArgb(175, 9, 17, 25));
        using var edge = new Pen(Color.FromArgb(155, 105, 139, 153), 1f);
        using var path = GameButton.Chamfer(deck, 10);
        g.FillPath(fill, path);
        g.DrawPath(edge, path);
        using var labelFont = new Font("Bahnschrift", 8.5f, FontStyle.Bold, GraphicsUnit.Pixel);
        using var labelBrush = new SolidBrush(Color.FromArgb(210, 157, 181, 192));
        g.DrawString("TACTICAL SYSTEMS", labelFont, labelBrush, deck.X + 10, deck.Y + 2);
    }

    private void DrawBossStatusBar(Graphics g)
    {
        if (!bossActive)
            return;

        int left = gameHudRect.Right + 14;
        int available = cameraButtonRects[0].Left - left - 10;
        int width = Math.Clamp(available, 220, 380);
        if (left + width > view.ClientSize.Width - 8)
            width = Math.Max(180, view.ClientSize.Width - left - 8);
        Rectangle panel = new(left, 70, width, 49);

        using var panelFill = new SolidBrush(Color.FromArgb(232, 10, 19, 27));
        using var panelEdge = new Pen(Color.FromArgb(210, 183, 73, 66), 1.1f);
        using var path = GameButton.Chamfer(panel, 9);
        g.FillPath(panelFill, path);
        g.DrawPath(panelEdge, path);

        using var label = new Font("Bahnschrift", 10f, FontStyle.Bold, GraphicsUnit.Pixel);
        using var small = new Font("Bahnschrift", 8.5f, FontStyle.Bold, GraphicsUnit.Pixel);
        using var bright = new SolidBrush(Color.FromArgb(255, 249, 232, 220));
        using var muted = new SolidBrush(Color.FromArgb(255, 193, 154, 145));
        g.DrawString("WARDEN  /  HOSTILE AIRCRAFT", label, bright, panel.X + 10, panel.Y + 6);
        g.DrawString(bossHealth <= BossMaxHealth / 2 ? "OVERDRIVE" : "ARMOR", small, muted,
            panel.Right - 72, panel.Y + 7);

        Rectangle bar = new(panel.X + 10, panel.Y + 27, panel.Width - 20, 10);
        using var barBack = new SolidBrush(Color.FromArgb(255, 47, 39, 43));
        using var barFront = new LinearGradientBrush(bar, Color.FromArgb(255, 242, 107, 72), Color.FromArgb(255, 184, 51, 55), 0f);
        g.FillRectangle(barBack, bar);
        g.FillRectangle(barFront, bar.X, bar.Y, Math.Max(0, bar.Width * bossHealth / BossMaxHealth), bar.Height);

        for (int i = 1; i < BossMaxHealth; i++)
        {
            int sx = bar.X + i * bar.Width / BossMaxHealth;
            using var tick = new Pen(Color.FromArgb(120, 14, 20, 27), 1f);
            g.DrawLine(tick, sx, bar.Y, sx, bar.Bottom);
        }
    }

    // Used by the existing shop close action; the drawn key cap matches its B shortcut.
    private void DrawGameButton(Graphics g, Rectangle rect, string text, Color color)
    {
        bool isClose = text.StartsWith("CLOSE", StringComparison.OrdinalIgnoreCase);
        string label = text.Replace("[B]", "", StringComparison.Ordinal).Trim();
        GameButton.Draw(g, rect, label, ControlPaint.Light(color), "B",
            isClose ? GameIcon.Exit : GameIcon.Crate, Hover(rect), Held(rect));
    }

    private void DrawPauseButton(Graphics g, Rectangle rect, string text, Color color, bool selected)
    {
        GameIcon icon = text.StartsWith("RESUME", StringComparison.Ordinal) ? GameIcon.Play
                      : text.StartsWith("RESTART", StringComparison.Ordinal) ? GameIcon.Restart : GameIcon.Exit;
        GameButton.Draw(g, rect, text, ControlPaint.Light(color), "", icon,
            Hover(rect), Held(rect), selected);
    }
}
