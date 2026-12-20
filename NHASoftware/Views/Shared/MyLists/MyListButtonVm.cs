namespace NHA.Website.Software.Views.Shared.MyLists;

public record MyListButtonVm(int ItemId, MyListType Type, bool? IsSaved = null, string? ItemName = null);

public enum MyListType
{
    Anime,
    Game
}