using Acordate.Models;
using Acordate.Services;

namespace Acordate.Tests.Services;

public class CalculadorAvisosTests
{
    private static readonly Configuracion Cfg = new();
    private static readonly DateOnly Hoy = new(2026, 12, 9);
    private static DateTime T(int dia, int h, int m) => new(2026, 12, dia, h, m, 0);

    private static Recordatorio Importante(DateOnly fecha, TimeOnly? hora, AvisoAnticipado aviso = AvisoAnticipado.EnElMomento)
    {
        var r = RecordatorioFactory.Crear(TipoRecordatorio.Importante, "Comida perro", T(1, 8, 0));
        r.Fecha = fecha;
        r.Hora = hora;
        r.AvisoAnticipado = aviso;
        return r;
    }

    private static IReadOnlyList<Aviso> Calcular(DateTime desde, DateTime hasta, params Recordatorio[] rs) =>
        CalculadorAvisos.Calcular(rs, desde, hasta, Cfg, new HashSet<string>());

    [Fact]
    public void ImportanteConHora_AvisaEnSuMomento()
    {
        var r = Importante(Hoy, new TimeOnly(10, 30));

        var aviso = Assert.Single(Calcular(T(9, 10, 29), T(9, 10, 30), r));

        Assert.Equal(T(9, 10, 30), aviso.Momento);
        Assert.Equal($"{r.Id}:2026-12-09", aviso.Clave);
        Assert.Equal("Comida perro", aviso.Titulo);
        Assert.Equal("Hoy · 10:30", aviso.Detalle);
    }

    [Fact]
    public void FueraDeLaVentana_NoAvisa() =>
        Assert.Empty(Calcular(T(9, 10, 30), T(9, 10, 31), Importante(Hoy, new TimeOnly(10, 30))));

    [Fact]
    public void TodoElDia_AvisaALaHoraConfigurada()
    {
        var aviso = Assert.Single(Calcular(T(9, 8, 0), T(9, 10, 0), Importante(Hoy, null)));

        Assert.Equal(T(9, 9, 0), aviso.Momento);
        Assert.Equal("Hoy · todo el día", aviso.Detalle);
    }

    [Fact]
    public void TodoElDia_ConUnDiaDeAnticipacion_AvisaElDiaAnterior()
    {
        var r = Importante(new DateOnly(2026, 12, 10), null, AvisoAnticipado.Dia1);

        var aviso = Assert.Single(Calcular(T(9, 8, 0), T(9, 10, 0), r));

        Assert.Equal(T(9, 9, 0), aviso.Momento);
        Assert.Equal(new DateOnly(2026, 12, 10), aviso.Ocurrencia);
    }

    [Fact]
    public void Anticipacion15Minutos()
    {
        var aviso = Assert.Single(Calcular(T(9, 10, 0), T(9, 10, 20), Importante(Hoy, new TimeOnly(10, 30), AvisoAnticipado.Minutos15)));

        Assert.Equal(T(9, 10, 15), aviso.Momento);
    }

    [Fact]
    public void RutinaYaTildadaHoy_NoAvisa()
    {
        var rutina = RecordatorioFactory.Crear(TipoRecordatorio.Rutina, "Basura", T(1, 8, 0));
        rutina.Hora = new TimeOnly(8, 0);
        rutina.DiasCompletados.Add(Hoy);

        Assert.Empty(Calcular(T(9, 7, 0), T(9, 9, 0), rutina));
    }

    [Fact]
    public void FinalizadoOArchivadoOSinNotificar_NoAvisan()
    {
        var finalizado = Importante(Hoy, new TimeOnly(10, 0));
        finalizado.Estado = EstadoTablero.Finalizado;
        var archivado = Importante(Hoy, new TimeOnly(10, 0));
        archivado.Archivado = true;
        var sinNotificar = Importante(Hoy, new TimeOnly(10, 0));
        sinNotificar.Notificar = false;

        Assert.Empty(Calcular(T(9, 9, 0), T(9, 11, 0), finalizado, archivado, sinNotificar));
    }

    [Fact]
    public void YaAvisado_NoSeRepite()
    {
        var r = Importante(Hoy, new TimeOnly(10, 30));
        var yaAvisados = new HashSet<string> { $"{r.Id}:2026-12-09" };

        Assert.Empty(CalculadorAvisos.Calcular([r], T(9, 10, 0), T(9, 11, 0), Cfg, yaAvisados));
    }

    [Fact]
    public void RutinaDiaria_VentanaDeTresDias_DaTresAvisosOrdenados()
    {
        var rutina = RecordatorioFactory.Crear(TipoRecordatorio.Rutina, "Basura", T(1, 8, 0));
        rutina.Hora = new TimeOnly(8, 0);

        var avisos = Calcular(T(7, 9, 0), T(10, 9, 0), rutina);

        Assert.Equal([T(8, 8, 0), T(9, 8, 0), T(10, 8, 0)], avisos.Select(a => a.Momento));
    }

    // ---- Eventos de Google ----

    private static EventoExterno Externo(string titulo, DateTime inicio, bool todoElDia = false) =>
        new() { Id = EventoExterno.IdPara("c", titulo), GoogleId = titulo, CalendarioId = "c", Titulo = titulo,
                Inicio = inicio, Fin = todoElDia ? inicio.AddDays(1) : inicio.AddHours(1), TodoElDia = todoElDia };

    [Fact]
    public void CalcularExternos_DiezMinutosAntes_SoloConHora()
    {
        var avisos = CalculadorAvisos.CalcularExternos(
            [Externo("Dentista", T(9, 15, 0)), Externo("Feriado", T(9, 0, 0), todoElDia: true)],
            T(9, 14, 0), T(9, 14, 55), new HashSet<string>());
        var a = Assert.Single(avisos);
        Assert.Equal((T(9, 14, 50), "Dentista", true), (a.Momento, a.Titulo, a.Externo));
    }

    [Fact]
    public void CalcularExternos_YaAvisado_NoRepite()
    {
        var e = Externo("Dentista", T(9, 15, 0));
        var clave = $"{e.Id}:2026-12-09";
        Assert.Empty(CalculadorAvisos.CalcularExternos([e], T(9, 14, 0), T(9, 14, 55), new HashSet<string> { clave }));
    }
}
