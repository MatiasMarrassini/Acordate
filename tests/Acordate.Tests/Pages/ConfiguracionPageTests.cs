using Acordate.Models;
using Acordate.Services;
using Acordate.Storage;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using MudBlazor.Services;
using ConfiguracionPage = Acordate.Pages.Configuracion;

namespace Acordate.Tests.Pages;

public class ConfiguracionPageTests : MudBunitContext
{
    private readonly ConfiguracionService _cfg = new(new AlmacenConfiguracionEnMemoria());
    private readonly Acordate.Tests.Fakes.ClienteIaFalso _clienteIa = new();
    private readonly Acordate.Tests.Services.PreferenciaSistemaFalsa _sistema = new(oscuro: false);
    private readonly BunitJSModuleInterop _ordenar;

    public ConfiguracionPageTests()
    {
        Services.AddSingleton(_cfg);
        _ordenar = JSInterop.SetupModule("./js/acordate-ordenar.js");
        _ordenar.SetupVoid("activar", _ => true).SetVoidResult();
        _ordenar.SetupVoid("desactivar", _ => true).SetVoidResult();
        Services.AddSingleton<Acordate.Services.Ia.FabricaClienteIa>(_ => _clienteIa);
        _cfg.InicializarAsync().GetAwaiter().GetResult();
        var tema = new TemaService(_cfg, _sistema, new Acordate.Tests.Services.TemaDomFalso());
        tema.InicializarAsync().GetAwaiter().GetResult();
        Services.AddSingleton(tema);
        Render<MudPopoverProvider>();
    }

    private Acordate.Tests.Fakes.PantallaFija Pantalla => (Acordate.Tests.Fakes.PantallaFija)Services.GetRequiredService<IPantalla>();

    [Fact]
    public void Celular_MuestraSoloLaLista()
    {
        Pantalla.Cambiar(true);
        var cut = Render<ConfiguracionPage>();

        Assert.NotEmpty(cut.FindAll("[data-test=cat-general]"));
        Assert.Empty(cut.FindAll(".contenido-config"));
        Assert.Empty(cut.FindAll("[data-test=volver-config]"));
    }

    [Fact]
    public void Celular_TocarCategoria_MuestraLaSeccionYVolver()
    {
        Pantalla.Cambiar(true);
        var cut = Render<ConfiguracionPage>();

        cut.Find("[data-test=cat-diseno]").Click();

        Assert.Empty(cut.FindAll("[data-test^=cat-]"));
        Assert.Contains("Tema y fondo", cut.Find(".contenido-config").TextContent);
        Assert.Contains("Configuración", cut.Find("[data-test=volver-config]").TextContent);
    }

    [Fact]
    public void Celular_Volver_MuestraLaLista()
    {
        Pantalla.Cambiar(true);
        var cut = Render<ConfiguracionPage>();
        cut.Find("[data-test=cat-diseno]").Click();

        cut.Find("[data-test=volver-config]").Click();

        Assert.NotEmpty(cut.FindAll("[data-test=cat-diseno]"));
        Assert.Empty(cut.FindAll(".contenido-config"));
    }

    [Fact]
    public void Configuracion_AlPasarACompu_MuestraListaYSeccion()
    {
        Pantalla.Cambiar(true);
        var cut = Render<ConfiguracionPage>();
        cut.Find("[data-test=cat-diseno]").Click();

        cut.InvokeAsync(() => Pantalla.Cambiar(false));

        cut.WaitForAssertion(() =>
        {
            Assert.NotEmpty(cut.FindAll("[data-test=cat-diseno]"));
            Assert.Contains("Tema y fondo", cut.Find(".contenido-config").TextContent);
            Assert.Empty(cut.FindAll("[data-test=volver-config]"));
        });
    }

