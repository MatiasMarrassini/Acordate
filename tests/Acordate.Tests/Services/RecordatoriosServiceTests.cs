using Acordate.Models;
using Acordate.Services;
using Acordate.Storage;
using Microsoft.Extensions.Time.Testing;

namespace Acordate.Tests.Services;

public class RecordatoriosServiceTests
{
    private static readonly DateTime Ahora = new(2026, 12, 9, 10, 0, 0);

    private readonly RepositorioEnMemoria<Recordatorio> _repo = new();
    private readonly ConfiguracionService _cfg = new(new AlmacenConfiguracionEnMemoria());
    private readonly FakeTimeProvider _tiempo = new(new DateTimeOffset(Ahora, TimeSpan.Zero));
    private readonly RecordatoriosService _svc;

    public RecordatoriosServiceTests()
    {
        _cfg.InicializarAsync().GetAwaiter().GetResult();
        _svc = new RecordatoriosService(_repo, _cfg, _tiempo);
    }

    private async Task<Recordatorio> Card(string titulo, EstadoTablero estado, int orden,
        TipoRecordatorio tipo = TipoRecordatorio.General)
    {
        var r = RecordatorioFactory.Crear(tipo, titulo, Ahora);
        r.Estado = estado;
        r.Orden = orden;
        await _repo.GuardarAsync(r);
        return r;
    }

    private async Task<List<string>> Columna(EstadoTablero estado) =>
        (await _svc.ObtenerTableroAsync()).Where(r => r.Estado == estado).Select(r => $"{r.Titulo}{r.Orden}").ToList();

    [Fact]
    public async Task CrearRapido_CreaGeneralAlFinalDeLaColumna()
    {
        await Card("a", EstadoTablero.Pendiente, 0);
        await Card("b", EstadoTablero.Pendiente, 1);

        var nueva = await _svc.CrearRapidoAsync(EstadoTablero.Pendiente, "  Llamar al banco ");

        Assert.Equal("Llamar al banco", nueva.Titulo);
        Assert.Equal(TipoRecordatorio.General, nueva.Tipo);
        Assert.Equal(2, nueva.Orden);
        Assert.NotNull(await _repo.ObtenerAsync(nueva.Id));
    }

    [Fact]
    public async Task CrearRapido_TituloVacio_Lanza() =>
        await Assert.ThrowsAsync<ArgumentException>(() => _svc.CrearRapidoAsync(EstadoTablero.Pendiente, "   "));

    [Fact]
    public async Task Tablero_NoIncluyeRutinasNiArchivados()
    {
        await Card("general", EstadoTablero.Pendiente, 0);
        await Card("rutina", EstadoTablero.Pendiente, 1, TipoRecordatorio.Rutina);
        var archivada = await Card("archivada", EstadoTablero.Finalizado, 0);
        archivada.Archivado = true;

        var tablero = await _svc.ObtenerTableroAsync();

        Assert.Equal(["general"], tablero.Select(r => r.Titulo));
    }

    [Fact]
    public async Task Mover_EntreColumnas_RenumeraOrigenYDestinoSinHuecos()
    {
        await Card("a", EstadoTablero.Pendiente, 0);
        var b = await Card("b", EstadoTablero.Pendiente, 1);
        await Card("c", EstadoTablero.Pendiente, 2);
        await Card("d", EstadoTablero.EnCurso, 0);

        await _svc.MoverAsync(b.Id, EstadoTablero.EnCurso, 0);

        Assert.Equal(["a0", "c1"], await Columna(EstadoTablero.Pendiente));
        Assert.Equal(["b0", "d1"], await Columna(EstadoTablero.EnCurso));
    }

    [Fact]
    public async Task Mover_ALaMismaPosicion_NoCambiaNada()
    {
        await Card("a", EstadoTablero.Pendiente, 0);
        var b = await Card("b", EstadoTablero.Pendiente, 1);
        await Card("c", EstadoTablero.Pendiente, 2);

        await _svc.MoverAsync(b.Id, EstadoTablero.Pendiente, 1);

        Assert.Equal(["a0", "b1", "c2"], await Columna(EstadoTablero.Pendiente));
    }

