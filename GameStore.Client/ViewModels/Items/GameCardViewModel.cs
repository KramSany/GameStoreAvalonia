using System.Windows.Input;
using GameStore.Contracts.Games;

namespace GameStore.Client.ViewModels.Items;

/// <summary>Строка каталога. Команда покупки приходит со страницы — так шаблон не зависит от родителя.</summary>
public sealed class GameCardViewModel
{
    public GameCardViewModel(GameDto game, ICommand buyCommand)
    {
        Game = game;
        BuyCommand = buyCommand;
    }

    public GameDto Game { get; }

    public ICommand BuyCommand { get; }

    public string Name => Game.Name;

    public string Genre => Game.Genre;

    public decimal Price => Game.Price;
}
