namespace Acordate.Models;

/// <summary>Formato del archivo de backup (exportar/importar JSON).</summary>
public sealed record Backup(
    int Version,
    DateTime ExportadoEn,
    List<Recordatorio>? Recordatorios,
    List<Nota>? Notas,
    Configuracion? Configuracion)
{
    public const int VersionActual = 1;
}

public sealed record ResultadoImportacion(bool Exito, string? Error, int Recordatorios, int Notas);
