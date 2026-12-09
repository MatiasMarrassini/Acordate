using System.Text.Json;
using Acordate.Models;

namespace Acordate.Tests.Models;

public class SerializacionTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private static readonly DateTime Ahora = new(2026, 12, 9, 10, 0, 0);

    [Fact]
    public void Recordatorio_SeSerializaConIdEnCamelCaseYEnumsComoTexto()
    {
        var r = RecordatorioFactory.Crear(TipoRecordatorio.Importante, "Comida perro", Ahora);

        var json = JsonSerializer.Serialize(r, Web);

        Assert.Contains("\"id\":", json);
        Assert.Contains("\"tipo\":\"Importante\"", json);
        Assert.Contains("\"importancia\":\"Alta\"", json);
    }

    [Fact]
    public void Recordatorio_IdaYVuelta_ConservaDateOnlyTimeOnlyHashSetYRepeticion()
    {
        var r = RecordatorioFactory.Crear(TipoRecordatorio.Rutina, "Basura", Ahora);
        r.Fecha = new DateOnly(2026, 12, 9);
        r.Hora = new TimeOnly(10, 30);
        r.DiasCompletados = [new DateOnly(2026, 12, 8)];
        r.Repeticion = new Repeticion(FrecuenciaRepeticion.Semanal, [DayOfWeek.Monday, DayOfWeek.Friday]);

        var vuelta = JsonSerializer.Deserialize<Recordatorio>(JsonSerializer.Serialize(r, Web), Web)!;

        Assert.Equal(r.Id, vuelta.Id);
        Assert.Equal(new DateOnly(2026, 12, 9), vuelta.Fecha);
        Assert.Equal(new TimeOnly(10, 30), vuelta.Hora);
        Assert.Contains(new DateOnly(2026, 12, 8), vuelta.DiasCompletados);
        Assert.Equal(FrecuenciaRepeticion.Semanal, vuelta.Repeticion!.Frecuencia);
        Assert.Equal([DayOfWeek.Monday, DayOfWeek.Friday], vuelta.Repeticion.Dias!);
    }

    [Fact]
    public void EnumsGuardadosComoNumero_SeSiguenLeyendo()
    {
        var json = $"{{\"id\":\"{Guid.NewGuid()}\",\"tipo\":2,\"importancia\":3}}";

        var r = JsonSerializer.Deserialize<Recordatorio>(json, Web)!;

        Assert.Equal(TipoRecordatorio.Importante, r.Tipo);
        Assert.Equal(Importancia.Urgente, r.Importancia);
    }

    [Fact]
    public void Configuracion_TemaSeSerializaComoTexto()
    {
        var json = JsonSerializer.Serialize(new Configuracion { Tema = Tema.Oscuro }, Web);

        Assert.Contains("\"tema\":\"Oscuro\"", json);
    }
}
