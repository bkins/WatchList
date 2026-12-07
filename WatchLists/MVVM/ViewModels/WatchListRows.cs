namespace WatchLists.MVVM.ViewModels;

public static class WatchListRows
{
    public static IReadOnlyList<object> Create(IEnumerable<WatchItemGroup> groups)
    {
        var rows = new List<object>();
        foreach (var group in groups)
        {
            rows.Add(group);
            if (!group.IsExpanded)
                continue;

            rows.AddRange(group.Items);
            rows.AddRange(group.UnverifiedItems);
        }

        return rows;
    }
}
