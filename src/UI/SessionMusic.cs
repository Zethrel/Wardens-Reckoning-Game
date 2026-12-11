// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using Godot;
using WardensReckoning.Colony;

namespace WardensReckoning.UI;

internal enum CombatMusicPreview { Off, Approved, Revision, Silent }

/// <summary>
/// The music of one colony being played (step 56, library Review 64): made when the colony is opened (Main.ShowColony)
/// and kept while the player moves between the home map, a site and the world map, so a track goes on across them; let
/// go when the colony is left.
///
/// **How it plays.** Two players on the Music bus, so one track can fade into the next (never more than two heard).
/// A track plays once, then a quiet gap of 3 to 5 real minutes; when the gap is over, the next track is chosen for
/// what the player watches, the hour and the season (Soundtrack.Eligible and Pick, in plain .NET with tests). A
/// change of focus (from the colony to a party, or back) fades to a fitting track. Paused, the music goes on softly
/// and the gap stands still (H4). Everything here runs on real seconds, never on the game's ticks, and uses its own
/// dice: muted, missing or broken, the music changes nothing in the game (H2, H3).
///
/// **Combat** (H8): there is no combat yet, so Stand the Line is heard only from the debug test menu
/// (ColonyScreen.Music.cs), which also holds play at ×1 while it plays, as combat will.
/// </summary>
internal partial class SessionMusic : Node
{
    const int Morning = Soundtrack.Morning, Welcome = Soundtrack.Welcome, Combat = Soundtrack.Combat;
    const double OrdinaryFade = 2, CombatFade = 0.5;
    const double PausedGain = 0.35;
    readonly AudioStreamOggVorbis?[] streams = new AudioStreamOggVorbis?[Soundtrack.Tracks.Length];
    readonly AudioStreamPlayer[] players = new AudioStreamPlayer[2];
    readonly int[] cues = { -1, -1 };
    readonly double[] gains = new double[2];
    Random random = new(0);                 // the music's own dice, seeded from the colony's seed in _Ready
    int active = -1, lastOrdinary = -1;
    double gapRemaining;
    double? welcomeUntil;
    double fadeDuration = OrdinaryFade;
    bool exitingCombat;
    bool silentCombat;
    bool started;
    CaravanId? lastFocus;
    ulong previousTime;

