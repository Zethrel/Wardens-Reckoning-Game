// Copyright (c) 2026 Zethrel. All rights reserved. See LICENSE.
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using WardensReckoning.World;
using Xunit;

namespace WardensReckoning.Tests;

/// <summary>Step 49b: the settlements' own art at 16, 32 and 64 pixels (assets/settlements/), and how the game
/// finds it for an export's sprite file.</summary>
public class SettlementArtTests
{
    static string Folder => Path.Combine(AppContext.BaseDirectory, "assets", "settlements");

    static readonly string[] Sizes = { "hamlet", "settlement", "village", "town", "city", "ruins" };

    [Fact]
    public void Every_picture_is_the_adopted_one_square_at_its_size()
    {
        var assets = JsonNode.Parse(File.ReadAllText(Path.Combine(Folder, "manifest.json")))!["assets"]!.AsArray();
        Assert.Equal(36, assets.Count);
        foreach (var asset in assets)
        {
            string file = (string)asset!["file"]!;
            int size = int.Parse(file.Split('/')[0]);
            byte[] png = File.ReadAllBytes(Path.Combine(Folder, file));
            Assert.Equal((string)asset["sha256"]!, Convert.ToHexString(SHA256.HashData(png)).ToLowerInvariant());
            // A PNG's width and height are the two big-endian numbers at bytes 16 and 20.
            Assert.Equal(size, (png[16] << 24) | (png[17] << 16) | (png[18] << 8) | png[19]);
            Assert.Equal(size, (png[20] << 24) | (png[21] << 16) | (png[22] << 8) | png[23]);
        }
    }

    [Theory]
    [InlineData("races/human")]
    [InlineData("factions/hearthfall_commons")]
    public void Each_set_has_all_six_pictures_at_all_three_sizes(string set)
    {
        foreach (int size in new[] { 16, 32, 64 })
            foreach (string name in Sizes)
                Assert.True(File.Exists(Path.Combine(Folder, size.ToString(), set, name + ".png")), size + "/" + set + "/" + name);
    }

    [Fact]
    public void An_export_sprite_file_is_found_by_its_place_in_its_set()
    {
        Assert.Equal("races/human/city.png", MapYear.InSet(Path.Combine("sprites", "races", "human", "city.png")));
        Assert.Equal("races/human/city.png", MapYear.InSet("sprites\\races\\human\\city.png"));
        Assert.Equal("factions/hearthfall_commons/town.png", MapYear.InSet("sprites/factions/hearthfall_commons/town.png"));
    }
}
