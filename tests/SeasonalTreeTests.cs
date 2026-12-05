// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using WardensReckoning.Colony;

namespace WardensReckoning.Tests;

/// <summary>
/// Step 40, library Review 54 (adopted 5 Dec 2026): the trees through the seasons. Leaf trees in autumn and bare in
/// winter (with snow in a cold biome's freezing months), conifers with snow then, both recoloured in spring; each
/// seasonal picture with its summer original's geometry, so a tree never moves when it changes.
/// </summary>
public class SeasonalTreeTests
{
    static readonly Content Real = TestContent.Real;
    static string Vegetation => Path.Combine(AppContext.BaseDirectory, "assets", "vegetation");
    static IReadOnlyList<TreeArt> Arts() => TreeArts.Read(File.ReadAllText(Path.Combine(Vegetation, "manifest.json")));

    [Fact]
    public void Every_seasonal_picture_has_its_summer_originals_geometry_and_the_approved_bytes()
    {
        var arts = Arts();
        var seasonal = arts.Where(a => a.Season != null).ToList();
        Assert.Equal(new[] { "conifer/snow", "deciduous/autumn", "deciduous/bare", "deciduous/bare_snow" },
                     seasonal.Select(a => a.Kind + "/" + a.Season).OrderBy(s => s, StringComparer.Ordinal));
        var manifest = JsonNode.Parse(File.ReadAllText(Path.Combine(Vegetation, "manifest.json")))!["assets"]!.AsArray();
        foreach (var art in seasonal)
        {
            var summer = arts.Single(a => a.Kind == art.Kind && a.Season == null);
            Assert.Equal(summer with { File = art.File, Season = art.Season }, art);
            // The file is the one approved (batch 6 revision 3; Vegetation Art Standard v1.2).
            string sha = (string)manifest.Single(a => (string?)a!["file"] == art.File)!["sha256"]!;
            Assert.Equal(sha, Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(Vegetation, art.File)))).ToLowerInvariant());
        }
    }

    [Theory]
    [InlineData("deciduous", 0, false, null)]
    [InlineData("deciduous", 1, false, null)]
    [InlineData("deciduous", 2, false, "autumn")]
    [InlineData("deciduous", 3, false, "bare")]
    [InlineData("deciduous", 3, true, "bare_snow")]
    [InlineData("conifer", 2, false, null)]
    [InlineData("conifer", 3, false, null)]
    [InlineData("conifer", 3, true, "snow")]
    public void A_tree_shows_its_seasons_picture(string kind, int season, bool snow, string? expected) =>
        Assert.Equal(expected, TreeArts.SeasonPicture(kind, season, snow));

    [Fact]
    public void The_spring_tints_match_the_art_desks_test_vectors_to_the_byte()
    {
        // tests/fixtures/tree_tint_vectors.json: art batch 6's 64 vectors (every colour of both summer pictures).
        var vectors = JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "tree_tint_vectors.json")))!.AsArray();
        Assert.Equal(64, vectors.Count);
        foreach (var v in vectors)
        {
            var input = v!["input_rgb"]!.AsArray().Select(n => (byte)(int)n!).ToArray();
            var expected = v["expected_rgb"]!.AsArray().Select(n => (byte)(int)n!).ToArray();
            var tint = Real.GroundSeasons.TreeTintOf((string)v["kind"]!, 0);
            Assert.Equal((expected[0], expected[1], expected[2]), tint.Apply(input[0], input[1], input[2]));
        }
        Assert.Same(GroundTint.None, Real.GroundSeasons.TreeTintOf("deciduous", 1));       // summer: the picture itself
    }

    [Fact]
    public void A_tree_turns_on_the_same_day_as_the_ground_under_it()
    {
        // The picture follows GroundLook at the tree's own tile: on each day of autumn's spread, every tile shows the
        // season its lag gives, the tree on it and the ground alike.
        var winter = new HashSet<int> { 10, 11, 12 };
        for (int day = 1; day <= 10; day++)
        {
            var now = new Moment(Calendar.TickOf(1, 7, day, 12, 0));
            foreach (var (x, y) in new[] { (3, 4), (10, 2), (7, 9), (0, 0) })
            {
                var (season, snow) = GroundLook.At(now, x, y, 10, false, winter);
                bool turned = GroundLook.Lag(x, y, 10) <= day - 1;
                Assert.Equal(turned ? "autumn" : null, TreeArts.SeasonPicture("deciduous", season, snow));
            }
        }
    }
}