    [Fact]
    public void MuestraLasCategoriasEnOrden()
    {
        var cut = Render<ConfiguracionPage>();

        var claves = cut.FindAll("[data-test^=cat-]").Select(e => e.GetAttribute("data-test")).ToList();

        // Tanda F4: agrupadas por tema.
        Assert.Equal(["cat-cuenta", "cat-ia", "cat-general", "cat-notificaciones", "cat-diseno", "cat-pestanas", "cat-plantillas", "cat-datos", "cat-ayuda"], claves);
        Assert.Equal(["Cuenta", "Preferencias", "Apariencia", "Organización", "Datos y ayuda"],
            cut.FindAll(".grupo-titulo").Select(e => e.TextContent.Trim()).ToList());
    }

    [Fact]
    public void ArrancaEnGeneral()
    {
        var cut = Render<ConfiguracionPage>();

        Assert.NotNull(cut.Find("input[data-test=nombre]"));
    }

    [Fact]
    public void CambiarNombre_SeGuardaAlInstante()
    {
        var cut = Render<ConfiguracionPage>();

        cut.Find("input[data-test=nombre]").Change("Matías");

        Assert.Equal("Matías", _cfg.Actual.NombreUsuario);
    }

    [Fact]
    public void ElegirTemaOscuro_SeGuarda()
    {
        var cut = Render<ConfiguracionPage>();
        cut.Find("[data-test=cat-diseno]").Click();

        cut.Find("[data-test=tema-oscuro]").Click();

        Assert.Equal(Tema.Oscuro, _cfg.Actual.Tema);
    }

    [Fact]
    public void DiasHastaArchivar_RechazaCeroYMantieneElValorAnterior()
    {
        var cut = Render<ConfiguracionPage>();
        // Tanda F4: el archivo automático está con las plantillas, en «Recordatorios».
        cut.Find("[data-test=cat-plantillas]").Click();

        cut.Find("input[data-test=dias-archivar]").Change("0");

        Assert.Equal(7, _cfg.Actual.DiasHastaArchivar);
    }

    [Theory]
    [InlineData("barra-minimizada", false, true)]
    [InlineData("barra-fijada", true, false)]
    [InlineData("barra-al-pasar", false, false)]
    public async Task ElegirModoDeBarra_SeGuarda(string opcion, bool fijada, bool minimizada)
    {
        await _cfg.ActualizarAsync(c => c with { BarraLateralFijada = !fijada, BarraLateralMinimizada = !minimizada });
        var cut = Render<ConfiguracionPage>();
        cut.Find("[data-test=cat-diseno]").Click();

        cut.Find($"[data-test={opcion}]").Click();

        Assert.Equal((fijada, minimizada), (_cfg.Actual.BarraLateralFijada, _cfg.Actual.BarraLateralMinimizada));
    }

    // ---- Etiquetas ----

    private EtiquetasService Etiquetas => Services.GetRequiredService<EtiquetasService>();

    // Tanda F2: se editan desde la pestaña Etiquetas, con el mismo componente.
    private IRenderedComponent<Acordate.Components.Configuracion.SeccionEtiquetas> AbrirEtiquetas() =>
        Render<Acordate.Components.Configuracion.SeccionEtiquetas>();

    [Fact]
    public void Etiquetas_SinEtiquetas_Explica()
    {
        var cut = AbrirEtiquetas();

        Assert.Contains("Todavía no tenés etiquetas", cut.Markup);
    }

    [Fact]
    public async Task Etiquetas_CambiarColor()
    {
        var facu = await Etiquetas.ObtenerOCrearAsync("Facultad");
        var cut = AbrirEtiquetas();

        cut.Find("[data-test=color-Facultad-azul]").Click();

        Assert.Equal("azul", Etiquetas.Obtener(facu!.Id)!.Color);
    }

    [Fact]
    public async Task Etiquetas_Renombrar()
    {
        var facu = await Etiquetas.ObtenerOCrearAsync("Facultad");
        var cut = AbrirEtiquetas();

        cut.Find("input[data-test=nombre-Facultad]").Change("Facu");

        Assert.Equal("Facu", Etiquetas.Obtener(facu!.Id)!.Nombre);
    }

