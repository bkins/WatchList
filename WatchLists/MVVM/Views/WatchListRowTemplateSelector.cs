using WatchLists.MVVM.Models;
using WatchLists.MVVM.ViewModels;

namespace WatchLists.MVVM.Views;

public sealed class WatchListRowTemplateSelector : DataTemplateSelector
{
    public DataTemplate CategoryTemplate { get; set; } = null!;
    public DataTemplate WatchItemTemplate { get; set; } = null!;
    public DataTemplate UnverifiedTemplate { get; set; } = null!;

    protected override DataTemplate OnSelectTemplate(object item, BindableObject container)
    {
        return item switch
        {
            WatchItemGroup   => CategoryTemplate
          , WatchItem        => WatchItemTemplate
          , UnverifiedMuseItem => UnverifiedTemplate
          , _ => throw new ArgumentException("Unsupported WatchList row.", nameof(item))
        };
    }
}