    [Fact]
    public async Task Mover_AColumnaVaciaConIndiceGrande_QuedaPrimera()
    {
        var a = await Card("a", EstadoTablero.Pendiente, 0);

        await _svc.MoverAsync(a.Id, EstadoTablero.EnCurso, 99);

        Assert.Equal(["a0"], await Columna(EstadoTablero.EnCurso));
        Assert.Empty(await Columna(EstadoTablero.Pendiente));
    }

    [Fact]
    public async Task Mover_AFinalizado_GuardaFinalizadoEn_YAlSalirSeLimpia()
    {
        var a = await Card("a", EstadoTablero.EnCurso, 0);

        await _svc.MoverAsync(a.Id, EstadoTablero.Finalizado, 0);
        Assert.Equal(Ahora, (await _repo.ObtenerAsync(a.Id))!.FinalizadoEn);

        await _svc.MoverAsync(a.Id, EstadoTablero.Pendiente, 0);
        Assert.Null((await _repo.ObtenerAsync(a.Id))!.FinalizadoEn);
    }

    [Fact]
    public async Task Finalizar_ConRepeticion_VuelveAPendienteConProximaFecha()
    {
        var r = await Card("Regar", EstadoTablero.EnCurso, 0, TipoRecordatorio.Importante);
        r.Fecha = new DateOnly(2026, 12, 9);
        r.Repeticion = new Repeticion(FrecuenciaRepeticion.Semanal, [DayOfWeek.Wednesday]);

        await _svc.MoverAsync(r.Id, EstadoTablero.Finalizado, 0);

        var guardado = (await _repo.ObtenerAsync(r.Id))!;
        Assert.Equal(EstadoTablero.Pendiente, guardado.Estado);
        Assert.Equal(new DateOnly(2026, 12, 16), guardado.Fecha);
        Assert.Equal("Completado el 09/12", guardado.Historial[^1].Texto);
        Assert.Null(guardado.FinalizadoEn);
    }

    [Fact]
    public async Task FinalizarMensualDia31_VariasVeces_NoPierdeElDia()
    {
        var r = RecordatorioFactory.Crear(TipoRecordatorio.Importante, "Pagar tarjeta", Ahora);
        r.Fecha = new DateOnly(2027, 1, 31);
        r.Repeticion = new Repeticion(FrecuenciaRepeticion.Mensual);
        await _repo.GuardarAsync(r);

        await _svc.MoverAsync(r.Id, EstadoTablero.Finalizado, 0);
        Assert.Equal(new DateOnly(2027, 2, 28), (await _repo.ObtenerAsync(r.Id))!.Fecha);

        await _svc.MoverAsync(r.Id, EstadoTablero.Finalizado, 0);
        Assert.Equal(new DateOnly(2027, 3, 31), (await _repo.ObtenerAsync(r.Id))!.Fecha);
    }

    [Fact]
    public async Task Finalizar_ConRepeticionSinFecha_SigueRepitiendose()
    {
        var r = await Card("Regar", EstadoTablero.EnCurso, 0);
        r.Repeticion = new Repeticion(FrecuenciaRepeticion.Diaria);
        await _repo.GuardarAsync(r);

        await _svc.MoverAsync(r.Id, EstadoTablero.Finalizado, 0);

        var guardado = (await _repo.ObtenerAsync(r.Id))!;
        Assert.Equal(EstadoTablero.Pendiente, guardado.Estado);
        Assert.Equal(new DateOnly(2026, 12, 10), guardado.Fecha);
    }

