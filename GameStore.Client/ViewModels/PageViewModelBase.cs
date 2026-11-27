using System.Net.Http;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GameStore.Client.Services;

namespace GameStore.Client.ViewModels;

/// <summary>
/// Базовая страница: состояние загрузки и текст ошибки вместо молчаливого проглатывания исключений.
/// </summary>
public abstract partial class PageViewModelBase : ViewModelBase
{
    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private string? _errorMessage;

    public abstract string Title { get; }

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    public virtual Task LoadAsync(CancellationToken ct = default) => Task.CompletedTask;

    [RelayCommand]
    private Task RefreshAsync() => LoadAsync();

    partial void OnErrorMessageChanged(string? value) => OnPropertyChanged(nameof(HasError));

    protected async Task RunGuardedAsync(Func<Task> action)
    {
        IsBusy = true;
        ErrorMessage = null;

        try
        {
            await action();
        }
        catch (ApiException exception)
        {
            ErrorMessage = exception.Message;
        }
        catch (HttpRequestException)
        {
            ErrorMessage = "Не удалось связаться с сервером. Запущен ли GameStore.API?";
        }
        catch (TaskCanceledException)
        {
            ErrorMessage = "Сервер не ответил вовремя. Попробуйте ещё раз.";
        }
        catch (Exception exception)
        {
            ErrorMessage = $"Непредвиденная ошибка: {exception.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }
}
