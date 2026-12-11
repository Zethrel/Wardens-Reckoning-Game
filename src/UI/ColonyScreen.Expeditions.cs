// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using Godot;
using WardensReckoning.Colony;

namespace WardensReckoning.UI;

/// <summary>
/// The Expeditions panel (step 44b1, library Review 60; Alt+E, or the bar's Colony menu). Another of ColonyScreen's
/// management panels (ColonyScreen.Manage.cs).
///
/// - **Under way:** each expedition, where it is (packing, gathering, leaving by an edge, away, coming back), who is
///   in it and where it heads; Call off (before it leaves) or Call back (once it has).
/// - **A new expedition:** the meeting place; who goes (anyone not in another expedition: one up to everyone, E8);
///   where it heads, picked on the world map; the days to spare and daylight-only travel; the rations and water it
///   takes, with "Enough for the journey" filling them in from the estimate. It says how many kilograms that is of
///   what the party can carry (35 kg each). Plan asks the colony (Work.PlanExpedition), which checks it all.
///
/// Typing in the number boxes does not draw the panel again (that would take the box from under the cursor): the
/// weight line beside them follows on its own.
/// </summary>
public partial class ColonyScreen
{
    long? expeditionPlace;                         // the meeting place picked (its building number)
    readonly HashSet<long> expeditionMembers = new();
    (int X, int Y)? expeditionDestination;
    int expeditionMargin = 2;
    bool expeditionDaylight = true;
    int expeditionRations, expeditionWater;
    string expeditionName = "";                    // the name given in the planner (step 49), or none
    CaravanId? renaming;                           // the expedition whose name is being changed (step 49)

    void BuildExpeditions(VBoxContainer column)
    {
        Head(column, "Expeditions", "Plan a party: who goes, where it heads, and what it takes.", "Alt+E");
        var work = Home.Work!;
        column.CustomMinimumSize = new Vector2(560, 0);

        // ---- Under way.
        column.AddChild(Ledger.Heading("Under way"));
        if (work.Expeditions.Count == 0)
            column.AddChild(Words("None", 14, Ledger.Faded));
        // Everyone, wherever they are: at home, on the road, or at a site (step 44c2b).
        var everyone = work.Workers.Concat(work.Away).Concat(Home.Visits.Values.SelectMany(v => v.Work!.Workers)).ToDictionary(w => w.Id.Value);
        foreach (var e in work.Expeditions)
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 12);
            var words = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            words.AddChild(Words(e.Name + " · " + StageWords(e), 14));
            words.AddChild(Words(string.Join(", ", e.Members.Select(m => everyone.TryGetValue(m.Value, out var w) ? w.Name : "?"))
                                 + " · heading for (" + e.Destination.X + ", " + e.Destination.Y + ")", 12, Ledger.Faded));
            row.AddChild(words);
            var id = e.Id;
            bool gone = e.Stage is ExpeditionStage.Leaving || e.OffTheMap;
            // Renaming (step 49, library Review 61 X3): the name becomes a box to type in, then Rename.
            if (renaming == id)
            {
                var edit = new LineEdit { Text = e.Name, MaxLength = Work.NameLength, CustomMinimumSize = new Vector2(180, 0),
                                          SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
                void Done(string text)
                {
                    if (work.Rename(id, text) is string why)
                    {
                        Status(why, true);
                        return;
                    }
                    renaming = null;
                    ShowManage();
                }
                edit.TextSubmitted += Done;
                var ok = new Button { Text = "Rename", SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
                ok.Pressed += () => Done(edit.Text);
                row.AddChild(edit);
                row.AddChild(ok);
                edit.CallDeferred(Control.MethodName.GrabFocus);
            }
            else
            {
                var rename = new Button { Text = "Rename", SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, TooltipText = "Give it a name of your own" };
                rename.Pressed += () => { renaming = id; ShowManage(); };
                row.AddChild(rename);
            }
            // Sending on (step 49, Review 61 X2): out on the world map, to another cell without coming home first.
            if (e.OffTheMap && e.Way.Count > 0)
            {
                var on = new Button { Text = "Send on\u2026", SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
                                      TooltipText = "Pick another cell on the world map for it to go on to, without coming home first" };
                on.Pressed += () => PickSendOn(id);
                row.AddChild(on);
            }
            var call = new Button
            {
                Text = gone ? "Call back" : "Call off", Disabled = e.Stage is ExpeditionStage.Back or ExpeditionStage.Homeward,
                TooltipText = gone ? "They come back to the meeting place and put down what they carry"
                                   : "The members are free at once; what was packed goes back to the stores",
                SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            };
            call.Pressed += () => Status(work.CallBack(id) ?? (gone ? e.Name + " is called back." : e.Name + " is called off."));
            row.AddChild(call);
            column.AddChild(row);
        }
        column.AddChild(new HSeparator());

        // ---- The journal (step 44b3): what happened to the expeditions, newest first; it scrolls.
        column.AddChild(Ledger.Heading("Journal"));
        // The whole journal, in the book (step 55, library Review 63 G3): on the world map, at the Journal tab.
        var read = new Button { Text = "Read the journal", TooltipText = "Every entry, with a filter by expedition, in the book (B on the world map)" };
        read.Pressed += () => { OpenWorldMap(); worldMap?.OpenBook(BookPanel.Tab.Journal); };
        column.AddChild(read);
        if (work.Journal.Count == 0)
            column.AddChild(Words("Nothing yet", 14, Ledger.Faded));
        else
        {
            var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
                                               CustomMinimumSize = new Vector2(0, Math.Min(work.Journal.Count, 6) * 34) };
            var entries = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            entries.AddThemeConstantOverride("separation", 4);
            foreach (var entry in work.Journal.Reverse())
            {
                var line = new VBoxContainer();
                line.AddThemeConstantOverride("separation", 0);
                line.AddChild(Words(Home.Shown(new Moment(entry.Tick)), 12, Ledger.Faded));
                line.AddChild(Words(entry.Expedition + " " + entry.Text, 13));
                entries.AddChild(line);
            }
            scroll.AddChild(entries);
            column.AddChild(scroll);
        }
        column.AddChild(new HSeparator());