    [Fact]
    public async Task Guardar_FinalizadaQuePasaARutina_NoSeArchivaNiQuedaFinalizada()
    {
        var r = await Card("Basura", EstadoTablero.Finalizado, 0);
        r.FinalizadoEn = new DateTime(2026, 11, 1);
        await _repo.GuardarAsync(r);

        var editado = RecordatorioFactory.Crear(TipoRecordatorio.Rutina, "Basura", Ahora);
        editado.Id = r.Id;
        editado.Estado = EstadoTablero.Finalizado;
        editado.FinalizadoEn = r.FinalizadoEn;
        await _svc.GuardarAsync(editado);

        Assert.Equal(0, await _svc.ArchivarVencidosAsync());
        var guardado = (await _repo.ObtenerAsync(r.Id))!;
        Assert.Equal(EstadoTablero.Pendiente, guardado.Estado);
        Assert.Null(guardado.FinalizadoEn);
    }

    [Fact]
    public async Task Guardar_RutinaQuePasaAGeneral_VaAlFinalDePendiente()
    {
        await Card("a", EstadoTablero.Pendiente, 0);
        await Card("b", EstadoTablero.Pendiente, 1);
        var rutina = await Card("Basura", EstadoTablero.Pendiente, 0, TipoRecordatorio.Rutina);

        var editado = RecordatorioFactory.Crear(TipoRecordatorio.General, "Basura", Ahora);
        editado.Id = rutina.Id;
        await _svc.GuardarAsync(editado);

        Assert.Equal(["a0", "b1", "Basura2"], await Columna(EstadoTablero.Pendiente));
    }

    [Fact]
    public async Task ObtenerActivos_IncluyeTodosLosTiposMenosArchivados()
    {
        await Card("general", EstadoTablero.Pendiente, 0);
        await Card("rutina", EstadoTablero.Pendiente, 0, TipoRecordatorio.Rutina);
        var archivado = await Card("archivado", EstadoTablero.Finalizado, 0);
        archivado.Archivado = true;
        await _repo.GuardarAsync(archivado);

        var activos = await _svc.ObtenerActivosAsync();

        Assert.Equal(["general", "rutina"], activos.Select(r => r.Titulo).Order());
    }

    [Fact]
    public async Task Reprogramar_CambiaFechaYHora_YAvisa()
    {
        var r = await Card("Turno", EstadoTablero.Pendiente, 0);
        var cambios = 0;
        _svc.Cambio += () => cambios++;

        Assert.True(await _svc.ReprogramarAsync(r.Id, new DateOnly(2026, 12, 15), new TimeOnly(15, 30)));

        var guardado = (await _repo.ObtenerAsync(r.Id))!;
        Assert.Equal(new DateOnly(2026, 12, 15), guardado.Fecha);
        Assert.Equal(new TimeOnly(15, 30), guardado.Hora);
        Assert.Equal(1, cambios);
    }

    [Fact]
    public async Task Reprogramar_MismoDiaYHora_NoGuardaNiAvisa()
    {
        var r = await Card("Turno", EstadoTablero.Pendiente, 0);
        r.Fecha = new DateOnly(2026, 12, 15);
        r.Hora = new TimeOnly(10, 0);
        r.ActualizadoEn = new DateTime(2026, 1, 1);
        await _repo.GuardarAsync(r);
        var cambios = 0;
        _svc.Cambio += () => cambios++;

        Assert.False(await _svc.ReprogramarAsync(r.Id, new DateOnly(2026, 12, 15), new TimeOnly(10, 0)));

        Assert.Equal(0, cambios);
        Assert.Equal(new DateTime(2026, 1, 1), (await _repo.ObtenerAsync(r.Id))!.ActualizadoEn);
    }

    [Fact]
    public async Task Reprogramar_RepetidoORutina_NoHaceNada()
    {
        var repetido = await Card("Regar", EstadoTablero.Pendiente, 0);
        repetido.Fecha = new DateOnly(2026, 12, 9);
        repetido.Repeticion = new Repeticion(FrecuenciaRepeticion.Diaria);
        await _repo.GuardarAsync(repetido);
        var rutina = await Card("Basura", EstadoTablero.Pendiente, 0, TipoRecordatorio.Rutina);

        Assert.False(await _svc.ReprogramarAsync(repetido.Id, new DateOnly(2026, 12, 15), null));
        Assert.False(await _svc.ReprogramarAsync(rutina.Id, new DateOnly(2026, 12, 15), null));
        Assert.Equal(new DateOnly(2026, 12, 9), (await _repo.ObtenerAsync(repetido.Id))!.Fecha);
    }

