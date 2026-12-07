using WatchLists.MVVM.Models;
using WatchLists.MVVM.ViewModels;
using Xunit;

namespace WatchList.Import.Tests;

public sealed class WatchListRowsTests
{
    [Fact]
    public void Create_WithMixedExpansion_PreservesHeadersAndOnlyExposesExpandedRows()
    {
        var title = new WatchItem { Title = "Example" };
        var hidden = new WatchItem { Title = "Hidden" };
        var unverified = new UnverifiedMuseItem(Guid.NewGuid(), "Pending", null, "", "", "", 1);
        var expanded = new WatchItemGroup("Watching");
        expanded.Items.Add(title);
        expanded.UnverifiedItems.Add(unverified);
        var collapsed = new WatchItemGroup("Later") { IsExpanded = false };
        collapsed.Items.Add(hidden);

        var rows = WatchListRows.Create([expanded, collapsed]);

        Assert.Equal(new object[] { expanded, title, unverified, collapsed }, rows);
        Assert.DoesNotContain(hidden, rows);
    }
}
