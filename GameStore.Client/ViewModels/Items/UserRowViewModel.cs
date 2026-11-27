using GameStore.Contracts.Users;

namespace GameStore.Client.ViewModels.Items;

/// <summary>Строка списка пользователей (время показываем в локальной зоне).</summary>
public sealed class UserRowViewModel
{
    public UserRowViewModel(UserDto user)
    {
        User = user;
    }

    public UserDto User { get; }

    public string Username => User.Username;

    public DateTime CreatedAtLocal => User.CreatedAtUtc.ToLocalTime();
}