    [Fact]
    public async Task AgregarAvance_RecortaEIgnoraVacios()
    {
        var a = await Card("a", EstadoTablero.EnCurso, 0);

        await _svc.AgregarAvanceAsync(a.Id, "  Se realizó la compra  ");
        await _svc.AgregarAvanceAsync(a.Id, "   ");

        var guardado = (await _repo.ObtenerAsync(a.Id))!;
        var avance = Assert.Single(guardado.Historial);
        Assert.Equal("Se realizó la compra", avance.Texto);
        Assert.Equal(Ahora, avance.Fecha);
    }

    [Fact]
    public async Task ArchivarVencidos_SoloLosFinalizadosHaceNDias()
    {
        var vieja = await Card("vieja", EstadoTablero.Finalizado, 0);
        vieja.FinalizadoEn = new DateTime(2026, 12, 2, 10, 0, 0);
        var reciente = await Card("reciente", EstadoTablero.Finalizado, 1);
        reciente.FinalizadoEn = new DateTime(2026, 12, 2, 10, 1, 0);
        var enCurso = await Card("en curso", EstadoTablero.EnCurso, 0);
        enCurso.CreadoEn = new DateTime(2026, 1, 1);

        var archivadas = await _svc.ArchivarVencidosAsync();

        Assert.Equal(1, archivadas);
        Assert.True((await _repo.ObtenerAsync(vieja.Id))!.Archivado);
        Assert.False((await _repo.ObtenerAsync(reciente.Id))!.Archivado);
        Assert.False((await _repo.ObtenerAsync(enCurso.Id))!.Archivado);
    }

    [Fact]
    public async Task Restaurar_VuelveAPendienteYNoSeReArchiva()
    {
        var a = await Card("a", EstadoTablero.Finalizado, 0);
        a.FinalizadoEn = new DateTime(2026, 11, 1);
        a.Archivado = true;

        await _svc.RestaurarAsync(a.Id);

        var guardado = (await _repo.ObtenerAsync(a.Id))!;
        Assert.False(guardado.Archivado);
        Assert.Equal(EstadoTablero.Pendiente, guardado.Estado);
        Assert.Equal(0, await _svc.ArchivarVencidosAsync());
    }

    [Fact]
    public async Task Archivados_BuscaEnTituloDescripcionEHistorial()
    {
        var a = await Card("Compras", EstadoTablero.Finalizado, 0);
        a.Archivado = true;
        a.Historial.Add(new Avance { Fecha = Ahora, Texto = "comida del perro" });
        var b = await Card("Banco", EstadoTablero.Finalizado, 1);
        b.Archivado = true;

        Assert.Equal(["Compras"], (await _svc.ObtenerArchivadosAsync("perro")).Select(r => r.Titulo));
        Assert.Equal(["Compras"], (await _svc.ObtenerArchivadosAsync("PERRO")).Select(r => r.Titulo));
        Assert.Equal(2, (await _svc.ObtenerArchivadosAsync(null)).Count);
    }

    [Fact]
    public async Task MarcarRutina_AgregaYQuitaElDia()
    {
        var r = await Card("Basura", EstadoTablero.Pendiente, 0, TipoRecordatorio.Rutina);
        var hoy = new DateOnly(2026, 12, 9);

        await _svc.MarcarRutinaAsync(r.Id, hoy, true);
        Assert.Contains(hoy, (await _repo.ObtenerAsync(r.Id))!.DiasCompletados);

        await _svc.MarcarRutinaAsync(r.Id, hoy, false);
        Assert.DoesNotContain(hoy, (await _repo.ObtenerAsync(r.Id))!.DiasCompletados);
    }

