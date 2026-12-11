// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using Godot;
using WardensReckoning.Colony;
using WardensReckoning.World;

namespace WardensReckoning.UI;

// The music's view of the colony screen (step 56): what the player is following, and the debug-only test menu
// (library Review 64 H12).
public partial class ColonyScreen
{
    /// <summary>What the music follows (H6): the party whose site is shown, or the party picked on the open world map
    /// while it is out on the world map; null for the colony at home.</summary>
    internal CaravanId? MusicFocus => worldMap != null && selectedParty is CaravanId picked
        && Home.Work!.Expeditions.Any(e => e.Id == picked && e.OffTheMap) ? picked : visit;

    /// <summary>Whether a party is within sight of a ruin, or of a route between two settlements, that the colony knows
    /// (H7: the old-road track must not give away what is hidden).</summary>
    internal bool NearKnownRoadOrRuin(CaravanId party)
    {
        if (Home.Work!.Expeditions.FirstOrDefault(e => e.Id == party)?.Cell is not { } cell
            || Home.World is not WardensReckoning.Sim.Game world)
            return false;
        int radius = Home.Content!.ExpeditionSight;
        for (int i = 0; i < world.World.Towns.Count; i++)
        {
            var town = world.World.Towns[i];
            if (Math.Abs(town.X - cell.X) <= radius && Math.Abs(town.Y - cell.Y) <= radius &&
                Home.Knowledge.KnowsTown(i) && world.World.Town(i, world.Year) is { Ruined: true })
                return true;
        }
        // An exported route can qualify only if both of its settlements are visible to the colony.
        if (world.World.Data["routes"] is System.Text.Json.Nodes.JsonArray routes)
            foreach (var route in routes)
            {
                if (route?["a"]?.GetValue<int>() is not int a || route["b"]?.GetValue<int>() is not int b ||
                    !Home.Knowledge.KnowsTown(a) || !Home.Knowledge.KnowsTown(b) ||
                    route["cells"] is not System.Text.Json.Nodes.JsonArray cells)
                    continue;
                foreach (var point in cells)
                    if (point is System.Text.Json.Nodes.JsonArray { Count: 2 } xy &&
                        xy[0]?.GetValue<int>() is int x && xy[1]?.GetValue<int>() is int y &&
                        Math.Abs(x - cell.X) <= radius && Math.Abs(y - cell.Y) <= radius)
                        return true;
            }
        return false;
    }

    // The "Music test" menu on the bar, only in debug builds (H12): play any track, test the combat loop (which holds
    // play at ×1 while it plays, as combat will), pretend a caravan arrived, or skip the quiet gap.
    void AddMusicTestMenu(FlowContainer row)
    {
        const int Combat = Soundtrack.Combat, WelcomeTest = 12, SkipGap = 13, CombatRevision = 14, Silent = 15;
        var music = main.Music!;
        var popup = MenuOnBar(row, "Music test", "Preview soundtrack cues and simulate engagement").GetPopup();
        for (int i = 0; i < Combat; i++)
            popup.AddItem(Soundtrack.Tracks[i].Title, i);
        popup.AddSeparator();
        popup.AddCheckItem("Stand the Line (test combat at 1x)", Combat);
        if (music.HasCombatRevision)
            popup.AddCheckItem("Combat revision (test combat at 1x)", CombatRevision);
        popup.AddCheckItem("No combat music (test combat at 1x)", Silent);
        popup.AddItem("Simulate caravan arrival", WelcomeTest);
        popup.AddItem("Skip current music gap", SkipGap);
        popup.AboutToPopup += () =>
        {
            popup.SetItemChecked(popup.GetItemIndex(Silent), music.PreviewMode == CombatMusicPreview.Silent);
            popup.SetItemChecked(popup.GetItemIndex(Combat), music.PreviewMode == CombatMusicPreview.Approved);
            if (music.HasCombatRevision)
                popup.SetItemChecked(popup.GetItemIndex(CombatRevision), music.PreviewMode == CombatMusicPreview.Revision);
        };
        popup.IdPressed += id =>
        {
            switch (id)
            {
                case Combat:
                case CombatRevision:
                case Silent:
                    var mode = id switch
                    {
                        Combat => CombatMusicPreview.Approved,
                        CombatRevision => CombatMusicPreview.Revision,
                        _ => CombatMusicPreview.Silent,
                    };
                    music.PreviewMode = music.PreviewMode == mode ? CombatMusicPreview.Off : mode;
                    if (music.CombatPreview && session.Speed != Speed.Paused)
                        SetSpeed(Speed.X1);
                    else
                        ShowSpeed();
                    break;
                case WelcomeTest:
                    music.PreviewWelcome();
                    break;
                case SkipGap:
                    music.SkipGap();
                    break;
                default:
                    music.Preview((int)id);
                    break;
            }
        };
    }
}
