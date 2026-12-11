namespace Cheddar.Windows;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        if (args.Length > 0)
        {
            MessageBox.Show(
                "Cheddar.exe es la app de la bandeja del sistema.\n\n" +
                "Para el modo terminal usa cheddar-cli.exe (viene en el mismo zip):\n\n" +
                "  cheddar-cli.exe --print\n  cheddar-cli.exe --list\n  cheddar-cli.exe --measure-dpi 10",
                "Cheddar", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var mutex = new Mutex(true, @"Local\io.github.wachitugo.cheddar", out var first);
        if (!first)
        {
            MessageBox.Show("Cheddar ya está abierto: búscalo en la bandeja del sistema, junto al reloj (puede estar en la flecha ^).",
                "Cheddar", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        ApplicationConfiguration.Initialize();
        Application.Run(new TrayApp());
    }
}
