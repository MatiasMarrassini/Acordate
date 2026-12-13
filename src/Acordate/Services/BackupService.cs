using System.Text.Json;
using Acordate.Models;
using Acordate.Storage;

namespace Acordate.Services;

/// <summary>
/// Exporta e importa todos los datos. Un archivo inválido se rechaza antes de escribir nada.
/// La escritura se hace store por store: un fallo de IndexedDB a mitad de camino podría dejar una importación parcial.
/// </summary>
public sealed class BackupService(
    IRepositorio<Recordatorio> recordatorios,
    IRepositorio<Nota> notas,
    ConfiguracionService cfg,
    TimeProvider tiempo,
    IAlmacenSync? sync = null)
{
    private const string ErrorInvalido = "El archivo no es un backup válido de Acordate.";
    private const string ErrorVersion = "Este backup es de una versión más nueva de Acordate.";

    private static readonly JsonSerializerOptions Opciones = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public async Task<string> ExportarAsync()
    {
        var backup = new Backup(
            Backup.VersionActual,
            tiempo.GetLocalNow().DateTime,
            [.. await recordatorios.ObtenerTodosAsync()],
            [.. await notas.ObtenerTodosAsync()],
            cfg.Actual);
        return JsonSerializer.Serialize(backup, Opciones);
    }

    /// <summary>Valida y normaliza un backup sin escribir nada.</summary>
    public (Backup? Backup, string? Error) Preparar(string json)
    {
        Backup? backup;
        try
        {
            backup = JsonSerializer.Deserialize<Backup>(json, Opciones);
        }
        catch (JsonException)
        {
            return (null, ErrorInvalido);
        }

        if (backup is null || backup.Version < 1) return (null, ErrorInvalido);
        if (backup.Version > Backup.VersionActual) return (null, ErrorVersion);

        // Normalizar: colecciones nulas a vacías, ids faltantes o repetidos a ids nuevos (nada se pisa).
        var ids = new HashSet<Guid>();
        var nuevosRecordatorios = (backup.Recordatorios ?? []).Where(r => r is not null).ToList();
        foreach (var r in nuevosRecordatorios)
        {
            if (!ids.Add(r.Id) || r.Id == Guid.Empty) { r.Id = Guid.NewGuid(); ids.Add(r.Id); }
            r.Historial ??= [];
            r.Etiquetas ??= [];
            r.DiasCompletados ??= [];
            // Checklist editada a mano: sin nulos, con texto y sin ids repetidos (romperían el @key).
            var idsItems = new HashSet<Guid>();
            r.Checklist = (r.Checklist ?? []).Where(i => i is not null).ToList();
            foreach (var i in r.Checklist)
            {
                i.Texto ??= "";
                if (!idsItems.Add(i.Id) || i.Id == Guid.Empty) { i.Id = Guid.NewGuid(); idsItems.Add(i.Id); }
            }
            r.Titulo ??= "";
            // Los datos de Google de un backup pueden estar viejos: se olvidan y la próxima sincronización los vuelve a enlazar.
            r.GoogleEventId = null;
            r.GoogleEtag = null;
            r.UltimaSync = null;
        }

        ids.Clear();
        var nuevasNotas = (backup.Notas ?? []).Where(n => n is not null).ToList();
        foreach (var n in nuevasNotas)
        {
            if (!ids.Add(n.Id) || n.Id == Guid.Empty) { n.Id = Guid.NewGuid(); ids.Add(n.Id); }
            n.Titulo ??= "";
            n.Cuerpo ??= "";
            n.Etiquetas ??= [];
        }

        return (backup with
        {
            Recordatorios = nuevosRecordatorios,
            Notas = nuevasNotas,
            Configuracion = (backup.Configuracion ?? new Configuracion()) with { CalendarioAcordateId = null, SyncTokenAcordate = null, EventosGoogleABorrar = [], Etiquetas = (backup.Configuracion?.Etiquetas ?? []).Where(e => e is not null && !string.IsNullOrWhiteSpace(e.Nombre)).ToList() },
        }, null);
    }

    /// <summary>Escribe un backup ya preparado con <see cref="Preparar"/>.</summary>
    public async Task<ResultadoImportacion> AplicarAsync(Backup backup)
    {
        await recordatorios.ReemplazarTodosAsync(backup.Recordatorios ?? []);
        await notas.ReemplazarTodosAsync(backup.Notas ?? []);
        await cfg.ReemplazarAsync(backup.Configuracion ?? new Configuracion());
        // Con la sincronización activa, lo importado reemplaza también la copia de Drive (sin juntar).
        if (sync is not null && await sync.LeerAsync() is { Activa: true } e) await sync.GuardarAsync(e with { ReemplazarRemoto = true });

        var cantRecordatorios = (await recordatorios.ObtenerTodosAsync()).Count;
        var cantNotas = (await notas.ObtenerTodosAsync()).Count;
        return new ResultadoImportacion(true, null, cantRecordatorios, cantNotas);
    }

    public async Task<ResultadoImportacion> ImportarAsync(string json)
    {
        var (backup, error) = Preparar(json);
        return backup is null ? new ResultadoImportacion(false, error, 0, 0) : await AplicarAsync(backup);
    }
}
