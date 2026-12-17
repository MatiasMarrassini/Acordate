using Acordate.Models;
using Acordate.Services;

namespace Acordate.Tests.Services;

public class AgendaInicioTests
{
    private static readonly DateTime Creado = new(2026, 11, 1);

    private static Recordatorio R(string titulo, DateOnly? fecha, TimeOnly? hora = null,
        TipoRecordatorio tipo = TipoRecordatorio.General, Importancia imp = Importancia.Media, Repeticion? rep = null)
    {
        var r = RecordatorioFactory.Crear(tipo, titulo, Creado);
        r.Fecha = fecha;
        r.Hora = hora;
        r.Importancia = imp;
        r.Repeticion = rep;
        return r;
    }

    // ---- Rango ----

    [Fact]
    public void DosSemanas_DesdeElLunesDeEstaSemana_14Dias() =>
        Assert.Equal(new RangoCalendario(new(2026, 12, 7), new(2026, 12, 20), 0),
                     AgendaInicio.Rango(VistaInicio.DosSemanas, new(2026, 12, 9), DayOfWeek.Monday));

    [Fact]
    public void DosSemanas_ConDomingoComoPrimerDia() =>
        Assert.Equal(new RangoCalendario(new(2026, 12, 6), new(2026, 12, 19), 0),
                     AgendaInicio.Rango(VistaInicio.DosSemanas, new(2026, 12, 9), DayOfWeek.Sunday));

    [Fact]
    public void DosSemanas_HoyEsElPrimerDia_EmpiezaHoy() =>
        Assert.Equal(new DateOnly(2026, 12, 7), AgendaInicio.Rango(VistaInicio.DosSemanas, new(2026, 12, 7), DayOfWeek.Monday).Desde);

    [Fact]
    public void DosSemanas_CruzaElAnio() =>
        Assert.Equal(new DateOnly(2027, 1, 10), AgendaInicio.Rango(VistaInicio.DosSemanas, new(2026, 12, 30), DayOfWeek.Monday).Hasta);

    [Fact]
    public void Mes_DiciembreArrancaMartes_UnaCeldaVaciaConLunes() =>
        Assert.Equal(new RangoCalendario(new(2026, 12, 1), new(2026, 12, 31), 1),
                     AgendaInicio.Rango(VistaInicio.Mes, new(2026, 12, 9), DayOfWeek.Monday));

    [Fact]
    public void Mes_NoviembreArrancaDomingo_SeisVaciasConLunes_CeroConDomingo()
    {
        Assert.Equal(6, AgendaInicio.Rango(VistaInicio.Mes, new(2026, 11, 15), DayOfWeek.Monday).CeldasVaciasAlInicio);
        Assert.Equal(0, AgendaInicio.Rango(VistaInicio.Mes, new(2026, 11, 15), DayOfWeek.Sunday).CeldasVaciasAlInicio);
    }

    [Fact]
    public void Mes_FebreroNoBisiesto_Termina28() =>
        Assert.Equal(new DateOnly(2027, 2, 28), AgendaInicio.Rango(VistaInicio.Mes, new(2027, 2, 10), DayOfWeek.Monday).Hasta);

    [Fact]
    public void DiasDeLaSemana_EmpiezaEnElPrimerDia() =>
        Assert.Equal([DayOfWeek.Sunday, DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday],
                     AgendaInicio.DiasDeLaSemana(DayOfWeek.Sunday));

    // ---- Eventos por día ----

    private static readonly DateOnly Desde = new(2026, 12, 7), Hasta = new(2026, 12, 20);

    [Fact]
    public void Eventos_SinRepeticion_SoloEnSuFecha_YFueraDeRangoNo()
    {
        var dentro = R("Pagar tarjeta", new(2026, 12, 12));
        var fuera = R("Navidad", new(2026, 12, 25));

        var ev = AgendaInicio.EventosPorDia([dentro, fuera], Desde, Hasta);

        Assert.Equal([new DateOnly(2026, 12, 12)], ev.Keys);
        Assert.Equal(["Pagar tarjeta"], ev[new(2026, 12, 12)].Select(r => r.Titulo));
    }

    [Fact]
    public void Eventos_ExcluyeRutinasFinalizadosArchivadosYSinFecha()
    {
        var rutina = R("Basura", new(2026, 12, 10), tipo: TipoRecordatorio.Rutina, rep: new Repeticion(FrecuenciaRepeticion.Diaria));
        var finalizado = R("Hecho", new(2026, 12, 10));
        finalizado.Estado = EstadoTablero.Finalizado;
        var archivado = R("Viejo", new(2026, 12, 10));
        archivado.Archivado = true;
        var sinFecha = R("Algún día", null);

        Assert.Empty(AgendaInicio.EventosPorDia([rutina, finalizado, archivado, sinFecha], Desde, Hasta));
    }

