using Acordate.Models;

namespace Acordate.Services.Google;

public enum ResultadoRemoto { Ignorado, Actualizado, Archivado, DejoDeEnviarse }

/// <summary>Aplica a un recordatorio un cambio hecho en Google sobre su evento (diseño §11.2: gana el más reciente). Puro.</summary>
public static class ConciliadorGoogle
{
    public static ResultadoRemoto Aplicar(Recordatorio r, EventoRemoto e, DateTime ahora)
    {
        // Ocurrencias sueltas de una serie: manda Acordate.
        if (e.EsOcurrencia) return ResultadoRemoto.Ignorado;
        // El eco de lo que mandó Acordate.
        if (e.Etag == r.GoogleEtag) return ResultadoRemoto.Ignorado;

        if (e.Cancelado)
        {
            r.GoogleEventId = null;
            r.GoogleEtag = null;
            if (e.EsSerie || r.Tipo == TipoRecordatorio.Rutina)
            {
                // Se borró la serie entera: deja de mandarse, pero el recordatorio sigue.
                r.EnviarAGoogle = false;
                return Hecho(r, ahora, ResultadoRemoto.DejoDeEnviarse);
            }
            r.Archivado = true;
            return Hecho(r, ahora, ResultadoRemoto.Archivado);
        }

        if (e.EsSerie)
        {
            r.GoogleEtag = e.Etag;
            return ResultadoRemoto.Ignorado;
        }

        // Solo hay conflicto si también cambió de este lado (algo sin mandar); ahí gana el más reciente.
        // Sin cambios locales, gana Google aunque los relojes no coincidan.
        var cambioLocal = r.UltimaSync is not { } u || r.ActualizadoEn > u;
        if (cambioLocal && e.Actualizado <= r.ActualizadoEn) return ResultadoRemoto.Ignorado;

        r.Titulo = MapeoRecordatorio.SinPrefijo(e.Titulo);
        r.Fecha = e.Fecha;
        r.Hora = e.Hora;
        r.HoraFin = e.Hora is null ? null : e.HoraFin;
        r.FechaFin = e.Hora is null ? e.FechaFin : null;
        r.GoogleEtag = e.Etag;
        return Hecho(r, ahora, ResultadoRemoto.Actualizado);
    }

    private static ResultadoRemoto Hecho(Recordatorio r, DateTime ahora, ResultadoRemoto resultado)
    {
        r.ActualizadoEn = ahora;
        r.UltimaSync = ahora;
        return resultado;
    }
}