    public Session Session { get; set; } = null!;
    public ColonyScreen? Screen { get; set; }
    public CombatMusicPreview PreviewMode { get; set; }
    public bool CombatPreview => PreviewMode != CombatMusicPreview.Off;
    AudioStreamOggVorbis? combatRevision;
    public bool HasCombatRevision => combatRevision != null;
    AudioStreamOggVorbis? CombatStream => PreviewMode == CombatMusicPreview.Revision ? combatRevision ?? streams[Combat] : streams[Combat];
    public static bool TestEnabled => OS.IsDebugBuild()
        && (Engine.IsEmbeddedInEditor() || EngineDebugger.IsActive() || OS.GetCmdlineUserArgs().Contains("--music-test"));

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        random = new Random(unchecked((int)(Session.Colony.Seed ^ 0x5eed_7ac4)));
        for (int i = 0; i < Soundtrack.Tracks.Length; i++)
        {
            string path = "res://assets/music/" + Soundtrack.Tracks[i].File + ".ogg";
            if (!ResourceLoader.Exists(path))
            {
                GD.PushWarning("Music cue unavailable: " + path);
                continue;
            }
            var stream = ResourceLoader.Load<AudioStreamOggVorbis>(path);
            if (stream != null)
            {
                stream.Loop = i == Combat;
                stream.LoopOffset = 0;
                streams[i] = stream;
            }
        }
        for (int i = 0; i < players.Length; i++)
        {
            players[i] = new AudioStreamPlayer { Bus = "Music", VolumeDb = -80 };
            AddChild(players[i]);
        }
        const string revisionPath = "res://assets/music/Stand the Line - combat revision.ogg";
        if (TestEnabled && ResourceLoader.Exists(revisionPath))
        {
            combatRevision = ResourceLoader.Load<AudioStreamOggVorbis>(revisionPath);
            if (combatRevision != null)
                combatRevision.Loop = true;
        }
        previousTime = Time.GetTicksUsec();
        if (TestEnabled)
            GD.Print($"Music test: {streams.Count(stream => stream != null)} of {Soundtrack.Tracks.Length} cues loaded.");
    }

    public override void _ExitTree() => StopPlayback();

    public void StopPlayback()
    {
        SetProcess(false);
        foreach (var player in players)
        {
            if (player == null)
                continue;
            player.Stop();
            player.Stream = null;
        }
        Array.Clear(streams);
        combatRevision = null;
    }

    public override void _Process(double delta)
    {
        ulong now = Time.GetTicksUsec();
        double seconds = (now - previousTime) / 1_000_000.0;
        previousTime = now;
        if (Screen == null)
            return;

        bool paused = GetTree().Paused || Session.Speed == Speed.Paused;
        if (!paused)
            Schedule(seconds);

        // The Music volume is the Music bus's own (Settings.Apply); here only the fades and the softer pause.
        double scale = paused ? PausedGain : 1;
        for (int i = 0; i < players.Length; i++)
        {
            double target = i == active && !exitingCombat ? 1 : 0;
            gains[i] = Mathf.MoveToward(gains[i], target, seconds / fadeDuration);
            players[i].VolumeDb = (float)(20 * Math.Log10(Math.Max(gains[i] * scale, 0.0001)));
            if (target == 0 && gains[i] == 0)
                players[i].Stop();
        }
    }

    void Schedule(double seconds)
    {
        var focus = Screen!.MusicFocus;
        if (CombatPreview)
        {
            if (PreviewMode == CombatMusicPreview.Silent)
            {
                if (!silentCombat)
                {
                    silentCombat = true;
                    active = -1;
                    exitingCombat = false;
                    fadeDuration = CombatFade;
                    GD.Print($"Music test: fading to silence at {(int)Session.Speed}x.");
                }
                return;
            }

            if (active < 0 || cues[active] != Combat || players[active].Stream != CombatStream)
                Play(Combat, CombatFade);
            else if (exitingCombat)
            {
                exitingCombat = false;
                fadeDuration = CombatFade;
                if (!players[active].Playing)
                    Play(Combat, CombatFade);
            }
            return;
        }
        if (silentCombat)
        {
            if (players.Any(player => player.Playing))
                return;

            silentCombat = false;
            started = true;
            StartGap();
            return;
        }
        if (active >= 0 && cues[active] == Combat)
        {
            if (!exitingCombat)
            {
                exitingCombat = true;
                fadeDuration = OrdinaryFade;
                return;
            }
            if (players[active].Playing)
                return;
            exitingCombat = false;
            active = -1;
            StartGap();
            return;
        }

        bool changedFocus = started && focus != lastFocus;
        lastFocus = focus;
        if (!started)
        {
            started = true;
            Choose(focus, OrdinaryFade);
            return;
        }
        if (active >= 0)
        {
            if (!players[active].Playing)
            {
                active = -1;
                StartGap();
            }
            else if (changedFocus)
                Choose(focus, OrdinaryFade);
            return;
        }
        gapRemaining -= seconds;
        if (gapRemaining <= 0)
            Choose(focus, OrdinaryFade);
    }

    void Choose(CaravanId? focus, double fade)
    {
        var home = Session.Colony;
        var time = home.Now;
        var (dawn, dusk) = home.Content!.ExpeditionDaylight;   // the colony's daylight hours
        if (welcomeUntil is double until && Time.GetTicksUsec() / 1_000_000.0 >= until)
            welcomeUntil = null;
        if (focus == null && welcomeUntil != null && streams[Welcome] != null)
        {
            welcomeUntil = null;
            Play(Welcome, fade);
            return;
        }

        int[] pool = Soundtrack.Eligible(focus != null, focus != null && Screen!.NearKnownRoadOrRuin(focus.Value),
                                         time.Hour, time.Season, dawn, dusk);
        if (Soundtrack.Pick(pool, i => streams[i] != null, lastOrdinary, random) is not int cue)
        {
            StartGap();
            return;
        }
        if (TestEnabled)
            GD.Print($"Music eligible: {string.Join(", ", pool.Where(i => streams[i] != null).Distinct().Select(i => Soundtrack.Tracks[i].Title))}; " +
                     $"{Calendar.SeasonNames[time.Season]}, {time.Hour:00}:{time.Minute:00}; " +
                     $"focus: {(focus == null ? "colony" : "expedition")}; speed: {(int)Session.Speed}x.");
        Play(cue, fade);
    }

    void Play(int cue, double fade)
    {
        int next = active == 0 ? 1 : 0;
        if ((cue == Combat ? CombatStream : streams[cue]) is not { } stream)
        {
            // Keep a working ordinary track audible if the combat asset is absent.
            return;
        }
        if (active >= 0 && cues[active] == cue && players[active].Stream == stream && players[active].Playing)
            return;
        started = true;
        silentCombat = false;
        lastFocus = Screen?.MusicFocus;
        exitingCombat = false;
        active = next;
        cues[next] = cue;
        fadeDuration = fade;
        players[next].Stop();
        gains[next] = 0;
        players[next].VolumeDb = -80;
        players[next].Stream = stream;
        players[next].Play();
        if (cue != Combat)
            lastOrdinary = cue;
        if (TestEnabled)
            GD.Print($"Music playing: {(stream == combatRevision ? "Stand the Line - combat revision" : Soundtrack.Tracks[cue].Title)}; loop: {stream.Loop}; speed: {(int)Session.Speed}x.");
    }

    void StartGap()
    {
        gapRemaining = Soundtrack.Gap(random);
        if (TestEnabled)
            GD.Print($"Music gap: {gapRemaining:F2} real seconds.");
    }

    public void Preview(int cue)
    {
        if (!CombatPreview && cue != Combat)
            Play(cue, OrdinaryFade);
    }

    public void PreviewWelcome() => welcomeUntil = Time.GetTicksUsec() / 1_000_000.0 + 600;

    public void SkipGap()
    {
        if (active < 0 && !CombatPreview && !silentCombat)
            gapRemaining = 0;
    }
}