    [Fact]
    public void Eventos_Repetido_CadaOcurrenciaDesdeSuFecha()
    {
        var r = R("Regar", new(2026, 12, 18), rep: new Repeticion(FrecuenciaRepeticion.Diaria));

        var ev = AgendaInicio.EventosPorDia([r], Desde, Hasta);

        Assert.Equal([new DateOnly(2026, 12, 18), new DateOnly(2026, 12, 19), new DateOnly(2026, 12, 20)], ev.Keys.Order());
    }

    [Fact]
    public void Eventos_RepetidoSinFecha_ArrancaElDiaQueSeCreo()
    {
        var r = R("Pagar alquiler", null, rep: new Repeticion(FrecuenciaRepeticion.Semanal, [DayOfWeek.Wednesday]));
        r.CreadoEn = new DateTime(2026, 12, 9, 10, 0, 0);   // miércoles

        var ev = AgendaInicio.EventosPorDia([r], Desde, Hasta);

        Assert.Equal([new DateOnly(2026, 12, 9), new DateOnly(2026, 12, 16)], ev.Keys.Order());
    }

    [Fact]
    public void Eventos_MensualDia31_EnFebreroCaeEl28()
    {
        var r = R("Pagar alquiler", new(2027, 1, 31), rep: new Repeticion(FrecuenciaRepeticion.Mensual, DiaDelMes: 31));

        var ev = AgendaInicio.EventosPorDia([r], new(2027, 2, 1), new(2027, 2, 28));

        Assert.Equal([new DateOnly(2027, 2, 28)], ev.Keys);
    }

    [Fact]
    public void Eventos_OrdenDelDia_TodoElDiaPrimeroLuegoHoraLuegoImportancia()
    {
        var dia = new DateOnly(2026, 12, 9);
        var tarde = R("16:00", dia, new(16, 0));
        var mananaBaja = R("10:00 baja", dia, new(10, 0), imp: Importancia.Baja);
        var mananaUrgente = R("10:00 urgente", dia, new(10, 0), imp: Importancia.Urgente);
        var todoElDia = R("Todo el día", dia);

        var ev = AgendaInicio.EventosPorDia([tarde, mananaBaja, mananaUrgente, todoElDia], Desde, Hasta);

        Assert.Equal(["Todo el día", "10:00 urgente", "10:00 baja", "16:00"], ev[dia].Select(r => r.Titulo));
    }

    // ---- Lo importante ----

    [Fact]
    public void LoImportante_IncluyeConFechaYAltasSinFecha_ExcluyeBajaSinFecha()
    {
        var conFecha = R("Con fecha", new(2026, 12, 12), imp: Importancia.Baja);
        var altaSinFecha = R("Alta sin fecha", null, imp: Importancia.Alta);
        var bajaSinFecha = R("Baja sin fecha", null, imp: Importancia.Baja);

        var lista = AgendaInicio.LoImportante([conFecha, altaSinFecha, bajaSinFecha]);

        Assert.Equal(["Alta sin fecha", "Con fecha"], lista.Select(r => r.Titulo));
    }

    [Fact]
    public void LoImportante_ExcluyeFinalizadosArchivadosYRutinas()
    {
        var rutina = R("Rutina urgente", new(2026, 12, 9), tipo: TipoRecordatorio.Rutina, imp: Importancia.Urgente);
        var finalizada = R("Finalizada urgente", new(2026, 12, 9), imp: Importancia.Urgente);
        finalizada.Estado = EstadoTablero.Finalizado;
        var archivada = R("Archivada urgente", new(2026, 12, 9), imp: Importancia.Urgente);
        archivada.Archivado = true;
        var enCurso = R("En curso", new(2026, 12, 9));
        enCurso.Estado = EstadoTablero.EnCurso;

        Assert.Equal(["En curso"], AgendaInicio.LoImportante([rutina, finalizada, archivada, enCurso]).Select(r => r.Titulo));
    }

    [Fact]
    public void LoImportante_OrdenImportanciaLuegoFechaCercana_SinFechaAlFinalDeSuImportancia()
    {
        var lista = AgendaInicio.LoImportante(
        [
            R("Baja 20/12", new(2026, 12, 20), imp: Importancia.Baja),
            R("Urgente sin fecha", null, imp: Importancia.Urgente),
            R("Media 9/12", new(2026, 12, 9), imp: Importancia.Media),
            R("Alta 10/12", new(2026, 12, 10), imp: Importancia.Alta),
            R("Urgente 15/12", new(2026, 12, 15), imp: Importancia.Urgente),
        ]);

        Assert.Equal(["Urgente 15/12", "Urgente sin fecha", "Alta 10/12", "Media 9/12", "Baja 20/12"], lista.Select(r => r.Titulo));
    }