        // ---- A new expedition.
        column.AddChild(Ledger.Heading("A new expedition"));
        if (visit != null)
        {
            // Planned at home (step 44c2b): its members, meeting place and supplies are home's.
            column.AddChild(Words("Plan new expeditions at home.", 14, Ledger.Faded));
            StatusLine(column);
            return;
        }
        if (Home.Site == null || Home.World == null)
        {
            column.AddChild(Words("This colony has no world to set out into.", 14, Ledger.Faded));
            StatusLine(column);
            return;
        }
        if (work.MeetingPlaces.Count == 0)
        {
            column.AddChild(Words("Mark a meeting place first: Build (B), Zones, Meeting place.", 14, Ledger.Faded));
            StatusLine(column);
            return;
        }
        if (expeditionPlace is not long chosen || work.MeetingPlaces.All(m => m.Id.Value != chosen))
            expeditionPlace = work.MeetingPlaces.First().Id.Value;
        var grid = new GridContainer { Columns = 2 };
        grid.AddThemeConstantOverride("h_separation", 16);
        grid.AddThemeConstantOverride("v_separation", 8);
        column.AddChild(grid);

        // Its name (step 49, library Review 61 X3): optional.
        grid.AddChild(Words("Name", 14));
        var nameEdit = new LineEdit { Text = expeditionName, MaxLength = Work.NameLength, PlaceholderText = "Expedition N (optional)",
                                      CustomMinimumSize = new Vector2(220, 0) };
        nameEdit.TextChanged += text => expeditionName = text;
        grid.AddChild(nameEdit);

        // Where they gather.
        grid.AddChild(Words("Meeting place", 14));
        var places = new OptionButton();
        foreach (var m in work.MeetingPlaces)
        {
            places.AddItem(m.Name);
            if (m.Id.Value == expeditionPlace)
                places.Selected = places.ItemCount - 1;
        }
        places.ItemSelected += index => expeditionPlace = work.MeetingPlaces.ElementAt((int)index).Id.Value;
        grid.AddChild(places);

