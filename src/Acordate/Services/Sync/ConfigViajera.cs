using Acordate.Models;

namespace Acordate.Services.Sync;

/// <summary>La parte de la configuración que viaja a Drive: lo que describe a la persona, no a este dispositivo.</summary>
public static class ConfigViajera
{
    /// <summary>La configuración con los campos de este dispositivo en su valor por defecto.</summary>
    public static Configuracion Extraer(Configuracion c) => c with
    {
        GoogleConectado = false,
        SyncTokenAcordate = null,
        MigradoInicioUnico = false,
        BienvenidaCompletada = false,
        EventosGoogleABorrar = [],
    };

    /// <summary>Lo que viaja sale de <paramref name="viajera"/>; lo de este dispositivo se conserva de <paramref name="local"/>.</summary>
    public static Configuracion Aplicar(Configuracion local, Configuracion viajera) => viajera with
    {
        GoogleConectado = local.GoogleConectado,
        SyncTokenAcordate = local.SyncTokenAcordate,
        MigradoInicioUnico = local.MigradoInicioUnico,
        BienvenidaCompletada = local.BienvenidaCompletada,
        EventosGoogleABorrar = local.EventosGoogleABorrar,
    };

    /// <summary>Cambió algo de lo que viaja (sin contar la marca de cambio).</summary>
    public static bool Cambio(Configuracion antes, Configuracion despues) =>
        Extraer(antes) with { ModificadoEn = default } != Extraer(despues) with { ModificadoEn = default };
}
