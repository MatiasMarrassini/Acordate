using Bunit;
using Microsoft.AspNetCore.Components;

namespace Acordate.Tests.Components;

/// <summary>Maneja el filtro por etiquetas (una lista con casillas que se abre con un botón).</summary>
internal static class FiltroUi
{
    public static void Tildar<T>(IRenderedComponent<T> cut, string nombre) where T : IComponent
    {
        if (cut.FindAll("[data-test=panel-filtro-etiquetas]").Count == 0) cut.Find("[data-test=abrir-filtro-etiquetas]").Click();
        cut.Find($"input[data-test='filtro-tag-{nombre}']").Change(true);
    }

    public static void Modo<T>(IRenderedComponent<T> cut, string modo) where T : IComponent
    {
        if (cut.FindAll("[data-test=panel-filtro-etiquetas]").Count == 0) cut.Find("[data-test=abrir-filtro-etiquetas]").Click();
        cut.Find($"[data-test=filtro-{modo}]").Click();
    }
}
