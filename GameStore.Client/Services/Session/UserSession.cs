using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace GameStore.Client.Services.Session;

/// <summary>Текущий пользователь приложения. Живёт всё время работы клиента.</summary>
public interface IUserSession : INotifyPropertyChanged
{
    int? UserId { get; }

    string? Username { get; }

    bool IsAuthenticated { get; }

    void SignIn(int userId, string username);

    void SignOut();
}

public sealed class UserSession : IUserSession
{
    private int? _userId;
    private string? _username;

    public event PropertyChangedEventHandler? PropertyChanged;

    public int? UserId
    {
        get => _userId;
        private set => SetField(ref _userId, value);
    }

    public string? Username
    {
        get => _username;
        private set => SetField(ref _username, value);
    }

    public bool IsAuthenticated => UserId.HasValue;

    public void SignIn(int userId, string username)
    {
        UserId = userId;
        Username = username;
        Raise(nameof(IsAuthenticated));
    }

    public void SignOut()
    {
        UserId = null;
        Username = null;
        Raise(nameof(IsAuthenticated));
    }

    private void SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return;
        }

        field = value;
        Raise(propertyName);
    }

    private void Raise(string? propertyName) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
