// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using Godot;
using WardensReckoning.Colony;

namespace WardensReckoning.UI;

/// <summary>
/// The Squads panel (step 29c, library Review 46 C8; laid out after the art desk's mockup "Squads"; Alt+Q, or the
/// bar's Squads button). Another of ColonyScreen's management panels (ColonyScreen.Manage.cs).
///
/// - **Left:** the squads, each with how many are in it and how many of them are under command; New squad with a
///   name box. "No squads yet" when there are none.
/// - **Right, for the squad picked:** rename it; delete it (press twice: the second press says how many are in it
///   and how many of them stay under command); its members, each with Free routine or Under command and a Remove
///   button; Add member, a list of the colonists not in it, those in another squad marked "in Foragers" (adding them
///   moves them over, the maintainer, 24-11-2026).
/// - **Its orders:** Command puts its members under command (those who can: the others' reasons are shown), Release
///   releases those under command, Select selects its members on the map, so a right click moves them all.
///
/// Membership never changes command: only Command and Release do (the maintainer, 24-11-2026).
/// </summary>
public partial class ColonyScreen
{
    int? squadPicked;                 // the squad shown on the right
    string squadName = "";            // the name box: a new squad's name, or the picked one's new name
    bool squadDeleteAsked;            // Delete pressed once: pressed again, it deletes

