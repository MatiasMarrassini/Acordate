using System.Text.Json;
using Acordate.Models;

namespace Acordate.Services.Sync;

/// <summary>
/// Junta la copia local con la de Drive (diseño de Drive, «Cómo se junta»): ítem por ítem por id, gana el cambio más
/// reciente; un borrado gana si es posterior al último cambio del ítem; los borrados de más de 90 días se olvidan.
/// No modifica lo que recibe.
/// </summary>
public static class CombinadorSync
{
    public static readonly TimeSpan VidaBorrados = TimeSpan.FromDays(90);

    public static ArchivoSync Juntar(ArchivoSync local, ArchivoSync remoto, DateTime ahora)
    {
        var borrados = local.Borrados.Concat(remoto.Borrados)
            .Where(b => b.En >= ahora - VidaBorrados)
            .GroupBy(b => b.Id)
            .ToDictionary(g => g.Key, g => g.MaxBy(b => b.En)!);

        var recordatorios = JuntarPorId(local.Recordatorios, remoto.Recordatorios, r => r.Id, r => r.ModificadoEn, borrados, JuntarGoogle);
        var notas = JuntarPorId(local.Notas, remoto.Notas, n => n.Id, n => n.ModificadoEn, borrados);

        var config = Ganador(local.Configuracion, remoto.Configuracion, c => c.ModificadoEn) with
        {
            Etiquetas = JuntarPorId(local.Configuracion.Etiquetas, remoto.Configuracion.Etiquetas, e => e.Id, e => e.ModificadoEn, borrados),
            Plantillas = JuntarPorId(local.Configuracion.Plantillas, remoto.Configuracion.Plantillas, p => p.Id, p => p.ModificadoEn, borrados),
        };

        return new ArchivoSync(ArchivoSync.VersionActual, recordatorios, notas, config, [.. borrados.Values.OrderBy(b => b.En)]);
    }

    /// <summary>Los eventos de Google de los recordatorios que estaban en <paramref name="antes"/> y se borraron en <paramref name="despues"/>.</summary>
    public static IReadOnlyList<string> EventosGoogleDeBorrados(ArchivoSync antes, ArchivoSync despues)
    {
        var borrados = despues.Borrados.Where(b => b.Tipo == TipoBorrado.Recordatorio).Select(b => b.Id).ToHashSet();
        var quedan = despues.Recordatorios.Select(r => r.Id).ToHashSet();
        return antes.Recordatorios
            .Where(r => r.GoogleEventId is not null && borrados.Contains(r.Id) && !quedan.Contains(r.Id))
            .Select(r => r.GoogleEventId!)
            .ToList();
    }

    // Juntar por id: cada ítem sale del lado con la marca más nueva; un borrado posterior lo saca (y queda anotado),
    // y un ítem cambiado después del borrado vuelve (y el borrado se olvida).
    private static List<T> JuntarPorId<T>(IEnumerable<T> local, IEnumerable<T> remoto, Func<T, Guid> id, Func<T, DateTime> marca,
        Dictionary<Guid, Borrado> borrados, Func<T, T, T>? ajustar = null)
    {
        var resultado = new List<T>();
        var remotos = remoto.ToDictionary(id);
        var ids = local.Select(id).Concat(remotos.Keys).Distinct();
        var locales = local.ToDictionary(id);
        foreach (var i in ids)
        {
            locales.TryGetValue(i, out var l);
            remotos.TryGetValue(i, out var r);
            var item = l is null ? Copia(r!) : r is null ? Copia(l) : Copia(Ganador(l, r, marca));
            if (l is not null && r is not null && ajustar is not null) item = ajustar(item, Perdedor(l, r, marca));

            if (borrados.TryGetValue(i, out var b))
            {
                if (b.En >= marca(item)) continue;
                borrados.Remove(i);
            }
            resultado.Add(item);
        }
        return resultado;
    }

    // Lo que escribe la sincronización con Calendar no es un cambio: esos campos salen del lado que sincronizó último.
    private static Recordatorio JuntarGoogle(Recordatorio ganador, Recordatorio otro)
    {
        if ((otro.UltimaSync ?? DateTime.MinValue) > (ganador.UltimaSync ?? DateTime.MinValue))
        {
            ganador.GoogleEventId = otro.GoogleEventId ?? ganador.GoogleEventId;
            ganador.GoogleEtag = otro.GoogleEtag;
            ganador.UltimaSync = otro.UltimaSync;
        }
        ganador.GoogleEventId ??= otro.GoogleEventId;
        return ganador;
    }

    // Un empate se resuelve por el contenido, así da lo mismo en los dos dispositivos.
    private static T Ganador<T>(T a, T b, Func<T, DateTime> marca)
    {
        var c = marca(a).CompareTo(marca(b));
        if (c != 0) return c > 0 ? a : b;
        return string.CompareOrdinal(JsonSerializer.Serialize(a), JsonSerializer.Serialize(b)) >= 0 ? a : b;
    }

    private static T Perdedor<T>(T a, T b, Func<T, DateTime> marca) => ReferenceEquals(Ganador(a, b, marca), a) ? b : a;

    private static T Copia<T>(T valor) => JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(valor))!;
}