        // Who goes: anyone not already in an expedition.
        grid.AddChild(Words("Who goes", 14));
        var who = new HFlowContainer();
        who.AddThemeConstantOverride("h_separation", 12);
        expeditionMembers.RemoveWhere(id => work.Workers.All(w => w.Id.Value != id || w.Expedition != null));
        foreach (var w in work.Workers.Where(w => w.Expedition == null))
        {
            long id = w.Id.Value;
            var box = new CheckBox { Text = w.Name, ButtonPressed = expeditionMembers.Contains(id) };
            box.Toggled += on =>
            {
                if (on)
                    expeditionMembers.Add(id);
                else
                    expeditionMembers.Remove(id);
                ShowManage();                  // the estimate and the weight change with the party
            };
            who.AddChild(box);
        }
        grid.AddChild(who);

        // Where it heads: a cell picked on the world map.
        grid.AddChild(Words("Heading for", 14));
        var where = new HBoxContainer();
        where.AddThemeConstantOverride("separation", 12);
        var pick = new Button { Text = expeditionDestination == null ? "Pick on the world map" : "Pick again",
                                TooltipText = "The world map opens: click the cell the expedition heads for" };
        pick.Pressed += () => OpenWorldMap(cell =>
        {
            expeditionDestination = cell;
            ShowManage();
        });
        where.AddChild(pick);
        int? days = expeditionDestination is var (dx, dy) ? work.DaysFor((dx, dy), 0) : null;
        where.AddChild(Words(expeditionDestination is var (px, py)
            ? "(" + px + ", " + py + "): to the " + work.EdgeFor((px, py)) + (days is int d ? ", about " + d + (d == 1 ? " day" : " days") + " there and back" : "")
            : "nowhere yet", 13, expeditionDestination == null ? Ledger.Faded : Ledger.Parchment));
        grid.AddChild(where);

        // Days to spare, and daylight only.
        grid.AddChild(Words("Days to spare", 14));
        var margin = new SpinBox { MinValue = 0, MaxValue = 30, Step = 1, Value = expeditionMargin,
                                   TooltipText = "Food and water for this many days more than the journey needs" };
        margin.ValueChanged += v => expeditionMargin = (int)v;
        grid.AddChild(margin);
        grid.AddChild(Words("Travel", 14));
        var daylight = new CheckBox { Text = expeditionDaylight ? "By daylight only (camp at night)" : "Day and night, as they tire",
                                      ButtonPressed = expeditionDaylight };
        daylight.Toggled += on =>
        {
            expeditionDaylight = on;
            daylight.Text = on ? "By daylight only (camp at night)" : "Day and night, as they tire";
        };
        grid.AddChild(daylight);

        // What they take, and how heavy it is.
        grid.AddChild(Words("Rations", 14));
        var rations = new SpinBox { MinValue = 0, MaxValue = 999, Step = 1, Value = expeditionRations,
                                    TooltipText = work.RationsPerDay + " a day for each person" };
        grid.AddChild(rations);
        grid.AddChild(Words("Water (litres)", 14));
        var water = new SpinBox { MinValue = 0, MaxValue = 999, Step = 1, Value = expeditionWater,
                                  TooltipText = work.WaterPerDay + " litres a day for each person" };
        grid.AddChild(water);
        var weight = Words("", 13, Ledger.Faded);
        void Weigh()
        {
            double kg = work.Kilograms(new Dictionary<string, int> { ["ration"] = expeditionRations, ["water"] = expeditionWater });
            double most = expeditionMembers.Count * Home.Content!.ExpeditionCarryKg;
            weight.Text = Math.Round(kg, 1) + " kg of the " + most + " kg the party can carry (" + Home.Content.ExpeditionCarryKg + " kg each)";
            weight.AddThemeColorOverride("font_color", kg > most ? Ledger.Warning : Ledger.Faded);
        }
        rations.ValueChanged += v => { expeditionRations = (int)v; Weigh(); };
        water.ValueChanged += v => { expeditionWater = (int)v; Weigh(); };
        Weigh();
        var enough = new Button { Text = "Enough for the journey", Disabled = days == null || expeditionMembers.Count == 0,
                                  TooltipText = "The journey's days and the days to spare, for everyone going" };
        enough.Pressed += () =>
        {
            int all = (days ?? 0) + expeditionMargin;
            expeditionRations = all * expeditionMembers.Count * work.RationsPerDay;
            expeditionWater = all * expeditionMembers.Count * work.WaterPerDay;
            ShowManage();
        };
        var supplyRow = new HBoxContainer();
        supplyRow.AddThemeConstantOverride("separation", 12);
        supplyRow.AddChild(enough);
        supplyRow.AddChild(weight);
        column.AddChild(supplyRow);

