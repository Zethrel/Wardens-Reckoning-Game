// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using WardensReckoning.Colony;

namespace WardensReckoning.Tests;

/// <summary>
/// Step 46b (the maintainer, 6 Dec 2026): a colonist's card in tabs, its Skills tab one short line a skill. The short
/// line keeps the rank, the pace and how they feel about it, and every real skill line can be made short.
/// </summary>
public class InspectorTabsTests
{
    [Theory]
    [InlineData("Novice, works at 70% of the usual pace; enjoys it", "Novice · 70% · enjoys")]
    [InlineData("Untrained, works at 61% of the usual pace", "Untrained · 61%")]
    [InlineData("Adept, works at 118% of the usual pace; dislikes it", "Adept · 118% · dislikes")]
    [InlineData("something else", "something else")]
    public void A_skill_line_is_made_short(string text, string expected) => Assert.Equal(expected, Inspect.ShortSkill(text));

    [Fact]
    public void Every_skill_line_of_a_real_card_is_made_short()
    {
        var colony = FreeTimeTests.Found(9);
        foreach (var worker in colony.Work!.Workers)
            foreach (var line in Inspect.Card(colony, worker.Id).Skills.Where(l => l.Label != "Interests"))
            {
                string shortened = Inspect.ShortSkill(line.Text);
                Assert.NotEqual(line.Text, shortened);
                Assert.Contains("%", shortened);
            }
    }

    [Theory]
    [InlineData("fetch water for the founders' barrel at (126, 128)", "fetch water for the founders' barrel")]
    [InlineData("walking to (12, 40)", "walking")]
    [InlineData("between jobs, pottering about (on the way)", "between jobs, pottering about (on the way)")]
    [InlineData("build a timber wall at (120, 120): waiting for timber", "build a timber wall: waiting for timber")]
    public void A_task_is_made_short_without_its_places(string doing, string expected) => Assert.Equal(expected, Inspect.ShortTask(doing));
}
