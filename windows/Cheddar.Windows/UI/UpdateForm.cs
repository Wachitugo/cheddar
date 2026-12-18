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
        FormKit.Setup(this, L.T("Update available — Cheddar"), W + 40);
        MinimizeBox = false;
        var column = FormKit.Column(W);
        column.Controls.Add(FormKit.Title(L.T("🎉 Cheddar v{0} is available", release.Version)));
        column.Controls.Add(FormKit.Text(L.T("You have v{0}. What's new:", UpdateChecker.CurrentVersion), W, muted: true));

        var notes = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            Width = W,
            Height = 220,
            Text = string.IsNullOrWhiteSpace(release.Notes) ? L.T("(This release has no notes.)") : release.Notes.Replace("\r\n", "\n").Replace("\n", "\r\n"),
            BackColor = Theme.Current().Input,
            ForeColor = Theme.Current().Text,
            BorderStyle = BorderStyle.FixedSingle,
            Margin = new Padding(0, 4, 0, 8),
        };
        column.Controls.Add(notes);

        if (release.DownloadUrl is null)
            column.Controls.Add(FormKit.Text(L.T("This release doesn't include the Windows zip yet: the release page will open."), W, muted: true));

        var download = FormKit.Button(release.DownloadUrl is null ? L.T("Open release page") : L.T("Download"), (_, _) =>
        {
            Choice = UpdateChoice.Download;
            TrayApp.Open(release.DownloadUrl ?? release.HtmlUrl);
            Close();
        }, primary: true);
        column.Controls.Add(FormKit.Row(
            download,
            FormKit.Button(L.T("Later"), (_, _) => { Choice = UpdateChoice.Later; Close(); }),
            FormKit.Button(L.T("Skip this version"), (_, _) => { Choice = UpdateChoice.Skip; Close(); })));
        AcceptButton = download;
        Controls.Add(column);
    }
}