        // Plan.
        var plan = Ledger.Chosen(new Button { Text = "Plan the expedition", CustomMinimumSize = new Vector2(200, 32),
                                              SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd });
        plan.Pressed += () =>
        {
            if (expeditionDestination is not var (tx, ty))
            {
                Status("Pick where it heads first.", true);
                return;
            }
            var supplies = new Dictionary<string, int> { ["ration"] = expeditionRations, ["water"] = expeditionWater };
            var (made, why) = work.PlanExpedition(expeditionMembers.Select(id => new ColonistId(id)).ToList(), (tx, ty),
                                                  supplies, expeditionMargin, expeditionDaylight, new BuildingId(expeditionPlace!.Value), expeditionName);
            if (made == null)
            {
                Status(why!, true);
                return;
            }
            expeditionMembers.Clear();
            expeditionDestination = null;
            expeditionName = "";
            Status(made.Name + " is planned: its supplies are being carried to the meeting place.");
        };
        column.AddChild(plan);
        StatusLine(column);
    }

    // On the world map: "on the way, at (54, 55), 3 of 9 cells, camping".
    string OnTheRoad(Expedition e, string going) =>
        e.Way.Count == 0 ? going + " (no world map to travel)"
        : going + ", at (" + e.Way[e.At].X + ", " + e.Way[e.At].Y + "), " + e.At + " of " + (e.Way.Count - 1) + " cells"
          + (e.Left is long left && e.PlannedDays > 0 ? ", day " + ((Home.Now.Tick - left) / Calendar.TicksPerDay + 1) + " of " + e.PlannedDays : "")
          + (e.Camping ? ", camping" : "");

    // Where an expedition is, in a few words.
    string StageWords(Expedition e)
    {
        string place = Home.Work!.MeetingPlaces.FirstOrDefault(m => m.Id == e.MeetingPlace)?.Name ?? "the meeting place";
        if (e.WalkingOut != null)
            return "walking off its site to the edge, then " + (e.Stage == ExpeditionStage.Homeward ? "home" : "on to (" + e.Destination.X + ", " + e.Destination.Y + ")");
        return e.Stage switch
        {
            ExpeditionStage.Packing => "packing at " + place + " (" + string.Join(", ", e.Supplies.Select(s =>
                Home.Content!.Goods[s.Key].Name + " " + Home.Stocks[e.Pack].Count(s.Key) + " of " + s.Value)) + ")",
            ExpeditionStage.Gathering => "gathering at " + place,
            ExpeditionStage.Leaving => "leaving by the " + e.Edge + " edge",
            ExpeditionStage.Away => OnTheRoad(e, "on the way"),
            ExpeditionStage.There => Home.VisitOf(e.Id) != null
                ? "at its site, (" + e.Destination.X + ", " + e.Destination.Y + "): see it with the maps button on the bar"
                : "there, at (" + e.Destination.X + ", " + e.Destination.Y + "), waiting on the world map",
            ExpeditionStage.Homeward => OnTheRoad(e, "on the way home"),
            _ => "coming back to " + place,
        };
    }
}
