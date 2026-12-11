namespace Cheddar.Windows;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        // Con argumentos (--print, --list, --measure-dpi…) funciona como herramienta de terminal.
        if (args.Length > 0) return CommandLine.Run(args);

        using var mutex = new Mutex(true, @"Local\io.github.wachitugo.cheddar", out var first);
        if (!first)
        {
            MessageBox.Show("Cheddar ya está abierto: búscalo en la bandeja del sistema, junto al reloj (puede estar en la flecha ^).",
                "Cheddar", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return 0;
        }

        ApplicationConfiguration.Initialize();
        Application.Run(new TrayApp());
        return 0;
    }
}