    [Fact]
    public async Task Escrituras_DisparanCambio()
    {
        var cambios = 0;
        _svc.Cambio += () => cambios++;

        var a = await _svc.CrearRapidoAsync(EstadoTablero.Pendiente, "a");
        await _svc.MoverAsync(a.Id, EstadoTablero.EnCurso, 0);
        await _svc.AgregarAvanceAsync(a.Id, "avance");

        Assert.Equal(3, cambios);
        Assert.Equal(Ahora, (await _repo.ObtenerAsync(a.Id))!.ActualizadoEn);
    }

    [Fact]
    public async Task BorrarDefinitivo_ConEventoEnGoogle_LoAnotaParaBorrar()
    {
        var r = RecordatorioFactory.Crear(TipoRecordatorio.Importante, "Banco", Ahora);
        r.GoogleEventId = "ev1";
        await _repo.GuardarAsync(r);

        await _svc.BorrarDefinitivoAsync(r.Id);

        Assert.Equal(["ev1"], _cfg.Actual.EventosGoogleABorrar);
        Assert.Null(await _repo.ObtenerAsync(r.Id));
    }

    // ---- Carga rápida (tanda A) ----

    [Fact]
    public async Task CrearDesdeCarga_AplicaLoEntendido()
    {
        await _svc.CrearDesdeCargaAsync(new CargaRapida("Banco", TipoRecordatorio.Importante, new DateOnly(2026, 12, 10), new TimeOnly(9, 0), null, Importancia.Urgente));

        var r = Assert.Single(await _repo.ObtenerTodosAsync());
        Assert.Equal(("Banco", (DateOnly?)new DateOnly(2026, 12, 10), (TimeOnly?)new TimeOnly(9, 0), Importancia.Urgente, true),
            (r.Titulo, r.Fecha, r.Hora, r.Importancia, r.Notificar));
    }

    [Fact]
    public async Task CrearDesdeCarga_Rutina_SinColumna()
    {
        await _svc.CrearDesdeCargaAsync(new CargaRapida("Perro", TipoRecordatorio.Rutina, null, new TimeOnly(8, 0), new Repeticion(FrecuenciaRepeticion.Diaria), null));

        var r = Assert.Single(await _repo.ObtenerTodosAsync());
        Assert.Equal((TipoRecordatorio.Rutina, FrecuenciaRepeticion.Diaria, (TimeOnly?)new TimeOnly(8, 0)), (r.Tipo, r.Repeticion!.Frecuencia, r.Hora));
    }

    [Fact]
    public async Task CrearDesdeCarga_TituloVacio_Falla()
    {
        await Assert.ThrowsAsync<ArgumentException>(() => _svc.CrearDesdeCargaAsync(new CargaRapida("", TipoRecordatorio.General, null, null, null, null)));
        Assert.Empty(await _repo.ObtenerTodosAsync());
    }

    [Fact]
    public async Task CrearDesdeCarga_EnColumna_QuedaAlFinal()
    {
        var existente = await Card("a", EstadoTablero.EnCurso, 0);

        var nuevo = await _svc.CrearDesdeCargaAsync(new CargaRapida("b", TipoRecordatorio.General, null, null, null, null), EstadoTablero.EnCurso);

        Assert.Equal(EstadoTablero.EnCurso, nuevo.Estado);
        Assert.True(nuevo.Orden > existente.Orden);
    }

    // Los tags no viajan a Google: ponerle uno no lo marca como cambiado (ganaría sobre un cambio hecho en Google).
    [Fact]
    public async Task Guardar_SoloEtiquetas_NoLoMarcaComoCambiado()
    {
        var r = RecordatorioFactory.Crear(TipoRecordatorio.Importante, "Examen", Ahora);
        r.ActualizadoEn = Ahora.AddDays(-1);
        await _repo.GuardarAsync(r);
        var editado = Copia((await _repo.ObtenerAsync(r.Id))!);
        editado.Etiquetas = [Guid.NewGuid()];

        await _svc.GuardarAsync(editado);

        var guardado = (await _repo.ObtenerAsync(r.Id))!;
        Assert.Single(guardado.Etiquetas);
        Assert.Equal(Ahora.AddDays(-1), guardado.ActualizadoEn);
    }