    void BuildSquads(VBoxContainer column)
    {
        Head(column, "Squads", "Group colonists, to put them under command or select them together.", "Alt+Q");
        var work = Colony.Work!;
        if (squadPicked is int n && work.SquadOf(n) == null)
            squadPicked = null;
        squadPicked ??= work.Squads.FirstOrDefault()?.Number;
        var squad = squadPicked is int p ? work.SquadOf(p) : null;

        var sides = new HBoxContainer();
        sides.AddThemeConstantOverride("separation", 16);
        column.AddChild(sides);

        // ---- Left: the squads, and New squad.
        var left = new VBoxContainer { CustomMinimumSize = new Vector2(220, 0) };
        sides.AddChild(left);
        left.AddChild(Ledger.Heading("Squads"));
        if (work.Squads.Count == 0)
            left.AddChild(Words("No squads yet", 14, Ledger.Faded));
        foreach (var s in work.Squads)
        {
            int commanded = s.Members.Count(m => work.Worker(m).CommandSince != null);
            var button = new Button
            {
                Text = s.Name + "  (" + s.Members.Count + (commanded > 0 ? ", " + commanded + " under command" : "") + ")",
                ToggleMode = true, ButtonPressed = s == squad, Alignment = HorizontalAlignment.Left,
                FocusMode = Control.FocusModeEnum.None,
            };
            int number = s.Number;
            button.Pressed += () =>
            {
                squadPicked = number;
                squadName = "";
                squadDeleteAsked = false;
                ShowManage();
            };
            left.AddChild(button);
        }
        var nameRow = new HBoxContainer();
        var nameBox = new LineEdit
        {
            Text = squadName, PlaceholderText = "Name", MaxLength = Work.SquadNameLength,
            CustomMinimumSize = new Vector2(140, 0),
        };
        nameBox.TextChanged += text => squadName = text;
        nameRow.AddChild(nameBox);
        var add = new Button { Text = "New squad", TooltipText = "Make a squad with this name" };
        add.Pressed += () => Try(() =>
        {
            var made = work.AddSquad(squadName);
            squadPicked = made.Number;
            squadName = "";
            return "Made " + made.Name + ".";
        });
        nameRow.AddChild(add);
        left.AddChild(nameRow);

        // ---- Right: the picked squad.
        var right = new VBoxContainer { CustomMinimumSize = new Vector2(380, 0) };
        right.AddThemeConstantOverride("separation", 6);
        sides.AddChild(right);
        if (squad == null)
        {
            right.AddChild(Words("Make a squad on the left: name it, then New squad.", 14, Ledger.Faded));
            StatusLine(column);
            return;
        }
        int number2 = squad.Number;
        var members = squad.Members.Select(work.Worker).ToList();
        int under = members.Count(w => w.CommandSince != null);
        right.AddChild(Words(squad.Name, 18));
        right.AddChild(Words(members.Count == 0 ? "No members"
                             : under == 0 ? members.Count + (members.Count == 1 ? " member, free routine" : " members, free routine")
                             : under + " of " + members.Count + " under command", 13, under > 0 ? Ledger.Brass : Ledger.Faded));

        // Its orders.
        var orders = new HBoxContainer();
        orders.AddThemeConstantOverride("separation", 6);
        var command = new Button
        {
            Text = "Command", Icon = Pennant(), Disabled = members.Count == 0 || under == members.Count,
            TooltipText = members.Count == 0 ? "Add a member first" : "Put the members of " + squad.Name + " under command",
        };
        command.Pressed += () =>
        {
            squadDeleteAsked = false;                  // another order: a Delete pressed once is forgotten
            var refused = work.CommandSquad(number2);
            Status(refused.Count == 0 ? squad.Name + " is under command: Select them, then right-click a tile to move them." : string.Join(" ", refused),
                   refused.Count > 0);
            ShowCommandBar();
        };
        orders.AddChild(command);
        var release = new Button
        {
            Text = "Release", Disabled = under == 0,
            TooltipText = under == 0 ? "Nobody in " + squad.Name + " is under command" : "Release " + squad.Name + "'s members under command",
        };
        release.Pressed += () =>
        {
            squadDeleteAsked = false;
            work.ReleaseSquad(number2);
            Status(squad.Name + " released.");
            ShowCommandBar();
        };
        orders.AddChild(release);
        var select = new Button
        {
            Text = "Select", Disabled = members.Count == 0,
            TooltipText = "Select " + squad.Name + " on the map (then a right click moves those under command)",
        };
        select.Pressed += () =>
        {
            squadDeleteAsked = false;
            Choose(squad.Members);
            if (squad.Members.Count > 0)
                PickWorker(squad.Members[0], true, keepChoice: true);
            Status(squad.Name + " selected.");
        };
        orders.AddChild(select);
        right.AddChild(orders);

        // Its members.
        right.AddChild(Ledger.Heading("Members"));
        foreach (var w in members)
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 8);
            row.AddChild(Words(w.Name, 14));
            row.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
            row.AddChild(Words(w.CommandSince != null ? "Under command" : "Free routine", 13,
                               w.CommandSince != null ? Ledger.Brass : Ledger.Faded));
            var remove = new Button { Text = "Remove", TooltipText = "Remove " + w.Name + " from " + squad.Name };
            var id = w.Id;
            remove.Pressed += () => Try(() =>
            {
                work.RemoveFromSquad(number2, id);
                return w.Name + " removed from " + squad.Name + (w.CommandSince != null ? "; still under command." : ".");
            });
            row.AddChild(remove);
            right.AddChild(row);
        }
        // Add member: everyone not in it; those in another squad say so, and are moved over.
        var others = work.Workers.Where(w => !squad.Members.Contains(w.Id)).OrderBy(w => w.Name, StringComparer.Ordinal).ToList();
        if (others.Count > 0)
        {
            var addRow = new HBoxContainer();
            var pick = new OptionButton { CustomMinimumSize = new Vector2(220, 0) };
            foreach (var w in others)
                pick.AddItem(w.Name + (work.SquadOf(w.Id) is Squad o ? "  (in " + o.Name + ")" : ""));
            addRow.AddChild(pick);
            var addMember = new Button { Text = "Add member" };
            addMember.Pressed += () => Try(() =>
            {
                var w = others[pick.Selected];
                var from = work.AddToSquad(number2, w.Id);
                return w.Name + (from != null ? " moved from " + from.Name + " to " : " added to ") + squad.Name + ".";
            });
            addRow.AddChild(addMember);
            right.AddChild(addRow);
        }

        // Rename and delete.
        var edit = new HBoxContainer();
        edit.AddThemeConstantOverride("separation", 6);
        var rename = new Button { Text = "Rename", TooltipText = "Give " + squad.Name + " the name in the box on the left" };
        rename.Pressed += () => Try(() =>
        {
            string was = squad.Name;
            work.RenameSquad(number2, squadName);
            squadName = "";
            return was + " is now " + squad.Name + ".";
        });
        edit.AddChild(rename);
        var delete = new Button
        {
            Text = squadDeleteAsked
                ? "Delete: sure? " + members.Count + (members.Count == 1 ? " member" : " members")
                  + (under > 0 ? ", " + under + " stay under command" : "")
                : "Delete",
            TooltipText = "Delete " + squad.Name + "; its members stay as they are",
        };
        delete.Pressed += () =>
        {
            if (!squadDeleteAsked)
            {
                squadDeleteAsked = true;
                ShowManage();
                return;
            }
            Try(() =>
            {
                string name = squad.Name;
                work.RemoveSquad(number2);
                squadPicked = null;
                return name + " deleted" + (under > 0 ? "; " + under + " still under command." : ".");
            });
        };
        edit.AddChild(delete);
        right.AddChild(edit);
        StatusLine(column);
    }

    // Does `change` (one of Work's squad commands): its words go on the status line; a refusal there in warning colour.
    void Try(Func<string> change)
    {
        squadDeleteAsked = false;
        try
        {
            Status(change());
        }
        catch (ArgumentException e)
        {
            Status(e.Message, true);
        }
    }
}
