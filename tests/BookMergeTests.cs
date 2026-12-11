// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using WardensReckoning.World;

namespace WardensReckoning.Tests;

/// <summary>Step 55b, library Review 63a: the book shows repeated lines as one.</summary>
public class BookMergeTests
{
    static readonly ExportedWorld World = ExportedWorld.Read(Path.Combine(AppContext.BaseDirectory, "fixtures", "world-7"));

    [Fact]
    public void The_peoples_angered_by_one_dig_in_one_year_are_one_line()
    {
        var all = Book.Read(Book.FromExport(World), World.Years, null, false);
        var merged = Book.Merge(all, World);
        var digs = all.Where(e => e.What == "dig_angers").ToList();
        Assert.True(digs.Count > 1);
        // One line for each year and finder; every faction of the separate lines is in the merged one.
        var byYearAndFinder = digs.GroupBy(e => (e.Year, e.Text[e.Text.IndexOf(" are angered", StringComparison.Ordinal)..])).ToList();
        var mergedDigs = merged.Where(e => e.What == "dig_angers").ToList();
        Assert.Equal(byYearAndFinder.Count, mergedDigs.Count);
        foreach (var group in byYearAndFinder)
        {
            var line = mergedDigs.Single(e => e.Year == group.Key.Year && e.Text.EndsWith(group.Key.Item2, StringComparison.Ordinal));
            Assert.All(group.SelectMany(e => e.Factions), f => Assert.Contains(f, line.Factions));
            if (group.Count() <= 3)
                Assert.All(group, e => Assert.Contains(e.Text[..e.Text.IndexOf(" are angered", StringComparison.Ordinal)], line.Text));
            else
                Assert.Contains(" and " + (group.Count() - 2) + " others are angered", line.Text);
        }
        // Other kinds of repeated lines merge too, but no chronicle sentence is touched, and the newest still comes first.
        Assert.True(merged.Count(e => e.What != "dig_angers") <= all.Count(e => e.What != "dig_angers"));
        Assert.Equal(all.Where(e => e.Told != null), merged.Where(e => e.Told != null));
        Assert.True(merged.Zip(merged.Skip(1)).All(p => p.First.Year >= p.Second.Year));
    }

    [Fact]
    public void Chronicle_sentences_and_lines_about_different_things_are_not_merged()
    {
        var told = new BookEntry(5, "war", "the A fight", "In 5, the A fight.", new[] { 0 });
        var a = new BookEntry(5, "dig_angers", "the " + World.Factions[0].Name + " are angered that the X dig", null, new[] { 0, 2 });
        var b = new BookEntry(5, "dig_angers", "the " + World.Factions[1].Name + " are angered that the Y dig", null, new[] { 1, 3 });
        var c = new BookEntry(4, "dig_angers", "the " + World.Factions[1].Name + " are angered that the X dig", null, new[] { 1, 2 });
        var shown = new[] { told, told with { }, a, b, c };
        Assert.Equal(shown, Book.Merge(shown, World));
        // The same thing said of two peoples in one year: one line, in the first one's place.
        var d = new BookEntry(5, "dig_angers", "the " + World.Factions[1].Name + " are angered that the X dig", null, new[] { 1, 2 });
        var merged = Book.Merge(new[] { told, a, b, d }, World);
        Assert.Equal(3, merged.Count);
        Assert.Equal("The " + World.Factions[0].Name + " and the " + World.Factions[1].Name + " are angered that the X dig", merged[1].Shown);
        Assert.Equal(new[] { 0, 2, 1 }, merged[1].Factions);
        Assert.Same(b, merged[2]);
    }
}