    [Fact]
    public async Task Guardar_EtiquetasYTitulo_SiLoMarcaComoCambiado()
    {
        var r = RecordatorioFactory.Crear(TipoRecordatorio.Importante, "Examen", Ahora);
        r.ActualizadoEn = Ahora.AddDays(-1);
        await _repo.GuardarAsync(r);
        var editado = Copia((await _repo.ObtenerAsync(r.Id))!);
        editado.Etiquetas = [Guid.NewGuid()];
        editado.Titulo = "Examen final";

        await _svc.GuardarAsync(editado);

        Assert.Equal(Ahora, (await _repo.ObtenerAsync(r.Id))!.ActualizadoEn);
    }

    // Como el diálogo: se edita una copia de lo guardado.
    private static Recordatorio Copia(Recordatorio r) =>
        System.Text.Json.JsonSerializer.Deserialize<Recordatorio>(System.Text.Json.JsonSerializer.Serialize(r))!;

    [Fact]
    public async Task Guardar_HoraFinSinHora_SeLimpia()
    {
        var r = RecordatorioFactory.Crear(TipoRecordatorio.Importante, "Fiesta", Ahora);
        r.HoraFin = new TimeOnly(20, 0);

        await _svc.CrearAsync(r);

        Assert.Null((await _repo.ObtenerAsync(r.Id))!.HoraFin);
    }

    // Arrastrar en el calendario conserva la duración; sin hora, o si se pasa de medianoche, no queda «Hasta».
    [Theory]
    [InlineData(21, 0, 23, 0)]
    [InlineData(23, 0, null, null)]
    [InlineData(null, null, null, null)]
    public async Task Reprogramar_MueveLaHoraDeFin(int? h, int? m, int? finH, int? finM)
    {
        var r = await Card("Fiesta", EstadoTablero.Pendiente, 0);
        r.Fecha = new DateOnly(2026, 12, 17);
        r.Hora = new TimeOnly(18, 0);
        r.HoraFin = new TimeOnly(20, 0);
        await _repo.GuardarAsync(r);

        await _svc.ReprogramarAsync(r.Id, new DateOnly(2026, 12, 18), h is null ? null : new TimeOnly(h.Value, m!.Value));

        TimeOnly? esperado = finH is null ? null : new TimeOnly(finH.Value, finM!.Value);
        Assert.Equal(esperado, (await _repo.ObtenerAsync(r.Id))!.HoraFin);
    }

    // ---- Checklist (tanda D) ----

    private async Task<Recordatorio> ConChecklist(string? google = null)
    {
        var r = RecordatorioFactory.Crear(TipoRecordatorio.Importante, "Cumple", Ahora);
        r.GoogleEventId = google;
        r.Checklist = [new ItemChecklist { Texto = "Salón" }, new ItemChecklist { Texto = "Torta" }];
        await _repo.GuardarAsync(r);
        return r;
    }

    [Fact]
    public async Task AlternarItem_TildaYDestilda()
    {
        var r = await ConChecklist();
        var item = r.Checklist[1].Id;

        await _svc.AlternarItemAsync(r.Id, item);
        Assert.True((await _repo.ObtenerAsync(r.Id))!.Checklist[1].Hecho);

        await _svc.AlternarItemAsync(r.Id, item);
        Assert.False((await _repo.ObtenerAsync(r.Id))!.Checklist[1].Hecho);
    }

