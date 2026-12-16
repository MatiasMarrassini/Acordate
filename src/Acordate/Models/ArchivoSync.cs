namespace Acordate.Models;

/// <summary>
/// El archivo <c>acordate.json</c> de Drive: todo lo que viaja entre dispositivos, más los borrados.
/// <see cref="Configuracion"/> lleva solo la parte que viaja (ver <c>ConfigViajera</c>).
/// </summary>
public sealed record ArchivoSync(int Version, List<Recordatorio> Recordatorios, List<Nota> Notas, Configuracion Configuracion, List<Borrado> Borrados)
{
    // 2: las rutinas guardan sus reglas anteriores (Constancia). Una app vieja las borraría al volver a subir el archivo.
    public const int VersionActual = 2;
}
