using System.Drawing.Drawing2D;

namespace ZunderWerkbank;

/// <summary>Schwebender „← Zunder“-Knopf über fremden Programmen. Antippen = zurück, ziehen = verschieben.</summary>
class FloatButton : Form
{
    public event Action? Tapped;
    Point downAt, formAt;
    bool pressed, moved;

    public FloatButton()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        BackColor = Color.FromArgb(255, 106, 26);
        Size = new Size(200, 68);
        var lbl = new Label
        {
            Text = "← Zunder",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 17, FontStyle.Bold),
            Cursor = Cursors.Hand,
        };
        lbl.MouseDown += (_, e) => { pressed = true; moved = false; downAt = Cursor.Position; formAt = Location; };
        lbl.MouseMove += (_, e) =>
        {
            if (!pressed) return;
            var d = new Size(Cursor.Position.X - downAt.X, Cursor.Position.Y - downAt.Y);
            if (Math.Abs(d.Width) + Math.Abs(d.Height) > 12) moved = true;
            if (moved) Location = formAt + d;
        };
        lbl.MouseUp += (_, e) => { pressed = false; if (!moved) Tapped?.Invoke(); };
        Controls.Add(lbl);
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        using var path = new GraphicsPath();
        const int r = 22;
        path.AddArc(0, 0, r * 2, r * 2, 180, 90);
        path.AddArc(Width - r * 2, 0, r * 2, r * 2, 270, 90);
        path.AddArc(Width - r * 2, Height - r * 2, r * 2, r * 2, 0, 90);
        path.AddArc(0, Height - r * 2, r * 2, r * 2, 90, 90);
        path.CloseFigure();
        Region = new Region(path);
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x08000000 /* NOACTIVATE */ | 0x00000080 /* TOOLWINDOW */ | 0x00000008 /* TOPMOST */;
            return cp;
        }
    }

    public void Place(string corner)
    {
        var s = Screen.PrimaryScreen!.Bounds;
        const int m = 24;
        var right = corner.Contains("rechts");
        var top = corner.Contains("oben");
        Location = new Point(right ? s.Right - Width - m : s.Left + m, top ? s.Top + m : s.Bottom - Height - m);
    }
}
