// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using WardensReckoning.Colony;

namespace WardensReckoning.Tests;

/// <summary>For the expedition tests (step 54): a party leaving its site walks to the edge first.</summary>
static class WalkingOff
{
    /// <summary>Runs the colony until expedition `e`'s party has walked off its site's map (four hours at most).</summary>
    public static void Off(Colony.Colony colony, Expedition e)
    {
        for (int m = 0; m < 4 * 60 && colony.VisitOf(e.Id) != null; m++)
            colony.Run(Calendar.TicksPerMinute);
        Assert.Null(colony.VisitOf(e.Id));
    }
}
