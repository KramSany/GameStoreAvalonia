using System;
using System.Diagnostics.CodeAnalysis;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using GameStore.Client.ViewModels;

namespace GameStore.Client;

/// <summary>
/// Сопоставляет ViewModel и View по имени типа внутри сборки клиента:
/// GameStore.Client.ViewModels.Pages.StorePageViewModel -> GameStore.Client.Views.Pages.StorePageView.
/// </summary>
[RequiresUnreferencedCode(
    "ViewLocator использует рефлексию по типам; при trimming нужны явные DataTemplate.",
    Url = "https://docs.avaloniaui.net/docs/concepts/view-locator")]
public class ViewLocator : IDataTemplate
{
    public Control? Build(object? param)
    {
        if (param is null)
        {
            return null;
        }

        var viewType = ResolveViewType(param.GetType());

        if (viewType is null)
        {
            return new TextBlock { Text = $"Не найдено представление для {param.GetType().Name}" };
        }

        return (Control)Activator.CreateInstance(viewType)!;
    }

    public bool Match(object? data) => data is ViewModelBase;

    private static Type? ResolveViewType(Type viewModelType)
    {
        var viewName = viewModelType.FullName!
            .Replace(".ViewModels", ".Views", StringComparison.Ordinal)
            .Replace("ViewModel", "View", StringComparison.Ordinal);

        return viewModelType.Assembly.GetType(viewName);
    }
}