    [Fact]
    public async Task Etiquetas_RenombrarRepetido_MuestraError()
    {
        await Etiquetas.ObtenerOCrearAsync("Facultad");
        var casa = await Etiquetas.ObtenerOCrearAsync("Casa");
        var cut = AbrirEtiquetas();

        cut.Find("input[data-test=nombre-Casa]").Change("facultad");

        Assert.Equal("Casa", Etiquetas.Obtener(casa!.Id)!.Nombre);
        Assert.Contains("Ya hay una etiqueta", cut.Find("[data-test=error-etiqueta]").TextContent);
        Assert.Equal("Casa", cut.Find("input[data-test=nombre-Casa]").GetAttribute("value"));
    }

    [Fact]
    public async Task Etiquetas_Borrar_PideConfirmacion()
    {
        var dialogos = Render<MudDialogProvider>();
        var facu = await Etiquetas.ObtenerOCrearAsync("Facultad");
        var cut = AbrirEtiquetas();

        cut.Find("[data-test=borrar-Facultad]").Click();
        dialogos.WaitForAssertion(() => Assert.Contains("Borrar la etiqueta", dialogos.Markup));
        dialogos.FindAll("button").First(b => b.TextContent.Trim() == "Cancelar").Click();
        Assert.NotNull(Etiquetas.Obtener(facu!.Id));

        cut.Find("[data-test=borrar-Facultad]").Click();
        dialogos.WaitForAssertion(() => Assert.Contains("Borrar la etiqueta", dialogos.Markup));
        dialogos.FindAll("button").First(b => b.TextContent.Trim() == "Borrar").Click();

        cut.WaitForAssertion(() => Assert.Null(Etiquetas.Obtener(facu.Id)));
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-test=borrar-Facultad]")));
    }

    // ---- Fondo (tanda D) ----

    [Theory]
    [InlineData("claro")]
    [InlineData("oscuro")]
    public async Task ElegirFondo_SeGuardaPorModo(string modo)
    {
        await _cfg.ActualizarAsync(c => c with { Tema = modo == "claro" ? Tema.Claro : Tema.Oscuro });
        var cut = Render<ConfiguracionPage>();
        cut.Find("[data-test=cat-diseno]").Click();
        Assert.Equal(9, cut.FindAll($"[data-test^=fondo-{modo}-]").Count);

        cut.Find($"[data-test=fondo-{modo}-atardecer]").Click();

        Assert.Equal("atardecer", modo == "claro" ? _cfg.Actual.FondoClaro : _cfg.Actual.FondoOscuro);
        Assert.Null(modo == "claro" ? _cfg.Actual.FondoOscuro : _cfg.Actual.FondoClaro);
        Assert.Equal("true", cut.Find($"[data-test=fondo-{modo}-atardecer]").GetAttribute("aria-checked"));
    }

    [Fact]
    public async Task QuitarImagen_LaBorra()
    {
        await _cfg.ActualizarAsync(c => c with { FondoImagen = "data:image/jpeg;base64,AAAA" });
        var cut = Render<ConfiguracionPage>();
        cut.Find("[data-test=cat-diseno]").Click();

        cut.Find("[data-test=quitar-imagen]").Click();

        Assert.Null(_cfg.Actual.FondoImagen);
        Assert.Empty(cut.FindAll("[data-test=quitar-imagen]"));
    }

    [Fact]
    public void Diseno_YaNoPrometeFondos()
    {
        var cut = Render<ConfiguracionPage>();
        cut.Find("[data-test=cat-diseno]").Click();

        Assert.DoesNotContain("Más adelante vas a poder elegir fondos", cut.Markup);
    }

    // El selector de imagen tiene que poder alcanzarse con Tab: nada de display:none.
    [Fact]
    public void ImagenPropia_SeAlcanzaConTeclado()
    {
        var cut = Render<ConfiguracionPage>();
        cut.Find("[data-test=cat-diseno]").Click();

        var input = cut.Find("input[type=file]");
        Assert.DoesNotContain("oculto", input.GetAttribute("class") ?? "");
        Assert.Contains("solo-lectores", input.GetAttribute("class") ?? "");
    }

    // ---- IA (tanda C) ----

    [Fact]
    public void Ayuda_TieneLosDosMailsYLasPaginasLegales()
    {
        var cut = Render<ConfiguracionPage>();
        cut.Find("[data-test=cat-ayuda]").Click();

        // Arranca abriendo en Gmail (en una pestaña nueva); «Programa de correo» usa mailto.
        Assert.StartsWith("https://mail.google.com/", cut.Find("a[data-test=ayuda-sugerencia]").GetAttribute("href"));
        Assert.Equal("_blank", cut.Find("a[data-test=ayuda-sugerencia]").GetAttribute("target"));
        Assert.Equal("true", cut.Find("[data-test=abrir-con-Gmail]").GetAttribute("aria-checked"));
        cut.Find("[data-test=abrir-con-Programa]").Click();
        Assert.StartsWith("mailto:marrassinimatias+acordate-sugerencias@gmail.com", cut.Find("a[data-test=ayuda-sugerencia]").GetAttribute("href"));
        Assert.StartsWith("mailto:marrassinimatias+acordate-bugs@gmail.com", cut.Find("a[data-test=ayuda-problema]").GetAttribute("href"));
        Assert.Null(cut.Find("a[data-test=ayuda-sugerencia]").GetAttribute("target"));
        foreach (var (test, pagina) in new[] { ("ayuda-privacidad", "privacidad.html"), ("ayuda-condiciones", "condiciones.html"), ("ayuda-creditos", "creditos.html") })
        {
            var a = cut.Find($"a[data-test={test}]");
            Assert.Equal("https://matiasmarrassini.github.io/Acordate/" + pagina, a.GetAttribute("href"));
            Assert.Equal("_blank", a.GetAttribute("target"));
        }
    }

    [Fact]
    public void Ayuda_Copiar_CopiaLaDireccion()
    {
        var modulo = JSInterop.SetupModule("./js/acordate-util.js");
        modulo.SetupVoid("copiarTexto", "marrassinimatias+acordate-bugs@gmail.com").SetVoidResult();
        var cut = Render<ConfiguracionPage>();
        cut.Find("[data-test=cat-ayuda]").Click();

        cut.Find("[data-test=ayuda-copiar-problema]").Click();

        cut.WaitForAssertion(() => Assert.Contains("Copiado", cut.Find("[data-test=ayuda-copiado]").TextContent));
        modulo.VerifyInvoke("copiarTexto");
    }

    private IRenderedComponent<ConfiguracionPage> AbrirIa()
    {
        var cut = Render<ConfiguracionPage>();
        cut.Find("[data-test=cat-ia]").Click();
        return cut;
    }

    private Acordate.Services.Ia.IaService Ia => Services.GetRequiredService<Acordate.Services.Ia.IaService>();

    private static void Conectar(IRenderedComponent<ConfiguracionPage> cut)
    {
        cut.Find("input[data-test=ia-clave]").Input("clave-1");
        cut.Find("[data-test=ia-probar]").Click();
    }

    [Fact]
    public void Ia_SinConexion_NoMuestraUsos()
    {
        var cut = AbrirIa();

        foreach (var p in new[] { "gemini", "openai", "claude" }) Assert.NotNull(cut.Find($"[data-test=ia-proveedor-{p}]"));
        Assert.NotNull(cut.Find("input[data-test=ia-clave]"));
        Assert.NotNull(cut.Find("input[data-test=ia-modelo]"));
        Assert.NotNull(cut.Find("[data-test=ia-probar]"));
        Assert.Contains("planes gratuitos", cut.Find("[data-test=ia-aviso]").TextContent);
        // Si alguien consigue la clave, la puede usar a tu costo: el aviso dice cómo evitar que cueste plata.
        Assert.Contains("límite de gasto", cut.Find("[data-test=ia-aviso]").TextContent);
        Assert.Contains("no se sincroniza con Drive", cut.Find("[data-test=ia-aviso]").TextContent);
        Assert.DoesNotContain("direcciones de la app", cut.Find("[data-test=ia-aviso]").TextContent);
        Assert.Empty(cut.FindAll("[data-test=ia-usos]"));
    }

    [Fact]
    public void Ia_ArrancaConGeminiYSuModelo()
    {
        var cut = AbrirIa();

        Assert.Equal("true", cut.Find("[data-test=ia-proveedor-gemini]").GetAttribute("aria-checked"));
        Assert.Equal("gemini-3.5-flash-lite", cut.Find("input[data-test=ia-modelo]").GetAttribute("value"));
    }

    [Fact]
    public void Ia_ElegirProveedor_CompletaModeloSugerido()
    {
        var cut = AbrirIa();

        cut.Find("[data-test=ia-proveedor-claude]").Click();

        Assert.Equal("claude-opus-5-5", cut.Find("input[data-test=ia-modelo]").GetAttribute("value"));
    }

    [Fact]
    public void Ia_ModeloEscritoAMano_NoSePisaAlVolverAElegirElMismo()
    {
        var cut = AbrirIa();
        cut.Find("[data-test=ia-proveedor-claude]").Click();
        cut.Find("input[data-test=ia-modelo]").Input("claude-sonnet-5-5");

        cut.Find("[data-test=ia-proveedor-claude]").Click();

        Assert.Equal("claude-sonnet-5-5", cut.Find("input[data-test=ia-modelo]").GetAttribute("value"));
    }

    [Fact]
    public void Ia_ProbarBien_MuestraConectadoYUsos()
    {
        var cut = AbrirIa();

        Conectar(cut);

        cut.WaitForAssertion(() => Assert.Contains("Conectado", cut.Find("[data-test=ia-estado]").TextContent));
        Assert.NotNull(cut.Find("[data-test=ia-usos]"));
        Assert.Contains("no se sincroniza con Drive", cut.Find("[data-test=ia-clave-local]").TextContent);
        Assert.True(Ia.UsoMejorarNotas);
        Assert.Equal("clave-1", Ia.Actual!.Clave);
    }

    [Fact]
    public void Ia_ApagarUso_LoGuarda()
    {
        var cut = AbrirIa();
        Conectar(cut);
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-test=ia-usos]")));

        cut.Find("input[data-test=ia-uso-mejorar-notas]").Change(false);

        cut.WaitForAssertion(() => Assert.False(Ia.UsoMejorarNotas));
    }

    [Fact]
    public void Ia_ProbarMal_MuestraError()
    {
        _clienteIa.Error = new Acordate.Services.Ia.ErrorIa(Acordate.Services.Ia.ErrorIa.ClaveInvalida);
        var cut = AbrirIa();

        Conectar(cut);

        cut.WaitForAssertion(() => Assert.Contains("La clave no es válida", cut.Find("[data-test=ia-error]").TextContent));
        Assert.Empty(cut.FindAll("[data-test=ia-usos]"));
        Assert.False(Ia.Conectada);
    }

    [Fact]
    public void Ia_SinClave_NoDejaProbar()
    {
        var cut = AbrirIa();

        Assert.True(cut.Find("[data-test=ia-probar]").HasAttribute("disabled"));
    }

    [Fact]
    public void Ia_Desconectar_VuelveAlInicio()
    {
        var cut = AbrirIa();
        Conectar(cut);
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-test=ia-desconectar]")));

        cut.Find("[data-test=ia-desconectar]").Click();

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-test=ia-usos]")));
        Assert.Equal("", cut.Find("input[data-test=ia-clave]").GetAttribute("value") ?? "");
        Assert.False(Ia.Conectada);
    }

    [Fact]
    public void Ia_ClaveOculta_YMostrar()
    {
        var cut = AbrirIa();
        Assert.Equal("password", cut.Find("input[data-test=ia-clave]").GetAttribute("type"));

        cut.Find("[data-test=ia-mostrar-clave]").Click();

        Assert.Equal("text", cut.Find("input[data-test=ia-clave]").GetAttribute("type"));
    }

    // Diseño: solo se elige el fondo del modo que se está viendo (Matías: «al pedo que me muestre el del claro»).
    [Theory]
    [InlineData(Tema.Claro, "claro", "oscuro")]
    [InlineData(Tema.Oscuro, "oscuro", "claro")]
    public async Task Fondo_SoloMuestraElModoActivo(Tema tema, string visible, string oculto)
    {
        await _cfg.ActualizarAsync(c => c with { Tema = tema });
        var cut = Render<ConfiguracionPage>();
        cut.Find("[data-test=cat-diseno]").Click();

        Assert.Equal(9, cut.FindAll($"[data-test^=fondo-{visible}-]").Count);
        Assert.Empty(cut.FindAll($"[data-test^=fondo-{oculto}-]"));
        Assert.Contains($"modo {visible}", cut.Find("[data-test=fondo-modo]").TextContent);
    }

    [Fact]
    public async Task Fondo_SegunElSistema_SigueAlSistema()
    {
        await _cfg.ActualizarAsync(c => c with { Tema = Tema.Sistema });
        var cut = Render<ConfiguracionPage>();
        cut.Find("[data-test=cat-diseno]").Click();
        Assert.NotEmpty(cut.FindAll("[data-test^=fondo-claro-]"));

        await cut.InvokeAsync(() => _sistema.SimularCambio(true));

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("[data-test^=fondo-oscuro-]")));
        Assert.Empty(cut.FindAll("[data-test^=fondo-claro-]"));
    }

    [Fact]
    public void CambiarElTema_CambiaLosFondos()
    {
        var cut = Render<ConfiguracionPage>();
        cut.Find("[data-test=cat-diseno]").Click();

        cut.Find("[data-test=tema-oscuro]").Click();

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("[data-test^=fondo-oscuro-]")));
        Assert.Empty(cut.FindAll("[data-test^=fondo-claro-]"));
    }

    // Con una imagen propia los colores no se ven: se dice, en vez de dejar elegir algo que no cambia nada.
    [Fact]
    public async Task ConImagen_AvisaQueLosColoresNoSeVen()
    {
        var cut = Render<ConfiguracionPage>();
        cut.Find("[data-test=cat-diseno]").Click();
        Assert.Empty(cut.FindAll("[data-test=fondo-tapado]"));

        await _cfg.ActualizarAsync(c => c with { FondoImagen = "data:image/jpeg;base64,AAAA" });

        cut.WaitForAssertion(() => Assert.Contains("imagen", cut.Find("[data-test=fondo-tapado]").TextContent));
    }

    // Tanda C2
    [Fact]
    public void Ia_Conectada_MuestraLosCuatroUsos()
    {
        var cut = AbrirIa();
        Conectar(cut);

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-test=ia-usos]")));
        foreach (var uso in new[] { "mejorar-notas", "carga-rapida", "sugerir-pasos", "fechas-notas" })
            Assert.NotNull(cut.Find($"input[data-test=ia-uso-{uso}]"));
    }

    [Fact]
    public void Ia_PrenderUso_LoGuarda()
    {
        var cut = AbrirIa();
        Conectar(cut);
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-test=ia-usos]")));

        cut.Find("input[data-test=ia-uso-carga-rapida]").Change(true);

        cut.WaitForAssertion(() => Assert.True(Ia.UsoCargaRapida));
        Assert.True(Ia.UsoMejorarNotas);
    }

    [Fact]
    public void FormatoDeHora_12GuardaYVolverA24()
    {
        var cut = Render<ConfiguracionPage>();

        cut.Find("[data-test=formato-12]").Click();
        Assert.False(_cfg.Actual.Formato24h);

        cut.Find("[data-test=formato-24]").Click();
        Assert.True(_cfg.Actual.Formato24h);
    }

    [Fact]
    public void Pestanas_OcultarYReordenar()
    {
        var cut = Render<ConfiguracionPage>();
        cut.Find("[data-test=cat-pestanas]").Click();

        Assert.True(cut.Find("input[data-test=mostrar-inicio]").HasAttribute("disabled"));
        cut.Find("input[data-test=mostrar-calendario]").Change(false);
        Assert.Equal(["calendario"], _cfg.Actual.PestanasOcultas);

        cut.Find("[data-test=asa-recordatorios]").KeyDown(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Key = "ArrowDown" });
        Assert.Equal(["inicio", "calendario", "notas", "recordatorios", "etiquetas", "hoy", "constancia"], _cfg.Actual.OrdenPestanas);

        cut.Find("input[data-test=mostrar-calendario]").Change(true);
        Assert.Empty(_cfg.Actual.PestanasOcultas);
    }

    [Fact]
    public void LaVersionVaDebajoDeLasCategorias()
    {
        var cut = Render<ConfiguracionPage>();

        Assert.StartsWith("Versión", cut.Find(".columna-categorias > nav + [data-test=version-app]").TextContent.Trim());
    }

    private IRenderedComponent<ConfiguracionPage> Pestanas()
    {
        var cut = Render<ConfiguracionPage>();
        cut.Find("[data-test=cat-pestanas]").Click();
        return cut;
    }

    private static readonly string[] OrdenInicial = ["inicio", "calendario", "recordatorios", "notas", "etiquetas", "hoy", "constancia"];

    private void Tecla(IRenderedComponent<ConfiguracionPage> cut, string clave, string tecla) =>
        cut.Find($"[data-test=asa-{clave}]").KeyDown(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Key = tecla });

    [Fact]
    public void Pestanas_ActivaElArrastre()
    {
        Pestanas();
        _ordenar.VerifyInvoke("activar");
    }

    [Fact]
    public async Task Pestanas_Movido_GuardaElOrden()
    {
        var cut = Pestanas();
        var seccion = cut.FindComponent<Acordate.Components.Configuracion.SeccionPestanas>();

        await cut.InvokeAsync(() => seccion.Instance.MovidoAsync(0, 2));

        Assert.Equal(["inicio", "recordatorios", "notas", "calendario", "etiquetas", "hoy", "constancia"], _cfg.Actual.OrdenPestanas);
    }

    [Fact]
    public async Task Pestanas_Movido_MismoLugar_NoGuarda()
    {
        var cut = Pestanas();
        var seccion = cut.FindComponent<Acordate.Components.Configuracion.SeccionPestanas>();

        await cut.InvokeAsync(() => seccion.Instance.MovidoAsync(1, 1));

        Assert.Empty(_cfg.Actual.OrdenPestanas);
    }

    [Fact]
    public void Pestanas_InicioNoTieneAsa()
    {
        var cut = Pestanas();
        Assert.Empty(cut.FindAll("[data-test=asa-inicio]"));
        Assert.Empty(cut.FindAll("[data-test^=subir-], [data-test^=bajar-]"));
    }

    [Fact]
    public void Pestanas_Teclado_FlechaArriba_Mueve()
    {
        var cut = Pestanas();
        Tecla(cut, "notas", "ArrowUp");
        Assert.Equal(["inicio", "calendario", "notas", "recordatorios", "etiquetas", "hoy", "constancia"], _cfg.Actual.OrdenPestanas);
    }

    [Fact]
    public void Pestanas_Teclado_EnElBorde_NoHaceNada()
    {
        var cut = Pestanas();
        Tecla(cut, "calendario", "ArrowUp");
        Tecla(cut, "constancia", "ArrowDown");
        Assert.Empty(_cfg.Actual.OrdenPestanas);
    }
}
