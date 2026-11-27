using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GameStore.Client.Services;
using GameStore.Client.Services.Session;
using GameStore.Client.ViewModels.Items;
using GameStore.Contracts.Users;

namespace GameStore.Client.ViewModels.Pages;

/// <summary>Вход, регистрация и список пользователей (без паролей — их не отдаёт и API).</summary>
public sealed partial class UserPageViewModel : PageViewModelBase
{
    private readonly IUserApiClient _userApiClient;
    private readonly IUserSession _session;

    [ObservableProperty]
    private string _username = string.Empty;

    [ObservableProperty]
    private string _password = string.Empty;

    [ObservableProperty]
    private string? _statusMessage;

    public UserPageViewModel(IUserApiClient userApiClient, IUserSession session)
    {
        _userApiClient = userApiClient;
        _session = session;
        _session.PropertyChanged += OnSessionChanged;
    }

    public override string Title => "Аккаунт";

    public ObservableCollection<UserRowViewModel> Users { get; } = new();

    public bool IsAuthenticated => _session.IsAuthenticated;

    public bool IsGuest => !_session.IsAuthenticated;

    public bool HasStatusMessage => !string.IsNullOrWhiteSpace(StatusMessage);

    partial void OnStatusMessageChanged(string? value) => OnPropertyChanged(nameof(HasStatusMessage));

    public string CurrentUserCaption => _session.IsAuthenticated
        ? $"Вы вошли как {_session.Username}"
        : "Вы не вошли в систему";

    public override Task LoadAsync(CancellationToken ct = default) => RunGuardedAsync(async () =>
    {
        var users = await _userApiClient.GetUsersAsync(ct: ct);

        Users.Clear();
        foreach (var user in users.Items)
        {
            Users.Add(new UserRowViewModel(user));
        }
    });

    [RelayCommand]
    private Task LoginAsync() => RunGuardedAsync(async () =>
    {
        if (!ValidateCredentials(out var validationError))
        {
            StatusMessage = validationError;
            return;
        }

        var result = await _userApiClient.LoginAsync(Username.Trim(), Password);
        _session.SignIn(result.UserId, result.Username);

        Password = string.Empty;
        StatusMessage = $"Добро пожаловать, {result.Username}!";
    });

    [RelayCommand]
    private Task RegisterAsync() => RunGuardedAsync(async () =>
    {
        if (!ValidateCredentials(out var validationError))
        {
            StatusMessage = validationError;
            return;
        }

        var user = await _userApiClient.RegisterAsync(Username.Trim(), Password);
        _session.SignIn(user.Id, user.Username);

        Password = string.Empty;
        StatusMessage = $"Аккаунт «{user.Username}» создан, вы вошли в систему.";
        await LoadAsync();
    });

    [RelayCommand]
    private void Logout()
    {
        _session.SignOut();
        StatusMessage = "Вы вышли из аккаунта.";
    }

    private bool ValidateCredentials(out string error)
    {
        error = string.Empty;

        if (Username.Trim().Length < 3)
        {
            error = "Имя пользователя — минимум 3 символа.";
            return false;
        }

        if (Password.Length < 6)
        {
            error = "Пароль — минимум 6 символов.";
            return false;
        }

        return true;
    }

    private void OnSessionChanged(object? sender, PropertyChangedEventArgs e)
    {
        OnPropertyChanged(nameof(IsAuthenticated));
        OnPropertyChanged(nameof(IsGuest));
        OnPropertyChanged(nameof(CurrentUserCaption));
    }
}
