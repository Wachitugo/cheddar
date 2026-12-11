using Cheddar.Core.Updates;

namespace Cheddar.Windows.UI;

/// <summary>Ventana "Actualización disponible" con las novedades del release.</summary>
internal sealed class UpdateForm : Form
{
    public enum UpdateChoice { Later, Download, Skip }

    private const int W = 480;
    public UpdateChoice Choice { get; private set; } = UpdateChoice.Later;

    public UpdateForm(ReleaseInfo release)
    {
        FormKit.Setup(this, "Actualización disponible — Cheddar", W + 40);
        MinimizeBox = false;
        var column = FormKit.Column(W);
        column.Controls.Add(FormKit.Title($"🎉 Cheddar v{release.Version} está disponible"));
        column.Controls.Add(FormKit.Text($"Tienes la v{UpdateChecker.CurrentVersion}. Novedades:", W, muted: true));

        var notes = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            Width = W,
            Height = 220,
            Text = string.IsNullOrWhiteSpace(release.Notes) ? "(Este release no incluye notas.)" : release.Notes.Replace("\r\n", "\n").Replace("\n", "\r\n"),
            BackColor = SystemColors.Window,
            Margin = new Padding(0, 4, 0, 8),
        };
        column.Controls.Add(notes);

        if (release.DownloadUrl is null)
            column.Controls.Add(FormKit.Text("Este release aún no trae el zip de Windows: se abrirá la página del release.", W, muted: true));

        var download = FormKit.Button(release.DownloadUrl is null ? "Abrir página del release" : "Descargar", (_, _) =>
        {
            Choice = UpdateChoice.Download;
            TrayApp.Open(release.DownloadUrl ?? release.HtmlUrl);
            Close();
        });
        column.Controls.Add(FormKit.Row(
            download,
            FormKit.Button("Más tarde", (_, _) => { Choice = UpdateChoice.Later; Close(); }),
            FormKit.Button("Omitir esta versión", (_, _) => { Choice = UpdateChoice.Skip; Close(); })));
        AcceptButton = download;
        Controls.Add(column);
    }
}
