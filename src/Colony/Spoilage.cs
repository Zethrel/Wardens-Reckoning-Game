// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
namespace WardensReckoning.Colony;

/// <summary>
/// Food that spoils (step 31b, library Review 47, adopted 29 Nov 2026). Once a day, in the morning, every lot of a
/// food (a good with "keeps" in goods.json: rations, wheat, flour) spends a share of its life. How big a share
/// depends on where it lies and the season:
/// - where: open ground (a stockpile, a loose pile, anywhere not indoors), the founders' carts (covered wagons), or
///   indoors (a tile in a room closed in by walls); goods.json gives the days each food keeps in each place;
/// - the season: goods.json "season_keeps": winter keeps twice as long, summer two thirds as long;
/// - in a container (a crate, a barrel: step 30c, library Review 48 C6), twice as long as where it stands
///   (construction.json "containers.keeps"). Moving never makes food fresher: a lot keeps the life it has spent, and
///   a new place only changes how fast it spends the rest, from the next morning.
///
/// A lot that has spent all its life rots away that morning, claimed or not (the 31 review's fix: nothing spoiled is
/// ever eaten or carried): removed and recorded in the ledger as spoiled (never silently), with a notice. Whoever had
/// claimed it lets go and thinks again (a colonist on the way to eat it goes for other food; a haul or a grinding
/// waiting for it is dropped, and asked for again with what is left). The food that spoils first is eaten and used
/// first (step 31a).
/// </summary>
public sealed partial class Work
{
    /// <summary>Where goods lie, for how fast food spoils there.</summary>
    public enum Shelter { Open, Carts, Indoors }

    /// <summary>Where an inventory's goods lie: covered (the carts), indoors (its tile is in a room), or open.</summary>
    public Shelter ShelterOf(Inventory inventory)
    {
        if (inventory.Covered)
            return Shelter.Carts;
        if (inventory.Holder != Holder.Carrier && Ground is Ground ground)
        {
            var (x, y) = Ground.TileOf(inventory.X, inventory.Y);
            if (ground.Indoors(x, y))
                return Shelter.Indoors;
        }
        return Shelter.Open;
    }

    /// <summary>
    /// The share of its life (in millionths) a lot of `good` spends in a day in `inventory` this season; 0 for a
    /// good that does not spoil. Rounded up, so a food that keeps 14 days is gone on the 14th morning. The smaller it
    /// is, the longer food keeps there: where colonists take food (Work.BestStore) compares it.
    /// </summary>
    public int DailySpend(Inventory inventory, string good)
    {
        if (content.Goods[good].Keeps is not Keeps keeps)
            return 0;
        double days = ShelterOf(inventory) switch
        {
            Shelter.Carts => keeps.Carts,
            Shelter.Indoors => keeps.Indoors,
            _ => keeps.Open,
        } * content.SeasonKeeps[colony.Now.Season] * (inventory.Capacity != null ? content.ContainerKeeps : 1);
        return (int)Math.Ceiling(Inventory.LifeSpan / days - 1e-9);
    }

    /// <summary>The mornings until a lot with `spent` of its life spent rots in `inventory` at today's pace (1: it
    /// rots tomorrow morning; int.MaxValue: it does not spoil).</summary>
    public int DaysLeft(Inventory inventory, string good, int spent)
    {
        int daily = DailySpend(inventory, good);
        return daily == 0 ? int.MaxValue : Math.Max(1, (Inventory.LifeSpan - spent + daily - 1) / daily);
    }

    // Each morning: every lot of food spends a day of its life, and what is at the end of it rots away.
    void Spoil()
    {
        foreach (var inventory in Stocks.Inventories.ToList())
            foreach (string good in inventory.Goods.Keys.ToList())
            {
                int daily = DailySpend(inventory, good);
                if (daily == 0)
                    continue;                              // not a food: nothing to do
                inventory.Spend(good, daily);
                int spoiled = inventory.Lots(good).Where(l => l.Spent >= Inventory.LifeSpan).Sum(l => l.Count);
                if (spoiled == 0)
                    continue;
                // Claims on it give way, the latest first, until the spoiled units are free to go.
                foreach (var claim in Stocks.Reservations.Where(r => r.Inventory == inventory.Id && r.Good == good)
                                            .OrderByDescending(r => r.Id.Value).ToList())
                {
                    if (inventory.Count(good) - Stocks.Reserved(inventory.Id, good) >= spoiled)
                        break;
                    GiveUp(claim.Id);
                }
                Stocks.Spoil(colony.Ids.Next<OperationId>(), colony.Now.Tick, inventory.Id, good, spoiled);
                // Food rotted in someone's arms: their haul brings what is left, or ends if nothing is.
                foreach (var w in workers.Values.Where(w => w.Arms == inventory.Id && w.Job is TaskId))
                {
                    var job = jobs[w.Job!.Value.Value];
                    if (!InHand(job) || job.Good != good)
                        continue;
                    job.Amount = Math.Min(job.Amount, inventory.Count(good));
                    if (job.Amount > 0)
                        continue;
                    w.Job = null;
                    w.Directed = false;
                    w.ActionDue = null;
                    Urge(w);
                    jobs.Remove(job.Id.Value);
                }
                Tell(spoiled + " " + content.Goods[good].Name.ToLowerInvariant() + " spoiled at " + Where(inventory) + ".");
            }
    }

    // A claim on food that has rotted is let go, and whoever held it thinks again: a colonist going to eat lets go;
    // a job (a haul, a grinding, a boiling) is dropped, as if cancelled, and asked for again with what is left. A
    // claim nobody holds (a test's) is simply let go.
    void GiveUp(ReservationId claim)
    {
        foreach (var w in workers.Values.Where(w => w.Personal?.Claim == claim))
        {
            w.Personal = null;
            w.ActionDue = null;
            Urge(w);
        }
        foreach (var job in jobs.Values.Where(j => j.Claims.Contains(claim)).ToList())
        {
            foreach (var c in job.Claims)
                Stocks.Release(c);
            if (job.Worker is ColonistId who)
            {
                var w = workers[who.Value];
                w.Job = null;
                w.Directed = false;
                w.ActionDue = null;
                Urge(w);
            }
            jobs.Remove(job.Id.Value);
        }
        Stocks.Release(claim);
    }

    // A store's name for the player, lower case unless it is a name of its own ("Stockpile 1").
    // Where a store is, in a notice: a stockpile by its name, a container the player has not named by its tile ("the
    // crate at (14, 24)"), any other by its name, lowered ("the founders' carts").
    static string Where(Inventory inventory)
    {
        if (inventory.Pile != null)
            return inventory.Name;
        string name = char.ToLowerInvariant(inventory.Name[0]) + inventory.Name[1..];
        if (inventory.Capacity == null || name.StartsWith("the ", StringComparison.Ordinal))
            return name;
        var (x, y) = Ground.TileOf(inventory.X, inventory.Y);
        return "the " + name + " at (" + x + ", " + y + ")";
    }

    /// <summary>Units of each food in `inventory` that will rot within `days` mornings (1: tomorrow morning, for the
    /// alert; 3, for the inspector).</summary>
    public IReadOnlyDictionary<string, int> SpoilsWithin(Inventory inventory, int days) =>
        inventory.Goods.Keys
            .Select(g => (Good: g, Units: inventory.Lots(g).Where(l => DaysLeft(inventory, g, l.Spent) <= days).Sum(l => l.Count)))
            .Where(p => p.Units > 0)
            .ToDictionary(p => p.Good, p => p.Units, StringComparer.Ordinal);
}
