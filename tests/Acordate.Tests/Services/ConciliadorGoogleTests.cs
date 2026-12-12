using Acordate.Models;
using Acordate.Services.Google;

namespace Acordate.Tests.Services;

public class ConciliadorGoogleTests
{
    private static readonly DateTime Ahora = new(2026, 12, 9, 12, 0, 0);

    private static Recordatorio Local(TipoRecordatorio tipo = TipoRecordatorio.Importante)
    {
        var r = RecordatorioFactory.Crear(tipo, "Banco", new DateTime(2026, 12, 1));
        r.Fecha = new DateOnly(2026, 12, 10);
        r.Hora = new TimeOnly(10, 0);
        r.ActualizadoEn = new DateTime(2026, 12, 9, 10, 0, 0);
        r.UltimaSync = r.ActualizadoEn;
        r.GoogleEventId = "ev1";
        r.GoogleEtag = "e1";
        r.EnviarAGoogle = true;
        return r;
    }

    private static EventoRemoto Remoto(string titulo = "Banco 2", int hora = 11, string etag = "e2", bool cancelado = false,
        bool serie = false, bool ocurrencia = false, DateOnly? fecha = null, TimeOnly? horaEvento = null, bool todoElDia = false) =>
        new("ev1", etag, cancelado, titulo, fecha ?? new DateOnly(2026, 12, 12), todoElDia ? null : horaEvento ?? new TimeOnly(9, 0),
            serie, ocurrencia, new DateTime(2026, 12, 9, hora, 0, 0), null);

    [Fact]
    public void Remoto_MasNuevo_CambiaTituloFechaYHora()
    {
        var r = Local();
        Assert.Equal(ResultadoRemoto.Actualizado, ConciliadorGoogle.Aplicar(r, Remoto(), Ahora));
        Assert.Equal(("Banco 2", (DateOnly?)new DateOnly(2026, 12, 12), (TimeOnly?)new TimeOnly(9, 0), "e2"), (r.Titulo, r.Fecha, r.Hora, r.GoogleEtag));
    }

    [Fact]
    public void Remoto_MasViejo_GanaLoLocal()
    {
        var r = Local();
        r.UltimaSync = r.ActualizadoEn.AddMinutes(-30);   // hay un cambio local sin mandar
        Assert.Equal(ResultadoRemoto.Ignorado, ConciliadorGoogle.Aplicar(r, Remoto(hora: 9), Ahora));
        Assert.Equal("Banco", r.Titulo);
    }

    [Fact]
    public void Remoto_PasaATodoElDia_SinHora()
    {
        var r = Local();
        ConciliadorGoogle.Aplicar(r, Remoto(todoElDia: true), Ahora);
        Assert.Null(r.Hora);
    }

    [Fact]
    public void Remoto_TituloConTilde_SeGuardaSinTilde()
    {
        var r = Local();
        ConciliadorGoogle.Aplicar(r, Remoto(titulo: "✓ Banco"), Ahora);
        Assert.Equal("Banco", r.Titulo);
    }

    [Fact]
    public void Remoto_MismoEtag_Ignorado()
    {
        var r = Local();
        Assert.Equal(ResultadoRemoto.Ignorado, ConciliadorGoogle.Aplicar(r, Remoto(etag: "e1"), Ahora));
        Assert.Equal("Banco", r.Titulo);
    }

    [Fact]
    public void Remoto_Borrado_ArchivaYNoBorra()
    {
        var r = Local();
        Assert.Equal(ResultadoRemoto.Archivado, ConciliadorGoogle.Aplicar(r, Remoto(cancelado: true), Ahora));
        Assert.True(r.Archivado);
        Assert.Null(r.GoogleEventId);
        Assert.True(r.EnviarAGoogle);
    }

    [Fact]
    public void Remoto_SerieBorrada_DejaDeEnviarse()
    {
        var r = Local(TipoRecordatorio.Rutina);
        Assert.Equal(ResultadoRemoto.DejoDeEnviarse, ConciliadorGoogle.Aplicar(r, Remoto(cancelado: true, serie: true), Ahora));
        Assert.False(r.EnviarAGoogle);
        Assert.False(r.Archivado);
        Assert.Null(r.GoogleEventId);
    }

    [Fact]
    public void Remoto_OcurrenciaSuelta_Ignorada()
    {
        var r = Local(TipoRecordatorio.Rutina);
        Assert.Equal(ResultadoRemoto.Ignorado, ConciliadorGoogle.Aplicar(r, Remoto(ocurrencia: true, cancelado: true), Ahora));
        Assert.Equal(("Banco", "ev1", true), (r.Titulo, r.GoogleEventId, r.EnviarAGoogle));
    }

    [Fact]
    public void Remoto_SerieEditada_GanaAcordate()
    {
        var r = Local(TipoRecordatorio.Rutina);
        Assert.Equal(ResultadoRemoto.Ignorado, ConciliadorGoogle.Aplicar(r, Remoto(serie: true), Ahora));
        Assert.Equal("Banco", r.Titulo);
    }

    [Fact]
    public void Aplicado_QuedaSinPendientes()
    {
        var r = Local();
        ConciliadorGoogle.Aplicar(r, Remoto(), Ahora);
        Assert.Equal((Ahora, (DateTime?)Ahora), (r.ActualizadoEn, r.UltimaSync));
    }

    [Fact]
    public void Remoto_SinCambiosLocales_GanaGoogleAunqueSuHoraSeaAnterior()
    {
        // El reloj de la PC adelanta: el "updated" de Google queda antes que el ActualizadoEn local.
        var r = Local();
        Assert.Equal(ResultadoRemoto.Actualizado, ConciliadorGoogle.Aplicar(r, Remoto(hora: 9), Ahora));
        Assert.Equal("Banco 2", r.Titulo);
    }

    [Fact]
    public void Conciliar_CambioDeGoogle_ActualizaHoraFin()
    {
        var r = Local();
        r.HoraFin = new TimeOnly(10, 30);

        ConciliadorGoogle.Aplicar(r, Remoto() with { HoraFin = new TimeOnly(11, 0) }, Ahora);

        Assert.Equal((TimeOnly?)new TimeOnly(11, 0), r.HoraFin);
    }
}
