using SyntheticEnterprise.Core.Generation;

namespace SyntheticEnterprise.Core.Tests;

/// <summary>
/// The index replaces list.Any / list.FirstOrDefault scans that made generation quadratic (bead DTEnvDiscovery-dtj58.2). It must answer
/// exactly what the scan answered: first element wins, and anything appended by other code is seen.
/// </summary>
public sealed class AppendOnlyKeyIndexTests
{
    private sealed record Item(string Id, string Tag);

    [Fact]
    public void Finds_Items_Already_In_The_List_And_Returns_The_First_Of_Duplicates()
    {
        var list = new List<Item> { new("a", "first"), new("b", "x"), new("a", "second") };
        var index = new AppendOnlyKeyIndex<Item>(i => i.Id);

        Assert.True(index.Contains(list, "a"));
        Assert.False(index.Contains(list, "c"));
        Assert.True(index.TryGetFirst(list, "a", out var found));
        Assert.Equal("first", found!.Tag);
    }

    [Fact]
    public void Sees_Items_Appended_By_Code_That_Does_Not_Use_The_Index()
    {
        var list = new List<Item>();
        var index = new AppendOnlyKeyIndex<Item>(i => i.Id);
        Assert.False(index.Contains(list, "late"));

        list.Add(new Item("late", "x"));

        Assert.True(index.Contains(list, "late"));
    }

    [Fact]
    public void Add_Appends_To_The_List_And_Is_Then_Found()
    {
        var list = new List<Item>();
        var index = new AppendOnlyKeyIndex<Item>(i => i.Id);

        index.Add(list, new Item("a", "x"));

        Assert.Single(list);
        Assert.True(index.Contains(list, "a"));
    }

    [Fact]
    public void Rebuilds_When_The_List_Shrinks()
    {
        var list = new List<Item> { new("a", "x"), new("b", "x") };
        var index = new AppendOnlyKeyIndex<Item>(i => i.Id);
        Assert.True(index.Contains(list, "b"));

        list.RemoveAt(1);

        Assert.False(index.Contains(list, "b"));
        Assert.True(index.Contains(list, "a"));
    }

    [Fact]
    public void Keeps_Lists_Apart()
    {
        var one = new List<Item> { new("a", "x") };
        var two = new List<Item>();
        var index = new AppendOnlyKeyIndex<Item>(i => i.Id);

        Assert.True(index.Contains(one, "a"));
        Assert.False(index.Contains(two, "a"));
    }
}