    [Fact]
    public async Task AlternarItem_NoCuentaParaGoogle()
    {
        var r = await ConChecklist("ev1");
        var antes = (await _repo.ObtenerAsync(r.Id))!.ActualizadoEn;
        _tiempo.Advance(TimeSpan.FromHours(1));

        await _svc.AlternarItemAsync(r.Id, r.Checklist[0].Id);

        Assert.Equal(antes, (await _repo.ObtenerAsync(r.Id))!.ActualizadoEn);
    }

    [Fact]
    public async Task Guardar_SoloChecklist_NoCuentaParaGoogle()
    {
        var r = await ConChecklist("ev1");
        var antes = r.ActualizadoEn;
        _tiempo.Advance(TimeSpan.FromHours(1));
        var editado = Copia((await _repo.ObtenerAsync(r.Id))!);
        editado.Checklist.Add(new ItemChecklist { Texto = "Invitaciones" });

        await _svc.GuardarAsync(editado);

        var guardado = (await _repo.ObtenerAsync(r.Id))!;
        Assert.Equal(3, guardado.Checklist.Count);
        Assert.Equal(antes, guardado.ActualizadoEn);
    }

    [Fact]
    public async Task CrearDesdeCarga_GuardaElFinDelRango()
    {
        await _svc.CrearDesdeCargaAsync(new CargaRapida("Reunión", TipoRecordatorio.Importante, new DateOnly(2026, 12, 10), new TimeOnly(18, 0), null, null) { HoraFin = new TimeOnly(20, 0) });
        Assert.Equal(new TimeOnly(20, 0), Assert.Single(await _repo.ObtenerTodosAsync()).HoraFin);
    }

    [Fact]
    public async Task Crear_EnFinalizado_GuardaFinalizadoEn()
    {
        // Desde «+ Agregar» de la columna Finalizado: si no, nunca pasaría solo al Archivo.
        var r = RecordatorioFactory.Crear(TipoRecordatorio.General, "Ya hecho", Ahora);
        r.Estado = EstadoTablero.Finalizado;

        await _svc.CrearAsync(r);

        Assert.Equal(Ahora, (await _repo.ObtenerAsync(r.Id))!.FinalizadoEn);
    }

    // ---- Constancia: al cambiar la repetición de una rutina, lo viejo queda guardado ----

    private static readonly Repeticion LunesAViernes = new(FrecuenciaRepeticion.Semanal,
        [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday]);

    private async Task<Recordatorio> RutinaGuardada(Repeticion? rep, TipoRecordatorio tipo = TipoRecordatorio.Rutina)
    {
        var r = RecordatorioFactory.Crear(tipo, "Gimnasio", new DateTime(2026, 11, 1));
        r.Repeticion = rep;
        r.Fecha = new DateOnly(2026, 11, 2);
        r.ActualizadoEn = Ahora.AddDays(-1);
        await _repo.GuardarAsync(r);
        return Copia((await _repo.ObtenerAsync(r.Id))!);
    }

    [Fact]
    public async Task Guardar_CambioDeRepeticion_AgregaTramoHastaAyer()
    {
        var r = await RutinaGuardada(LunesAViernes);
        r.Repeticion = new Repeticion(FrecuenciaRepeticion.Diaria);

        await _svc.GuardarAsync(r);

        var tramo = Assert.Single((await _repo.ObtenerAsync(r.Id))!.ReglasAnteriores);
        Assert.Equal(FrecuenciaRepeticion.Semanal, tramo.Repeticion!.Frecuencia);
        Assert.Equal(new DateOnly(2026, 11, 2), tramo.Fecha);
        Assert.Equal(new DateOnly(2026, 12, 8), tramo.Hasta);   // ayer
    }

    [Fact]
    public async Task Guardar_DosCambiosElMismoDia_UnSoloTramo()
    {
        var r = await RutinaGuardada(LunesAViernes);
        r.Repeticion = new Repeticion(FrecuenciaRepeticion.Diaria);
        await _svc.GuardarAsync(r);

        var otra = Copia((await _repo.ObtenerAsync(r.Id))!);
        otra.Repeticion = new Repeticion(FrecuenciaRepeticion.Mensual);
        await _svc.GuardarAsync(otra);

        var tramo = Assert.Single((await _repo.ObtenerAsync(r.Id))!.ReglasAnteriores);
        Assert.Equal(FrecuenciaRepeticion.Semanal, tramo.Repeticion!.Frecuencia);
    }

