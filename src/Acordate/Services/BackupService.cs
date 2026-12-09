using System.Text.Json;
using Acordate.Models;
using Acordate.Storage;

namespace Acordate.Services;

/// <summary>Exporta e importa todos los datos. Una importación que falla no toca nada.</summary>
public sealed class BackupService(
    IRepositorio<Recordatorio> recordatorios,
    IRepositorio<Nota> notas,
    ConfiguracionService cfg,
    TimeProvider tiempo)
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

    public async Task<ResultadoImportacion> ImportarAsync(string json)
    {
        // 1. Validar todo antes de escribir.
        Backup? backup;
        try
        {
            backup = JsonSerializer.Deserialize<Backup>(json, Opciones);
        }
        catch (JsonException)
        {
            return Fallo(ErrorInvalido);
        }

        if (backup is null || backup.Version < 1) return Fallo(ErrorInvalido);
        if (backup.Version > Backup.VersionActual) return Fallo(ErrorVersion);

        // 2. Normalizar: colecciones nulas a vacías, configuración ausente a valores por defecto.
        var nuevosRecordatorios = (backup.Recordatorios ?? []).Where(r => r is not null).ToList();
        foreach (var r in nuevosRecordatorios)
        {
            r.Historial ??= [];
            r.DiasCompletados ??= [];
            r.Titulo ??= "";
        }
        var nuevasNotas = (backup.Notas ?? []).Where(n => n is not null).ToList();
        foreach (var n in nuevasNotas)
        {
            n.Titulo ??= "";
            n.Cuerpo ??= "";
        }

        // 3. Recién ahora escribir.
        await recordatorios.ReemplazarTodosAsync(nuevosRecordatorios);
        await notas.ReemplazarTodosAsync(nuevasNotas);
        await cfg.ReemplazarAsync(backup.Configuracion ?? new Configuracion());

        return new ResultadoImportacion(true, null, nuevosRecordatorios.Count, nuevasNotas.Count);
    }

    private static ResultadoImportacion Fallo(string error) => new(false, error, 0, 0);
}
