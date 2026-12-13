using Acordate.Models;
using Acordate.Services;

namespace Acordate.Tests.Services;

/// <summary>Tanda E4, punto 23: plantillas de recordatorios.</summary>
public class PlantillasTests
{
    private static readonly DateTime Ahora = new(2026, 12, 9, 10, 0, 0);

    private static Recordatorio Ejemplo()
    {
        var r = RecordatorioFactory.Crear(TipoRecordatorio.Rutina, "Gimnasio", Ahora);
        r.Descripcion = "Piernas";
        r.Importancia = Importancia.Alta;
        r.Fecha = new DateOnly(2026, 12, 9);
        r.Hora = new TimeOnly(7, 0);
        r.HoraFin = new TimeOnly(8, 0);
        r.Repeticion = new Repeticion(FrecuenciaRepeticion.Semanal, [DayOfWeek.Monday]);
        r.Notificar = true;
        r.AvisoAnticipado = AvisoAnticipado.Minutos15;
        r.Checklist = [new ItemChecklist { Texto = "Agua", Hecho = true }];
        r.Etiquetas = [Guid.NewGuid()];
        return r;
    }

    [Fact]
    public void Desde_CopiaLoQueSeRepite_SinFechas()
    {
        var r = Ejemplo();

        var p = Plantillas.Desde(r, "Gym");

        Assert.Equal(("Gym", "Gimnasio", "Piernas", Importancia.Alta, TipoRecordatorio.Rutina),
            (p.Nombre, p.Titulo, p.Descripcion, p.Importancia, p.Tipo));
        Assert.Equal((new TimeOnly(7, 0), new TimeOnly(8, 0)), (p.Hora, p.HoraFin));
        Assert.Equal(r.Repeticion, p.Repeticion);
        Assert.Equal((true, AvisoAnticipado.Minutos15), (p.Notificar, p.AvisoAnticipado));
        Assert.Equal(["Agua"], p.Checklist);
        Assert.Equal(r.Etiquetas, p.Etiquetas);
    }

    [Fact]
    public void Aplicar_DaPasosSinTildar_YSoloEtiquetasQueExisten()
    {
        var existente = Guid.NewGuid();
        var p = Plantillas.Desde(Ejemplo(), "Gym") with { Etiquetas = [existente, Guid.NewGuid()] };
        var nuevo = RecordatorioFactory.Crear(TipoRecordatorio.General, "", Ahora);

        Plantillas.Aplicar(p, nuevo, id => id == existente);

        Assert.Equal("Gimnasio", nuevo.Titulo);
        Assert.Equal(TipoRecordatorio.Rutina, nuevo.Tipo);
        Assert.Null(nuevo.Fecha);
        Assert.Equal([existente], nuevo.Etiquetas);
        var paso = Assert.Single(nuevo.Checklist);
        Assert.Equal(("Agua", false), (paso.Texto, paso.Hecho));
    }

    [Fact]
    public void Aplicar_DosVeces_NoCompartenPasos()
    {
        var p = Plantillas.Desde(Ejemplo(), "Gym");
        var a = RecordatorioFactory.Crear(TipoRecordatorio.General, "", Ahora);
        var b = RecordatorioFactory.Crear(TipoRecordatorio.General, "", Ahora);

        Plantillas.Aplicar(p, a, _ => true);
        Plantillas.Aplicar(p, b, _ => true);

        Assert.NotEqual(a.Checklist[0].Id, b.Checklist[0].Id);
    }

    [Fact]
    public void ConfiguracionVieja_SinPlantillas_LeeVacio()
    {
        var c = System.Text.Json.JsonSerializer.Deserialize<Configuracion>("""{"NombreUsuario":"M"}""")!;
        Assert.Empty(c.Plantillas);
    }
}