    [Fact]
    public async Task Guardar_CambioDeFecha_AgregaTramo()
    {
        var r = await RutinaGuardada(LunesAViernes);
        r.Fecha = new DateOnly(2026, 12, 20);

        await _svc.GuardarAsync(r);

        Assert.Equal(new DateOnly(2026, 11, 2), Assert.Single((await _repo.ObtenerAsync(r.Id))!.ReglasAnteriores).Fecha);
    }

    [Fact]
    public async Task Guardar_SinRepeticionAntes_NoAgregaTramo()
    {
        var r = await RutinaGuardada(null);
        r.Repeticion = new Repeticion(FrecuenciaRepeticion.Diaria);

        await _svc.GuardarAsync(r);

        Assert.Empty((await _repo.ObtenerAsync(r.Id))!.ReglasAnteriores);
    }

    [Fact]
    public async Task Guardar_NoRutina_NoAgregaTramo()
    {
        var r = await RutinaGuardada(LunesAViernes, TipoRecordatorio.General);
        r.Repeticion = new Repeticion(FrecuenciaRepeticion.Diaria);

        await _svc.GuardarAsync(r);

        Assert.Empty((await _repo.ObtenerAsync(r.Id))!.ReglasAnteriores);
    }

    [Fact]
    public async Task Guardar_SoloCambiaReglasAnteriores_NoTocaActualizadoEn()
    {
        var r = await RutinaGuardada(LunesAViernes);
        r.ReglasAnteriores = [new TramoRepeticion(LunesAViernes, new DateOnly(2026, 10, 1), new DateOnly(2026, 11, 1))];

        await _svc.GuardarAsync(r);

        Assert.Equal(Ahora.AddDays(-1), (await _repo.ObtenerAsync(r.Id))!.ActualizadoEn);
    }

    [Fact]
    public async Task Guardar_SoloCambiaRachaEnInicio_NoTocaActualizadoEn()
    {
        var r = await RutinaGuardada(LunesAViernes);
        r.RachaEnInicio = true;

        await _svc.GuardarAsync(r);

        var guardado = (await _repo.ObtenerAsync(r.Id))!;
        Assert.True(guardado.RachaEnInicio);
        Assert.Equal(Ahora.AddDays(-1), guardado.ActualizadoEn);
    }

    [Fact]
    public async Task Guardar_OtroTipoPasaARutina_EmpiezaHoy()
    {
        var r = await RutinaGuardada(new Repeticion(FrecuenciaRepeticion.Diaria), TipoRecordatorio.Importante);
        r.Tipo = TipoRecordatorio.Rutina;

        await _svc.GuardarAsync(r);

        var guardado = (await _repo.ObtenerAsync(r.Id))!;
        Assert.Equal(DateOnly.FromDateTime(Ahora), guardado.Fecha);
        Assert.Equal(DateOnly.FromDateTime(Ahora), Recurrencia.InicioHistorico(guardado));
    }

    [Fact]
    public async Task Guardar_CambiaFechaElDiaQueSeCreo_NoAgregaTramo()
    {
        var r = RecordatorioFactory.Crear(TipoRecordatorio.Rutina, "Leer", Ahora);
        r.Repeticion = new Repeticion(FrecuenciaRepeticion.Diaria);
        r.Hora = new TimeOnly(22, 0);
        await _repo.GuardarAsync(r);
        var copia = Copia((await _repo.ObtenerAsync(r.Id))!);
        copia.Fecha = new DateOnly(2026, 12, 1);

        await _svc.GuardarAsync(copia);

        Assert.Empty((await _repo.ObtenerAsync(r.Id))!.ReglasAnteriores);
    }
}
