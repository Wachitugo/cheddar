namespace Cheddar.Core.Drivers;

/// <summary>
/// Un driver sabe reconocer una colección HID de una marca y consultar su batería.
/// Port directo de <c>Sources/Cheddar/Drivers</c> (macOS): mismos VID/PID, colecciones, bytes y parsers.
/// </summary>
/// <remarks>Regla del proyecto: los drivers son <b>solo lectura</b>. Envían consultas de estado, nunca comandos de configuración.</remarks>
public interface IBatteryDriver
{
    string Id { get; }
    string DisplayName { get; }
    string Brand { get; }
    DriverStatus Status { get; }

    /// <summary><c>true</c> si esta colección es la que el driver usa para leer la batería.</summary>
    bool Matches(HidDeviceInfo info);

    /// <summary>Consulta la batería. Bloquea (hasta unos segundos): llamar fuera del hilo de la interfaz.</summary>
    BatteryReading? Read(HidDeviceInfo info);

    /// <summary>Nombre de modelo conocido (p. ej. por el PID), si lo hay.</summary>
    string? ModelName(HidDeviceInfo info) => null;
}

/// <summary>Lista de drivers en orden de prioridad (el primero que coincide gana).</summary>
public static class DriverRegistry
{
    public static readonly IReadOnlyList<IBatteryDriver> All = new IBatteryDriver[]
    {
        new AjazzSonix8KDriver(),
        new AjazzCompxDriver(),
        new AjazzXctechDriver(),
        new AttackSharkDriver(),
        new LogitechHidppDriver(),
        new RazerDriver(),
        new SteelSeriesDriver(),
        new HyperXDriver(),
        SinowealthDriver.Glorious,
        SinowealthDriver.LamzuMayaX,
        new NinjutsoDriver(),
        new DarmosharkDriver(),
    }.Concat(CompxDriver.All).Append(new BluetoothBatteryDriver()).ToList();

    public static IBatteryDriver? DriverFor(HidDeviceInfo info, bool includeExperimental) =>
        All.FirstOrDefault(d => (includeExperimental || d.Status == DriverStatus.Verified) && d.Matches(info));
}

internal static class Wait
{
    public static void Ms(int milliseconds) => Thread.Sleep(milliseconds);
}