    // ---- Rutina de hoy ----

    private static Recordatorio Rutina(string titulo, TimeOnly? hora, Repeticion rep)
    {
        var r = R(titulo, null, hora, TipoRecordatorio.Rutina, Importancia.Baja, rep);
        return r;
    }

    [Fact]
    public void RutinasDeHoy_SoloLasQueTocanHoy_OrdenadasPorHora()
    {
        var noche = Rutina("22:00", new(22, 0), new Repeticion(FrecuenciaRepeticion.Diaria));
        var manana = Rutina("08:00", new(8, 0), new Repeticion(FrecuenciaRepeticion.Diaria));
        var jueves = Rutina("Jueves", new(9, 0), new Repeticion(FrecuenciaRepeticion.Semanal, [DayOfWeek.Thursday]));

        var hoy = AgendaInicio.RutinasDeHoy([noche, manana, jueves], new(2026, 12, 9));   // miércoles

        Assert.Equal(["08:00", "22:00"], hoy.Select(r => r.Titulo));
    }

    [Fact]
    public void RutinasDeHoy_ExcluyeArchivadas()
    {
        var archivada = Rutina("Vieja", new(8, 0), new Repeticion(FrecuenciaRepeticion.Diaria));
        archivada.Archivado = true;

        Assert.Empty(AgendaInicio.RutinasDeHoy([archivada], new(2026, 12, 9)));
    }

    // ---- Eventos de Google ----

    private static EventoExterno Externo(string titulo, DateTime inicio, DateTime fin, bool todoElDia = false) =>
        new() { Id = Guid.NewGuid(), GoogleId = titulo, CalendarioId = "c", Titulo = titulo, Inicio = inicio, Fin = fin, TodoElDia = todoElDia };

    [Fact]
    public void Externos_TodoElDiaDeVariosDias_AparecenCadaDia()
    {
        var porDia = AgendaInicio.ExternosPorDia([Externo("Navidad", new(2026, 12, 24), new(2026, 12, 26), true)], new(2026, 12, 1), new(2026, 12, 31));
        Assert.Equal([new DateOnly(2026, 12, 24), new DateOnly(2026, 12, 25)], porDia.Keys.Order());
    }

    [Fact]
    public void Externos_CruzaMedianoche_AparecenAmbosDias()
    {
        var porDia = AgendaInicio.ExternosPorDia([Externo("Fiesta", new(2026, 12, 31, 22, 0, 0), new(2027, 1, 1, 3, 0, 0))], new(2026, 12, 28), new(2027, 1, 3));
        Assert.Equal([new DateOnly(2026, 12, 31), new DateOnly(2027, 1, 1)], porDia.Keys.Order());
    }

    [Fact]
    public void Externos_FueraDelRango_NoAparecen() =>
        Assert.Empty(AgendaInicio.ExternosPorDia([Externo("Viejo", new(2026, 10, 1, 9, 0, 0), new(2026, 10, 1, 10, 0, 0))], new(2026, 12, 1), new(2026, 12, 31)));

    [Fact]
    public void LoImportanteMasAdelante_SacaHoyYAtrasados()
    {
        var hoy = new DateOnly(2026, 12, 17);
        var lista = AgendaInicio.LoImportanteMasAdelante(
            [R("Atrasado", new(2026, 12, 16)), R("Hoy", hoy), R("Después", new(2026, 12, 20)), R("Alta sin fecha", null, imp: Importancia.Alta)], hoy);

        Assert.Equal(["Alta sin fecha", "Después"], lista.Select(r => r.Titulo).Order());
    }

    [Fact]
    public void LoImportanteDeHoy_SoloHoy_TodoElDiaPrimeroYDespuesPorHora()
    {
        var hoy = new DateOnly(2026, 12, 17);
        var tarde = R("Tarde", hoy); tarde.Hora = new(18, 0);
        var manana = R("Mañana", hoy); manana.Hora = new(9, 0);
        var lista = AgendaInicio.LoImportanteDeHoy(
            [R("Atrasado", new(2026, 12, 16)), tarde, R("Todo el día", hoy), manana, R("Después", new(2026, 12, 20))], hoy);

        Assert.Equal(["Todo el día", "Mañana", "Tarde"], lista.Select(r => r.Titulo));
    }
}
