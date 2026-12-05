# Lesson 41: pausing on alerts

From library Review 55 (adopted 5 December 2026). There is no "skip until something happens" button: you wait with
the speeds, up to ×20. Instead, the game pauses by itself when something you would want to react to happens: a new
alert of the serious level (a colonist collapsed, a need critical) or the middle level (unwell, no food left, food
spoiling, someone lacking something, someone who left your command). Work waiting, the low level, never pauses.

## Which alerts pause: `src/Colony/AlertPause.cs`

```csharp
public sealed class AlertPause
{
    public const int LeastSeverity = 2;

    HashSet<string>? seen;

    public IReadOnlyList<Alert> Look(IReadOnlyList<Alert> alerts)
    {
        var keys = alerts.Select(a => a.Key).ToHashSet();
        var before = seen;
        seen = keys;
        if (before == null)
            return Array.Empty<Alert>();
        return alerts.Where(a => a.Severity >= LeastSeverity && !before.Contains(a.Key)).ToList();
    }
}
```

Every alert has a **key** that stays the same while its condition holds ("critical:3:thirst", "no food"; lesson
26d). So "new" simply means: a key that wasn't there at the last look. `seen` remembers the keys from last time.

- `HashSet<string>?`: the `?` means it may be `null`, like Python's `Optional[set[str]]`. It is `null` before the
  first look, and the first look returns nothing: alerts already there when you open a colony don't pause it.
- `alerts.Select(a => a.Key).ToHashSet()` is Python's `{a.key for a in alerts}`.
- `alerts.Where(...).ToList()` is `[a for a in alerts if a.severity >= 2 and a.key not in before]`.

Three rules of Review 55 fall out of this without any extra code:

- An alert still showing doesn't pause again: its key was there last time.
- One that clears and comes back is new again: at the look in between, its key was gone.
- One you put away with × is still showing (its condition holds), so it can't pause again until it has cleared.

Alerts that appear at the same moment come back in one list, so they give one pause. `AlertPause.Words` makes the
bar's line from that list: "Paused: Cael has collapsed (thirst) (and 2 more)".

`AlertPause` is in `src/Colony`, with no Godot in it, so the tests can use it without a screen.

## The pausing: `ColonyScreen.Notices.cs`

```csharp
void PauseOnAlerts()
{
    var paused = alertPause.Look(Inspect.Alerts(Colony));
    if (paused.Count == 0 || session.Speed == Speed.Paused || !Settings.PauseOnAlerts)
        return;
    SetSpeed(Speed.Paused);
    said!.Text = AlertPause.Words(paused);
    ...
}
```

`_Process` calls it every frame, after the frame's ticks have run. Working out the alerts takes about 11
microseconds with three colonists (measured in the cloud), so doing it every frame costs nothing you'd notice. The
pause lands at the end of the frame in which the alert appeared: at ×20 a frame runs at most 480 ticks, so at most
8 game minutes after it.

It looks while the game is paused too, and only skips the pausing. An order given while paused can raise an alert
(someone leaving your command); this way that alert is already "seen" when you press play, so it doesn't pause you
again straight away.

Pausing is just `SetSpeed(Speed.Paused)`, the same as pressing Space. It changes nothing the ticks do:
`AlertPauseTests` runs one colony in frames of 480 ticks with the watcher looking after each, another straight
through, and checks that their saves are the same to the byte.

## The setting: `Settings.PauseOnAlerts`

```csharp
public static bool PauseOnAlerts { get; set; } = true;
```

`= true` gives the property its first value: on, as Review 55 says. It is read from and written to settings.cfg
under `[game]` as `pause_on_alerts`, like the other settings, and shown as a checkbox in the Settings panel. Like the
speed, it belongs to you, not to the colony: it isn't in the colony's save.

## Exercise

1. In `AlertPause.cs`, change `LeastSeverity` to `3`. Build (`dotnet build`) and run the tests
   (`dotnet test tests`): `A_new_serious_or_middle_alert_pauses_and_work_waiting_does_not` fails, because a middle
   alert no longer pauses. Read the failure message: it says which keys it expected and which it got.
2. Play a colony with it at 3: food spoiling no longer stops the game, a collapse still does. Which do you prefer?
3. Put it back to `2`, and run the tests again.
4. Try `1`: now work waiting pauses too. Plan a road across the stream, where no one can reach it, and see what
   happens.
