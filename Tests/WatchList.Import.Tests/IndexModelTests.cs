extern alias WatchListWeb;

using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;
using BrowseTitle = WatchListWeb::WatchList.Web.BrowseTitle;
using CloudBrowseState = WatchListWeb::WatchList.Web.CloudBrowseState;
using ICloudBrowseFeed = WatchListWeb::WatchList.Web.ICloudBrowseFeed;
using IndexModel = WatchListWeb::WatchList.Web.Pages.IndexModel;
using WebWatchItem = WatchListWeb::WatchLists.MVVM.Models.WatchItem;
using WebRecommendation = WatchListWeb::WatchLists.Services.MuseImport.MovieRecommendation;
using WatchListReader = WatchListWeb::WatchList.Web.WatchListReader;

namespace WatchList.Import.Tests;

public sealed class IndexModelTests
{
    [Fact]
    public void OnGet_WithCloudTitles_FiltersTheCloudSnapshot()
    {
        var feed = new Mock<ICloudBrowseFeed>();
        feed.SetupGet(source => source.State).Returns(new CloudBrowseState(
            [new BrowseTitle(new WebWatchItem { Title = "Severance", Category = "Shows", IsWatched = true }, [new WebRecommendation { DescriptionsJson = "[\"Workplace mystery\"]" }])
           , new BrowseTitle(new WebWatchItem { Title = "El Camino", Category = "Movies" }, [])], "Showing the synced list."));
        var model = new IndexModel(new WatchListReader("unused.db"), feed.Object, NullLogger<IndexModel>.Instance);

        model.OnGet("mystery", "Shows", watched: true);

        Assert.Equal(2, model.ListCount);
        Assert.Equal(1, model.WatchedCount);
        Assert.Equal(1, model.CategoryCounts["Shows"]);
        Assert.Equal("Severance", Assert.Single(model.Titles).Title);
        Assert.Equal("Showing the synced list.", model.Freshness);
    }

    [Fact]
    public void OnGet_WithEmptyCloudSnapshot_KeepsTheCloudListEmpty()
    {
        var feed = new Mock<ICloudBrowseFeed>();
        feed.SetupGet(source => source.State).Returns(new CloudBrowseState([], "Showing the synced list."));
        var model = new IndexModel(new WatchListReader("unused.db"), feed.Object, NullLogger<IndexModel>.Instance);

        model.OnGet(null, null, watched: false);

        Assert.Equal(0, model.ListCount);
        Assert.Empty(model.Titles);
        Assert.False(model.Unavailable);
    }
}
