namespace Cheddar.Windows.UI;

/// <summary>Pequeñas utilidades para armar ventanas por código, con escalado DPI correcto.</summary>
internal static class FormKit
{
    public static void Setup(Form form, string title, int width)
    {
        form.Text = title;
        form.Font = new Font("Segoe UI", 9.5f);
        form.AutoScaleMode = AutoScaleMode.Dpi;
        form.AutoSize = true;
        form.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        form.FormBorderStyle = FormBorderStyle.FixedDialog;
        form.MaximizeBox = false;
        form.MinimizeBox = true;
        form.StartPosition = FormStartPosition.CenterScreen;
        form.ShowInTaskbar = true;
        form.MinimumSize = new Size(width, 0);
        form.Padding = new Padding(16);
        try
        {
            using var stream = typeof(FormKit).Assembly.GetManifestResourceStream("Cheddar.ico");
            if (stream is not null) form.Icon = new Icon(stream);
        }
        catch
        {
            // Sin ícono embebido: se usa el predeterminado.
        }
    }

    public static TableLayoutPanel Column(int width) => new()
    {
        ColumnCount = 1,
        AutoSize = true,
        AutoSizeMode = AutoSizeMode.GrowAndShrink,
        Dock = DockStyle.Fill,
        MaximumSize = new Size(width, 0),
        MinimumSize = new Size(width, 0),
    };

    public static Label Title(string text) => new()
    {
        Text = text,
        AutoSize = true,
        Font = new Font("Segoe UI Semibold", 14f),
        Margin = new Padding(0, 0, 0, 4),
    };

    public static Label Text(string text, int width, bool muted = false) => new()
    {
        Text = text,
        AutoSize = true,
        MaximumSize = new Size(width, 0),
        ForeColor = muted ? SystemColors.GrayText : SystemColors.ControlText,
        Margin = new Padding(0, 2, 0, 8),
    };

    public static Label Section(string text) => new()
    {
        Text = text,
        AutoSize = true,
        Font = new Font("Segoe UI Semibold", 10.5f),
        Margin = new Padding(0, 12, 0, 4),
    };

    public static FlowLayoutPanel Row(params Control[] controls)
    {
        var row = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Margin = new Padding(0, 2, 0, 2),
        };
        row.Controls.AddRange(controls);
        return row;
    }

    public static Label Inline(string text) => new()
    {
        Text = text,
        AutoSize = true,
        Anchor = AnchorStyles.Left,
        Margin = new Padding(0, 6, 8, 0),
    };

    public static Button Button(string text, EventHandler onClick)
    {
        var button = new Button { Text = text, AutoSize = true, Padding = new Padding(8, 2, 8, 2), Margin = new Padding(0, 4, 8, 0) };
        button.Click += onClick;
        return button;
    }
}
