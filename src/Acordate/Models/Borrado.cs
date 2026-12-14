namespace Acordate.Models;

/// <summary>Qué clase de cosa se borró (sincronización con Drive).</summary>
public enum TipoBorrado { Recordatorio, Nota, Etiqueta, Plantilla }

/// <summary>Un borrado definitivo, para que no vuelva desde otro dispositivo.</summary>
public sealed record Borrado(TipoBorrado Tipo, Guid Id, DateTime En);

/// <summary>Estado local de la sincronización con Drive. No viaja ni entra en el backup.</summary>
public sealed record EstadoSync
{
    public IReadOnlyList<Borrado> Borrados { get; init; } = [];
    /// <summary>El usuario entró con Google para sincronizar.</summary>
    public bool Activa { get; init; }
    /// <summary>Correo de la cuenta que sincronizó por última vez en este dispositivo.</summary>
    public string? Cuenta { get; init; }
    public string? ArchivoId { get; init; }
    /// <summary>Versión del archivo de Drive que se bajó por última vez.</summary>
    public string? VersionRemota { get; init; }
    public DateTime? UltimaSync { get; init; }
    /// <summary>Después de importar un backup: la próxima ronda sube lo local sin juntar.</summary>
    public bool ReemplazarRemoto { get; init; }
    /// <summary>Los permisos de Google que se dieron en este dispositivo (no viajan).</summary>
    public IReadOnlyList<string> PermisosGoogle { get; init; } = [];
}
