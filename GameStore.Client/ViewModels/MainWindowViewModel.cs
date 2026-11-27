using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GameStore.Client.Services.Session;

namespace GameStore.Client.ViewModels;

public sealed partial class MainWindowViewModel : ViewModelBase
{
    public MainWindowViewModel(INavigationService navigation, IUserSession session)
    {
        Navigation = navigation;
        Session = session;

        Session.PropertyChanged += OnSessionChanged;
    }

    public INavigationService Navigation { get; }

    public IUserSession Session { get; }

    public string UserCaption => Session.IsAuthenticated
        ? Session.Username ?? "Пользователь"
        : "Гость";

    /// <summary>Стартовая страница. Вызывается из App после создания окна.</summary>
    public Task InitializeAsync() => Navigation.ShowStoreAsync();

    [RelayCommand]
    private Task OpenStoreAsync() => Navigation.ShowStoreAsync();

    [RelayCommand]
    private Task OpenOrdersAsync() => Navigation.ShowOrdersAsync();

    [RelayCommand]
    private Task OpenUserAsync() => Navigation.ShowUserAsync();

    private void OnSessionChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(IUserSession.Username) or nameof(IUserSession.IsAuthenticated))
        {
            OnPropertyChanged(nameof(UserCaption));
        }
    }
}
