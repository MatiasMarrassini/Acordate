using Acordate.Models;
using Acordate.Services.Ia;

namespace Acordate.Tests.Services;

public class RespuestasIaTests
{
    [Fact]
    public void LeerCarga_JsonLimpio()
    {
        var c = RespuestasIa.LeerCarga("""{"titulo":"Llamar a la abuela","fecha":"2026-12-19","hora":"16:00","importancia":"alta"}""");

        Assert.NotNull(c);
        Assert.Equal("Llamar a la abuela", c!.Titulo);
        Assert.Equal(new DateOnly(2026, 12, 19), c.Fecha);
        Assert.Equal(new TimeOnly(16, 0), c.Hora);
        Assert.Equal(Importancia.Alta, c.Importancia);
        Assert.Equal(TipoRecordatorio.Importante, c.Tipo);
        Assert.True(c.DiaExplicito);
    }

    [Fact]
    public void LeerCarga_ConBloqueDeCodigoYTextoAlrededor()
    {
        var c = RespuestasIa.LeerCarga("Acá va:\n```json\n{\"titulo\": \"Pagar luz\", \"fecha\": null, \"hora\": null}\n```\nListo.");

        Assert.Equal("Pagar luz", c!.Titulo);
        Assert.Null(c.Fecha);
        Assert.Equal(TipoRecordatorio.General, c.Tipo);
    }

    [Fact]
    public void LeerCarga_FechaInvalida_QuedaSinFecha() =>
        Assert.Null(RespuestasIa.LeerCarga("""{"titulo":"x","fecha":"2026-02-30"}""")!.Fecha);

    [Fact]
    public void LeerCarga_HoraInvalida_QuedaSinHora() =>
        Assert.Null(RespuestasIa.LeerCarga("""{"titulo":"x","fecha":"2026-12-19","hora":"25:99"}""")!.Hora);

    [Fact]
    public void LeerCarga_SinTitulo_EsNull() =>
        Assert.Null(RespuestasIa.LeerCarga("""{"titulo":"  ","fecha":"2026-12-19"}"""));

    [Theory]
    [InlineData("no sé")]
    [InlineData("")]
    [InlineData("{roto")]
    [InlineData("""["a"]""")]
    public void LeerCarga_NoEsJson_EsNull(string respuesta) => Assert.Null(RespuestasIa.LeerCarga(respuesta));

    [Fact]
    public void LeerPasos_UnaLineaPorPaso_SinVinetasNiNumeros() =>
        Assert.Equal(["a", "b", "c", "d"], RespuestasIa.LeerPasos("- a\n2. b\n• c\n* d\n"));

    [Fact]
    public void LeerPasos_DescartaVaciosRepetidosYLargos_MaximoDiez()
    {
        var largo = new string('x', 201);
        var lineas = new[] { "uno", "", "Uno", largo }.Concat(Enumerable.Range(1, 12).Select(i => $"paso {i}"));

        var pasos = RespuestasIa.LeerPasos(string.Join("\n", lineas));

        Assert.Equal(10, pasos.Count);
        Assert.Equal("uno", pasos[0]);
        Assert.DoesNotContain(largo, pasos);
        Assert.Equal("paso 9", pasos[9]);
    }

    [Fact]
    public void LeerFechas_Arreglo()
    {
        var s = RespuestasIa.LeerFechas("""[{"linea":"la semana que viene llamar a Juan","titulo":"Llamar a Juan","fecha":"2026-12-14","hora":"10:30"}]""");

        var unica = Assert.Single(s);
        Assert.Equal("la semana que viene llamar a Juan", unica.TextoLinea);
        Assert.Equal("Llamar a Juan", unica.Carga.Titulo);
        Assert.Equal(new DateOnly(2026, 12, 14), unica.Carga.Fecha);
        Assert.Equal(new TimeOnly(10, 30), unica.Carga.Hora);
        Assert.Equal(TipoRecordatorio.Importante, unica.Carga.Tipo);
    }

    [Fact]
    public void LeerFechas_DescartaSinFecha() =>
        Assert.Empty(RespuestasIa.LeerFechas("""```json\n[{"linea":"x","titulo":"x","fecha":null},{"linea":"y","titulo":"y","fecha":"nunca"}]\n```"""));

    [Theory]
    [InlineData("nada")]
    [InlineData("""{"linea":"x"}""")]
    public void LeerFechas_NoEsJson_Vacio(string respuesta) => Assert.Empty(RespuestasIa.LeerFechas(respuesta));

    [Fact]
    public void Hoy_DiceElDiaEnCastellano() =>
        Assert.Equal("sábado 2026-12-12", RespuestasIa.Hoy(new DateOnly(2026, 12, 12)));

    [Fact]
    public void Instrucciones_LlevanLaFechaDeHoy()
    {
        var hoy = new DateOnly(2026, 12, 12);
        Assert.Contains("sábado 2026-12-12", RespuestasIa.InstruccionesCarga(hoy));
        Assert.Contains("sábado 2026-12-12", RespuestasIa.InstruccionesFechas(hoy));
        Assert.False(string.IsNullOrWhiteSpace(RespuestasIa.InstruccionesPasos));
    }

    // ---- Tanda E1, punto 15 ----

    [Fact]
    public void LeerCarga_LlavesEnElTextoDeAntes()
    {
        var c = RespuestasIa.LeerCarga("""Claro {ver abajo}: {"titulo":"Banco","fecha":null,"hora":null}""");
        Assert.Equal("Banco", c?.Titulo);
    }

    [Fact]
    public void LeerCarga_ComaFinalYHoraConSegundos()
    {
        var c = RespuestasIa.LeerCarga("""{"titulo":"Banco","fecha":"2026-12-14","hora":"18:30:00",}""");
        Assert.Equal(new TimeOnly(18, 30), c?.Hora);
    }

    [Fact]
    public void LeerPasos_SinCercosNiIntroduccionNiNegritas()
    {
        var pasos = RespuestasIa.LeerPasos("Estos son los pasos:\n```\n1. **Comprar** harina\n2) Pesar 3.5 kg de harina\n3.5 kg de azúcar\n- Amasar\n```");
        Assert.Equal(["Comprar harina", "Pesar 3.5 kg de harina", "3.5 kg de azúcar", "Amasar"], pasos);
    }

    [Fact]
    public void LeerFechas_SinRepetidasYComoMucho10()
    {
        var item = """{"linea":"pagar luz","titulo":"Pagar luz","fecha":"2026-12-20","hora":null}""";
        var otras = string.Join(",", Enumerable.Range(1, 12).Select(i => $$"""{"linea":"l{{i}}","titulo":"T{{i}}","fecha":"2026-12-{{i + 10:00}}","hora":null}"""));
        var fechas = RespuestasIa.LeerFechas($"[{item},{item},{otras}]");
        Assert.Equal(10, fechas.Count);
        Assert.Single(fechas, f => f.TextoLinea == "pagar luz");
    }
}
