namespace Acordate.Services.Sync;

/// <summary>Una respuesta de Drive que no fue 2xx. <see cref="Status"/> null = sin red; 401/403 = permiso; 412 = la versión cambió.</summary>
public sealed class ErrorDrive(int? status, string mensaje) : Exception(mensaje)
{
    public int? Status { get; } = status;
}

/// <summary>El archivo <c>acordate.json</c> en la carpeta privada de la app en Drive (<c>appDataFolder</c>).</summary>
/// <summary>La cuenta de Google con la que se entró: correo y nombre (puede faltar).</summary>
public sealed record CuentaDrive(string Correo, string? Nombre);

public interface IClienteDrive
{
    /// <summary>Hay Client ID configurado.</summary>
    bool Configurado { get; }
    /// <summary>Con <paramref name="interactivo"/> = false no abre ventanas. Devuelve si quedó un token válido.</summary>
    Task<bool> PedirTokenAsync(bool interactivo);
    Task RevocarAsync();
    /// <summary>La cuenta de Google: correo y nombre.</summary>
    Task<CuentaDrive> CuentaAsync();
    /// <summary>El archivo y su versión; sin archivo, todo null.</summary>
    Task<(string? Id, string? Json, string? Version)> BajarAsync();
    /// <summary>
    /// Crea el archivo (sin <paramref name="id"/>) o lo reemplaza. Si la versión actual no es <paramref name="versionEsperada"/>,
    /// otro dispositivo lo cambió: lanza <see cref="ErrorDrive"/> 412 sin tocar nada. Devuelve la versión nueva.
    /// </summary>
    Task<string> SubirAsync(string? id, string json, string? versionEsperada);
    Task BorrarArchivoAsync(string id);
}
