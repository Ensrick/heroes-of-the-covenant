using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>
/// Paints what lies on a battlefield, so that one sees where it is: the fields of a village, the floor of a temple, leaves
/// in the woods or bones before a lair. All of it is flat, hides nobody and stops nobody. No rule knows about it.
/// </summary>
/// <param name="whole">In tiles.</param>
/// <param name="shownAt">What the map shows at a point of the field.</param>
/// <param name="here">What the ground of the field is.</param>
/// <param name="place">Whose people defend it, or null for a fight in the open.</param>
/// <param name="gate">Where the way from the place meets the field. That is always at the edge at the upper right, or at the end of it.</param>
/// <param name="attackers">Where those start who have come from elsewhere, see <see cref="FieldTurn.EndOf"/>.</param>
/// <param name="shown">Where a tile of this field is shown.</param>
/// <param name="seed">Any number. Two places of the same kind look different.</param>
internal sealed partial class FieldPainter(Brush brush, Rect2 whole, Func<Vector2, Land> shownAt, Land here, PlaceShape? place, Vector2 gate, Vector2I attackers, Func<Vector2, Vector2> shown, uint seed)
{
    private static readonly Color Earth = new("8a7352");
    private static readonly Color Mud = new("6b5a44");
    private static readonly Color Straw = new("d3b768");
    private static readonly Color Rock = new("8f887c");
    private static readonly Color Marble = new("c6c0af");
    private static readonly Color Cobble = new("9b9486");
    private static readonly Color Leaf = new("5f8a3c");
    private static readonly Color Bone = new("ddd5bd");
    private static readonly Color Wood = new("8b6b48");
    private static readonly Color Sand = new("cdbb8a");

    /// <summary>Leaves of trees and other green things, as they are here.</summary>
    private readonly Color _leaf = here.Fit(Leaf, LandShape.Trees);

    /// <summary>Under water one sees less of everything that lies on the ground.</summary>
    private readonly float _clear = here.Shape == LandShape.Water ? 0.4f : 1;

    /// <summary>What grows on a piece of ploughed land.</summary>
    private enum Crop
    {
        Nothing,
        Sprouts,
        Stubble,
        Vines,
    }

    /// <summary>The middle of the field, a little nearer to the place. Most fights take place around it.</summary>
    private Vector2 Heart => whole.GetCenter() + new Vector2(whole.Size.X * 0.04f, 0);

    /// <summary>
    /// The field for which the things that belong to a place were laid out. On a larger or smaller one they lie farther from each
    /// other or closer together, and tilled land is larger or smaller too.
    /// </summary>
    private static readonly Vector2 Usual = new(40, 26);

    /// <summary>Whether flowers grow there. Where beasts, soldiers or miners live, they do not.</summary>
    private bool IsKind => place is not (PlaceShape.Cave or PlaceShape.Mine or PlaceShape.Camp or PlaceShape.Fort);

    /// <summary>Large things: what the land is like, and on it tilled land, floors and ways. Roads of the map lie on top of them.</summary>
    public void PaintFloor()
    {
        Tint();
        Scatter(3.4f, 11, (at, chance) => Patch(ShapeAt(at), at, chance));
        Scatter(3.4f, 11, (at, chance) => Large(ShapeAt(at), at, chance));
        switch (place)
        {
            case PlaceShape.Castle or PlaceShape.Town:
                BeforeTheTown();
                break;
            case PlaceShape.Village:
                BesideTheVillage();
                break;
            case PlaceShape.Fields:
                FarmLand();
                break;
            case PlaceShape.Pasture:
                Grazing();
                break;
            case PlaceShape.Fishery:
                Beach();
                break;
            case PlaceShape.Vineyard:
                RowsOfVines();
                break;
            case PlaceShape.Mine:
                BeforeTheMine();
                break;
            case PlaceShape.Temple:
                HolyFloor();
                break;
            case PlaceShape.Camp:
                CampGround();
                break;
            case PlaceShape.Mound:
                OldGraves();
                break;
            case PlaceShape.Fort:
                BeforeTheFort();
                break;
            case PlaceShape.Cave:
                BeforeTheCave();
                break;
            case null when here.Shape is LandShape.Meadow or LandShape.Plain or LandShape.Trees:
                Trail();
                break;
            default:
                break;
        }
    }

    /// <summary>Small things that lie around, the kind that the map shows there, and what people or beasts have left.</summary>
    public void PaintLitter()
    {
        Scatter(1.75f, 12, (at, chance) => Small(ShapeAt(at), at, chance));
        switch (place)
        {
            case PlaceShape.Fields or PlaceShape.Village or PlaceShape.Pasture:
                Scatter(3.6f, 21, (at, chance) => Straws(at, chance, 7));
                break;
            case PlaceShape.Castle or PlaceShape.Town:
                Scatter(4.6f, 21, (at, chance) => Straws(at, chance, 5));
                break;
            case PlaceShape.Cave:
                Scatter(4.2f, 21, (at, chance) =>
                {
                    // The closer to the lair, the more of them.
                    if (Part(chance, 3) < 1.15f - (at.DistanceTo(gate) / whole.Size.X))
                    {
                        Bones(at, chance);
                    }
                });
                Scatter(9, 22, Claws);
                break;
            case PlaceShape.Mound:
                Scatter(8.5f, 21, Bones);
                break;
            case PlaceShape.Camp:
                Scatter(4.4f, 21, (at, chance) => Straws(at, chance, 6));
                Scatter(10, 22, Bones);
                break;
            case PlaceShape.Fort:
                Scatter(4, 21, Chips);
                Scatter(7.5f, 22, (at, chance) => Stump(at, 1.4f + (0.5f * Part(chance, 4))));
                break;
            case PlaceShape.Mine:
                Scatter(3, 21, (at, chance) => Pebbles(at, chance, chance % 5 == 0 ? new Color("b98a50") : new Color("8b847a")));
                break;
            case PlaceShape.Temple:
                Scatter(3.8f, 21, (at, chance) => Pebbles(at, chance, Marble.Darkened(0.12f)));
                break;
            default:
                break;
        }
    }

    /// <summary>Where nobody lives, there is at least a narrow way of beasts.</summary>
    private void Trail()
    {
        (float from, float to) = (Part(seed, 1), Part(seed, 2));
        Way(
            [new(whole.Position.X - 1, whole.Size.Y * (0.2f + (0.6f * from))), Near(-6, (6 * to) - 3), Near(5, 3 - (6 * from)), new(whole.End.X + 1, whole.Size.Y * (0.2f + (0.6f * to)))],
            0.42f, Earth.Lerp(here.Color, 0.3f), hasRuts: false);
    }

    // What belongs to a place.

    private void BeforeTheTown()
    {
        // The road from the gate leads down to where the others came from.
        Vector2 end = Exit(0.42f + (0.3f * Part(seed, 1)));
        Vector2[] road = [gate + new Vector2(0, -1), gate + new Vector2(0, 4), Down(-2.5f, -2), Down(6, 0).Lerp(end, 0.2f), end];
        Worn(Heart, 5.5f, 5, 31);
        Worn(gate + new Vector2(0, 3), 4, 4, 32);
        Way(road, 1.5f, Earth, hasRuts: true);
        Vector2 paved = Near(1, -1);
        float left = Math.Min(gate.X, paved.X) - 6;
        Paving(
            new Rect2(left, whole.Position.Y, Math.Max(gate.X, paved.X) + 6 - left, paved.Y + 6), Cobble, new Vector2(0.72f, 0.56f),
            at => 1.25f - (at.DistanceTo(paved) / 7.5f) + Math.Max(0, 1 - (AwayFromTheWay(at, paved) / 2.4f)) - (0.5f * Noise(at, 33)));
        bool isLeft = seed % 2 == 0;
        Plot(Share(isLeft ? 3 : 8, 1.6f, 9.5f, 4.6f), isAlongX: true, CropOf(2), 34);
        Plot(Share(isLeft ? 5 : 11, 20, 10, 4.6f), isAlongX: isLeft, CropOf(5), 35);
        Plot(Share(31.5f, isLeft ? 18 : 3, 7, 6), isAlongX: !isLeft, CropOf(7), 36);
    }

    private void BesideTheVillage()
    {
        bool isLeft = seed % 2 == 0;
        Plot(isLeft ? Share(9, 2, 11.5f, 8.4f) : Share(12, 16, 12.5f, 8), isAlongX: seed % 3 != 0, CropOf(2), 41);
        Plot(isLeft ? Share(24, 17, 11, 7) : Share(5.5f, 2.4f, 12, 7), isAlongX: seed % 3 == 0, CropOf(5), 42);
        Worn(Near(1, 0), 4.2f, 5, 43);
        Way([gate + new Vector2(0, -1), gate + new Vector2(-0.6f, 5), Near(1, 0), Down(9, 2.5f), Exit(0.62f)], 0.9f, Earth, hasRuts: true);
        Way([Near(1, 0), Towards.Y == 0 ? Near(3.5f, 6) : Near(6, 3.5f), SideExit(isLeft ? 0.5f : 0.78f)], 0.6f, Earth, hasRuts: false);
    }

    private void FarmLand()
    {
        // Four pieces of land with grass between them. No two of the same kind lie side by side.
        (Vector2 half, Vector2 gap) = (whole.Size / 2, new Vector2(1, 0.9f));
        for (int number = 0; number < 4; number++)
        {
            Vector2 from = whole.Position + new Vector2(number % 2 * half.X, number / 2 * half.Y) + gap;
            Vector2 moved = new Vector2(Part(seed, number) - 0.5f, Part(seed, number + 4) - 0.5f) * 1.6f;
            Plot(new Rect2(from + moved, half - (gap * 2)), isAlongX: (number + (seed % 2)) % 2 == 0, (Crop)((number + (number / 2) + seed) % 3), 50 + number);
        }

        Way([gate + new Vector2(0, -1), gate + new Vector2(-1, 5), Near(-1, 0.5f), Exit(0.52f)], 0.75f, Earth, hasRuts: true);
    }

    private void Grazing()
    {
        // Beasts have worn the grass away where they stand together, and on the ways between.
        Vector2 first = Near(-7 + (4 * Part(seed, 1)), -3 + (5 * Part(seed, 2)));
        Vector2 second = Near(5 + (4 * Part(seed, 3)), 5 - (4 * Part(seed, 4)));
        Worn(first, 3.6f, 6, 61);
        Worn(second, 3, 6, 62);
        Way([gate + new Vector2(0, -1), gate + new Vector2(-2, 5), first, Exit(0.6f)], 0.6f, Earth, hasRuts: false);
        Way([first, Near(0, 1), second, SideExit(0.8f)], 0.5f, Earth, hasRuts: false);
        foreach ((Vector2 middle, int number) in ((Vector2, int)[])[(first, 63), (second, 64)])
        {
            for (int print = 0; print < 26; print++)
            {
                uint chance = LandPainter.HashOf(print, number);
                Hoof(middle + (Vector2.FromAngle(Part(chance, 1) * Mathf.Tau) * (1 + (5 * Part(chance, 2)))), chance);
            }

            for (int heap = 0; heap < 9; heap++)
            {
                Straws(middle + (Vector2.FromAngle(heap * 0.7f) * (0.25f * heap)), LandPainter.HashOf(heap, number + 5), 9);
            }
        }
    }

    private void Beach()
    {
        for (int number = 0; number < 9; number++)
        {
            uint chance = LandPainter.HashOf(number, (int)(seed % 911) + 71);
            Vector2 at = whole.Position + (whole.Size * new Vector2(0.1f + (0.8f * Part(chance, 1)), 0.08f + (0.8f * Part(chance, 2))));
            Soft(at, 3 + (2.6f * Part(chance, 3)), new Color(Sand, 0.62f), chance);
            if (number % 3 == 1)
            {
                Puddle(at + new Vector2(0.6f, 0.3f), 1 + Part(chance, 4), chance);
            }
        }

        for (int number = 0; number < 4; number++)
        {
            uint chance = LandPainter.HashOf(number, (int)(seed % 911) + 72);
            Net(Near(-11 + (7 * number), 0.9f * ((number % 2 == 0 ? -5 : 5) + (3 * Part(chance, 1)))), chance);
        }

        Way([gate + new Vector2(0, -1), gate + new Vector2(-2, 6), Down(3, 1), Exit(0.5f)], 0.7f, Sand, hasRuts: false);
    }

    private void RowsOfVines()
    {
        bool isAlongX = seed % 2 == 0;
        float middle = whole.GetCenter().Y + ((Part(seed, 1) - 0.5f) * 4);
        Plot(new Rect2(whole.Size.X * 0.07f, 1.5f, whole.Size.X * 0.42f, middle - 3), isAlongX, Crop.Vines, 81);
        Plot(new Rect2(whole.Size.X * 0.54f, 2.5f, whole.Size.X * 0.4f, middle - 4), isAlongX: !isAlongX, Crop.Vines, 82);
        Plot(new Rect2(whole.Size.X * 0.12f, middle + 1.6f, whole.Size.X * 0.36f, whole.End.Y - middle - 3), isAlongX: !isAlongX, seed % 3 == 0 ? Crop.Nothing : Crop.Vines, 83);
        Plot(new Rect2(whole.Size.X * 0.56f, middle + 1.2f, whole.Size.X * 0.36f, whole.End.Y - middle - 3), isAlongX, Crop.Vines, 84);
        Way([gate + new Vector2(0, -1), new(whole.Size.X * 0.5f, 6), new(whole.Size.X * 0.49f, middle - 1), new(whole.Position.X - 1, middle + 0.5f)], 0.8f, Earth, hasRuts: true);
        Way([new(whole.Size.X * 0.49f, middle - 1), new(whole.Size.X * 0.5f, whole.End.Y + 1)], 0.6f, Earth, hasRuts: false);
    }

    private void BeforeTheMine()
    {
        Worn(gate + new Vector2(0, 3), 5, 6, 91);
        Worn(Heart, 4.5f, 6, 92);
        Worn(Near(-8, 4), 3, 4, 93);
        Vector2[] line = [gate + new Vector2(0, -1), gate + new Vector2(0, 6), Near(2, 1 + (4 * Part(seed, 1))), Near(-7, 3), Near(-9.5f, 3.4f)];
        Way(line, 1, new Color("7d7364"), hasRuts: false);
        Rails(Curve(line));
        for (int heap = 0; heap < 5; heap++)
        {
            uint chance = LandPainter.HashOf(heap, (int)(seed % 911) + 94);
            Vector2 at = Near((Part(chance, 1) - 0.5f) * 22, (Part(chance, 2) - 0.5f) * 18);
            Soft(at, 1.8f, new Color(new Color("77706a"), 0.55f), chance);
            for (int stone = 0; stone < 4; stone++)
            {
                Pebbles(at + (Vector2.FromAngle(stone * 1.6f) * 0.8f), LandPainter.HashOf(stone, heap + 95), stone == 0 ? new Color("b98a50") : Rock);
            }
        }
    }

    private void HolyFloor()
    {
        Color stone = Marble.Lerp(here.Color, 0.16f);
        Vector2 middle = Near(0, (Part(seed, 1) - 0.5f) * 4);
        switch (seed % 3)
        {
            case 0:
                // A square court.
                Paving(
                    new Rect2(middle - new Vector2(9, 6.5f), new Vector2(18, 13)), stone, new Vector2(1.15f, 0.92f),
                    at => 1.3f - (0.9f * MathF.Pow(Math.Max(Math.Abs(at.X - middle.X) / 9, Math.Abs(at.Y - middle.Y) / 6.5f), 3)) - (0.62f * Noise(at, 101)));
                for (int side = 0; side < 10; side++)
                {
                    Vector2 at = middle + new Vector2(-8 + (4 * (side % 5)), side < 5 ? -5.4f : 5.4f);
                    ColumnBase(at, stone);
                }

                break;
            case 1:
                // Rings around a round floor.
                for (int ring = 0; ring < 6; ring++)
                {
                    RingOfSlabs(middle, 1.1f + (ring * 1.12f), 1, ring % 3 == 1 ? stone.Darkened(0.14f) : stone, 0.98f - (0.09f * ring), 102 + ring);
                }

                Disc(middle, 1, stone.Darkened(0.1f), stone);
                for (int column = 0; column < 9; column++)
                {
                    ColumnBase(middle + (Vector2.FromAngle(column * Mathf.Tau / 9) * 8.2f), stone);
                }

                break;
            default:
                // Two ways that cross, with the remains of a wall beside them.
                Paving(new Rect2(3, middle.Y - 1.7f, whole.Size.X - 6, 3.4f), stone, new Vector2(1.2f, 0.85f), at => 1.35f - (Math.Abs(at.X - middle.X) / 20) - (0.7f * Noise(at, 103)));
                Paving(new Rect2(middle.X - 4, middle.Y - 4.4f, 8, 8.8f), stone.Darkened(0.07f), new Vector2(0.8f, 0.8f), at => 1.4f - (at.DistanceTo(middle) / 6.2f) - (0.4f * Noise(at, 104)));
                for (int column = 0; column < 8; column++)
                {
                    ColumnBase(new Vector2(middle.X - 12 + (3.4f * column), middle.Y + (column % 2 == 0 ? -3.1f : 3.1f)), stone);
                }

                break;
        }

        float from = Math.Min(gate.X, middle.X) - 1.9f;
        Paving(
            new Rect2(from, whole.Position.Y, Math.Max(gate.X, middle.X) + 1.9f - from, middle.Y + 1), stone, new Vector2(0.95f, 1.05f),
            at => AwayFromTheWay(at, middle) < 1.9f ? 1.2f - (0.55f * Noise(at, 105)) : 0);
    }

    private void CampGround()
    {
        int fires = 2 + (int)(seed % 2);
        Vector2 last = gate + new Vector2(0, -1);
        for (int fire = 0; fire < fires; fire++)
        {
            uint chance = LandPainter.HashOf(fire, (int)(seed % 911) + 111);
            Vector2 at = Near(7 - (8 * fire) + (3 * Part(chance, 1)), ((fire % 2 == 0 ? -1 : 1) * (2.5f + (3 * Part(chance, 2)))));
            Worn(at, 4.2f, 9, 112 + fire);
            Way([last, (last + at) / 2 + new Vector2(1, 1), at], 0.7f, Earth, hasRuts: false);
            Ashes(at, chance);
            last = at;
        }

        Way([last, Exit(0.6f)], 0.55f, Earth, hasRuts: false);
        for (int bed = 0; bed < 6; bed++)
        {
            // Where somebody has slept, the grass lies flat.
            uint chance = LandPainter.HashOf(bed, (int)(seed % 911) + 118);
            Vector2 at = Near((Part(chance, 1) - 0.5f) * 26, (Part(chance, 2) - 0.5f) * 19);
            Soft(at, 1.4f, new Color(Straw, 0.45f), chance);
            Straws(at, chance, 18);
        }
    }

    private void OldGraves()
    {
        Vector2 middle = Near(1 + (3 * Part(seed, 1)), (Part(seed, 2) - 0.5f) * 5);
        Soft(middle, 7.4f, new Color(here.Fit(new Color("a8a276"), LandShape.Meadow), 0.5f), seed);
        Soft(middle, 3.6f, new Color(here.Fit(new Color("6e6a50"), LandShape.Meadow), 0.45f), seed + 1);
        int stones = 13 + (int)(seed % 5);
        for (int stone = 0; stone < stones; stone++)
        {
            uint chance = LandPainter.HashOf(stone, (int)(seed % 911) + 121);
            Vector2 at = middle + (Vector2.FromAngle(stone * Mathf.Tau / stones) * (5.6f + (0.5f * Part(chance, 1))));
            Slab(at, 0.62f + (0.35f * Part(chance, 2)), Rock.Lightened(0.06f), chance);
        }

        for (int step = 0; step < 9; step++)
        {
            uint chance = LandPainter.HashOf(step, (int)(seed % 911) + 122);
            Slab(gate.Lerp(middle, step / 11f) + new Vector2(Part(chance, 1) - 0.5f, 0.6f), 0.5f + (0.2f * Part(chance, 2)), Rock, chance);
        }

        Slab(middle, 1.5f, Rock.Darkened(0.08f), seed + 3);
        for (int grave = 0; grave < 5; grave++)
        {
            uint chance = LandPainter.HashOf(grave, (int)(seed % 911) + 123);
            Vector2 at = whole.Position + (whole.Size * new Vector2(0.12f + (0.17f * grave), grave % 2 == 0 ? 0.2f + (0.1f * Part(chance, 1)) : 0.82f - (0.1f * Part(chance, 1))));
            Soft(at, 2, new Color(new Color("5f5a3e"), 0.42f), chance);
            Slab(at, 0.9f, Rock.Darkened(0.04f), chance);
        }
    }

    private void BeforeTheFort()
    {
        Worn(gate + new Vector2(0, 3), 4.6f, 6, 131);
        Worn(Heart, 4.2f, 6, 132);
        Way([gate + new Vector2(0, -1), gate + new Vector2(-0.5f, 5), Near(1, 1), Down(9, -1 + (5 * Part(seed, 1))), Exit(0.35f + (0.3f * Part(seed, 2)))], 1.4f, Mud, hasRuts: true);
        for (int plank = 0; plank < 7; plank++)
        {
            uint chance = LandPainter.HashOf(plank, (int)(seed % 911) + 133);
            Vector2 at = Near((Part(chance, 1) - 0.5f) * 24, (Part(chance, 2) - 0.5f) * 18);
            Plank(at, Part(chance, 3) * Mathf.Pi, 1.1f + (0.7f * Part(chance, 4)));
            Plank(at + new Vector2(0.35f, 0.2f), (Part(chance, 3) * Mathf.Pi) + 0.35f, 0.9f);
        }

        Puddle(Near(-5, 2.5f), 1.1f, seed);
        Puddle(gate + new Vector2(2.6f, 6), 0.9f, seed + 5);
    }

    private void BeforeTheCave()
    {
        // Nothing grows where they go in and out.
        Color bare = here.Color.Lerp(new Color("54483c"), 0.8f);
        Soft(gate + new Vector2(0, 1), 7.5f, new Color(bare, 0.75f), seed);
        Soft(gate + new Vector2(-2.5f, 6), 6, new Color(bare, 0.6f), seed + 1);
        Soft(Near(1, 0), 6.4f, new Color(bare, 0.5f), seed + 2);
        Soft(Near(-8, 3), 4.4f, new Color(bare, 0.4f), seed + 3);
        for (int stone = 0; stone < 9; stone++)
        {
            uint chance = LandPainter.HashOf(stone, (int)(seed % 911) + 141);
            Slab(gate + new Vector2((Part(chance, 1) - 0.5f) * 17, 1 + (12 * Part(chance, 2))), 0.4f + (0.7f * Part(chance, 3)), Rock.Darkened(0.12f), chance);
        }

        Bones(gate + new Vector2(-3.5f, 5.5f), seed, size: 3);
        Bones(Near(-9, 4.5f), seed + 9, size: 2.4f);
        for (int heap = 0; heap < 3; heap++)
        {
            uint chance = LandPainter.HashOf(heap, (int)(seed % 911) + 142);
            Vector2 at = Near(8 - (7 * heap) + (2 * Part(chance, 1)), (heap % 2 == 0 ? -3.5f : 4) + (2 * Part(chance, 2)));
            for (int bone = 0; bone < 5; bone++)
            {
                Bones(at + (Vector2.FromAngle(bone * 1.3f) * (0.4f + (0.14f * bone))), LandPainter.HashOf(bone, heap + 143));
            }
        }
    }

    // What belongs to the land.

    /// <summary>Lighter, darker, drier and greener parts, wide and soft, so that no ground is all of one colour.</summary>
    private void Tint()
    {
        Color[] tints = here.Shape switch
        {
            LandShape.Trees => [new("8a7a3c"), new("5d7f3d"), new("6b5a35"), new("7c9148")],
            LandShape.Hills => [new("a3905c"), new("7d9150"), new("8d7650"), new("b0a26c")],
            LandShape.Peaks => [new("9a9288"), new("6f6a66"), new("8c8468"), new("a8a39a")],
            LandShape.Reeds => [new("4e5a40"), new("7b8552"), new("5e5740"), new("6f8460")],
            LandShape.Water => [new("9cc0c4"), new("5f93ad"), new("b7c4a4"), new("5d8ea6")],
            _ => [new("94a551"), new("5b8a45"), new("a8a55a"), new("6b9a55")],
        };
        Scatter(4.6f, 1, (at, chance) => Soft(at, 2.6f + (2.6f * Part(chance, 1)), new Color(Spot(tints[chance % 4]), 0.2f + (0.22f * Part(chance, 2))), chance), room: -1);

        // On land with a colour of its own they would be too gaudy, because what was a little red on green would be all red on brown.
        Color Spot(Color usual)
        {
            Color own = here.Fit(usual, here.Shape);
            return own == usual ? usual : own.Lerp(here.Color, 0.45f);
        }
    }

    /// <summary>What the map shows at a point, or the ground of the field where that is a road.</summary>
    private LandShape ShapeAt(Vector2 at) => shownAt(at).Shape is var shape && shape == LandShape.Road ? here.Shape : shape;

    /// <summary>What the ground is like in this kind of land: wide patches of something else.</summary>
    private void Patch(LandShape shape, Vector2 at, uint chance)
    {
        uint kind = chance / 7 % 10;
        switch (shape)
        {
            case LandShape.Trees:
                Soft(at, 1.5f + Part(chance, 1), new Color(kind % 2 == 0 ? new Color("6f5a37") : new Color("857043"), 0.36f), chance);
                break;
            case LandShape.Hills when kind < 5:
                Soft(at, 1.1f + Part(chance, 1), new Color(Earth.Lightened(0.12f), 0.55f), chance);
                break;
            case LandShape.Peaks when kind == 6 && here.Shape == LandShape.Peaks:
                // What is left of the snow.
                Soft(at, 1.5f, new Color(new Color("e9edf0"), 0.5f), chance);
                break;
            case LandShape.Reeds when kind is >= 4 and < 7:
                Soft(at, 1.7f, new Color(new Color("4d4836"), 0.45f), chance);
                break;
            case LandShape.Water when here.Shape != LandShape.Water:
                // The water itself is beside the field. Here it has only left something.
                Soft(at, 2.7f, new Color(Sand, 0.55f), chance);
                break;
            case LandShape.Water when kind < 3:
                Soft(at, 2 + Part(chance, 1), new Color(Sand, 0.42f), chance);
                break;
            case LandShape.Meadow or LandShape.Plain when kind == 0:
                Soft(at, 0.9f, new Color(Earth, 0.4f), chance);
                break;
            default:
                break;
        }
    }

    /// <summary>One of the larger things of this kind of land.</summary>
    private void Large(LandShape shape, Vector2 at, uint chance)
    {
        uint kind = chance / 7 % 10;
        switch (shape)
        {
            case LandShape.Hills when kind < 4:
                Pebbles(at, chance, Rock);
                break;
            case LandShape.Hills:
                Slab(at, 0.45f + (0.6f * Part(chance, 2)), Rock.Lerp(here.Color, 0.2f), chance);
                Pebbles(at + new Vector2(0.9f, 0.5f), chance, Rock.Darkened(0.1f));
                break;
            case LandShape.Peaks:
                if (kind < 6)
                {
                    Slab(at, 0.6f + Part(chance, 2), Rock.Lerp(here.Color, 0.3f).Lightened(0.08f * (kind % 3)), chance);
                }

                Pebbles(at + new Vector2(1, 0.4f), chance, Rock.Darkened(0.1f));
                break;
            case LandShape.Reeds when kind < 4:
                Puddle(at, 0.7f + (1.1f * Part(chance, 1)), chance);
                break;
            case LandShape.Meadow or LandShape.Plain when kind is 1 or 2:
                // High grass that nobody has cut.
                for (int tuft = 0; tuft < 9; tuft++)
                {
                    uint luck = LandPainter.HashOf(tuft, (int)(chance % 8009));
                    Tuft(at + (new Vector2(Part(luck, 1) - 0.5f, Part(luck, 2) - 0.5f) * 2.2f), luck, here.Fit(new Color("a9b35e"), LandShape.Meadow), 6, 13);
                }

                break;
            case LandShape.Meadow or LandShape.Plain when kind == 3 && IsKind:
                for (int bunch = 0; bunch < 3; bunch++)
                {
                    Flowers(at + (Vector2.FromAngle((bunch * 2.1f) + Part(chance, 1)) * 0.6f), chance);
                }

                break;
            case LandShape.Meadow or LandShape.Plain when kind == 4:
                Slab(at, 0.3f + (0.3f * Part(chance, 2)), Rock.Lerp(here.Color, 0.25f), chance);
                Pebbles(at + new Vector2(0.9f, -0.5f), chance, Rock);
                break;
            case LandShape.Water when kind == 0 && here.Shape != LandShape.Water:
                Puddle(at, 0.7f + (0.5f * Part(chance, 1)), chance);
                break;
            default:
                break;
        }
    }

    /// <summary>One of the many small things of this kind of land.</summary>
    private void Small(LandShape shape, Vector2 at, uint chance)
    {
        uint kind = chance / 5 % 12;
        switch (shape)
        {
            case LandShape.Trees when kind < 6:
                Leaves(at, chance);
                break;
            case LandShape.Trees when kind == 8 && chance % 5 < 2:
                Stump(at, 1.3f + (0.7f * Part(chance, 4)));
                break;
            case LandShape.Trees when kind == 6:
                Twig(at, chance);
                break;
            case LandShape.Trees when kind == 7:
                Mushrooms(at);
                break;
            case LandShape.Hills when kind < 3:
                Pebbles(at, chance, Rock);
                break;
            case LandShape.Hills when kind < 6:
                Tuft(at, chance, here.Fit(new Color("b3a564"), LandShape.Hills), 5, 9);
                break;
            case LandShape.Peaks when kind < 6:
                Pebbles(at, chance, Rock.Darkened(0.06f));
                break;
            case LandShape.Reeds when kind < 6:
                Tuft(at, chance, here.Fit(new Color("a3ad62"), LandShape.Reeds), 8, 19);
                break;
            case LandShape.Water when here.Shape != LandShape.Water && kind < 6:
                Tuft(at, chance, here.Fit(new Color("a3ad62"), LandShape.Reeds), 8, 18);
                break;
            case LandShape.Water when here.Shape == LandShape.Water && kind == 0:
                Lilies(at, chance);
                break;
            case LandShape.Meadow or LandShape.Plain when kind == 2 && chance % 3 == 0 && IsKind:
                Flowers(at, chance);
                break;
            case LandShape.Meadow or LandShape.Plain when kind < 2:
                Tuft(at, chance, here.Fit(new Color("a7b765"), LandShape.Meadow), 5, 8);
                break;
            default:
                break;
        }
    }

    // How it is spread.

    private Crop CropOf(int number) => (Crop)((seed / 7 + (uint)number) % 3);

    /// <summary>Goes through the field in steps of this many tiles, never quite evenly.</summary>
    /// <param name="room">Between everything and the edge of the field.</param>
    private void Scatter(float every, int number, Action<Vector2, uint> draw, float room = 0.7f)
    {
        Rect2 inside = whole.Grow(-room);
        for (int y = 0; y * every < inside.Size.Y; y++)
        {
            for (int x = 0; x * every < inside.Size.X; x++)
            {
                uint chance = LandPainter.HashOf((x * 131) + number, (y * 977) + (int)(seed % 100003));
                Vector2 at = inside.Position + (new Vector2(x + Part(chance, 5), y + Part(chance, 6)) * every);
                if (inside.HasPoint(at))
                {
                    draw(at, chance);
                }
            }
        }
    }

    /// <summary>From 0 to almost 1, and always the same for the same numbers.</summary>
    private static float Part(uint chance, int number) => LandPainter.HashOf((int)(chance % 1000003), number) % 997 / 997f;

    /// <summary>From 0 to 1. Points that are close to each other have almost the same.</summary>
    private static float Noise(Vector2 at, int number)
    {
        Vector2 cell = (at / 1.9f).Floor();
        Vector2 part = (at / 1.9f) - cell;
        part = part * part * ((3 * Vector2.One) - (2 * part));
        return Mathf.Lerp(Mathf.Lerp(Value(0, 0), Value(1, 0), part.X), Mathf.Lerp(Value(0, 1), Value(1, 1), part.X), part.Y);

        float Value(int x, int y) => LandPainter.HashOf(((int)cell.X + x) * 31, (((int)cell.Y + y) * 57) + number) % 997 / 997f;
    }

    private Vector2 View(Vector2 at) => shown(at) is var tile ? Ground.ToView(tile.X, tile.Y) : default;

    /// <summary>A part of the usual field, on this one.</summary>
    private Rect2 Share(float x, float y, float wide, float deep) => new(whole.Position + (new Vector2(x, y) / Usual * whole.Size), new Vector2(wide, deep) / Usual * whole.Size);

    /// <summary>So far from the middle of the field. On a small one everything lies closer together.</summary>
    private Vector2 Near(float x, float y) => Heart + (new Vector2(x, y) * (whole.Size / Usual).Min(Vector2.One));

    /// <summary>The same, but so far towards the others, and so far to one side of the way there.</summary>
    private Vector2 Down(float ahead, float aside)
    {
        Vector2 way = ((Vector2)Towards).Normalized();
        Vector2 from = (way * ahead) - (way.Orthogonal() * aside);
        return Near(from.X, from.Y);
    }

    /// <summary>How far a point is from the straight line between the gate and another one.</summary>
    private float AwayFromTheWay(Vector2 at, Vector2 to) => at.DistanceTo(Geometry2D.GetClosestPointToSegment(at, gate, to));

    /// <summary>Where the way from the place leaves the field, down to where the others came from.</summary>
    /// <param name="part">From 0 to 1, along the edge.</param>
    private Vector2 Exit(float part) => Towards.Y == 0 ? new Vector2(whole.Position.X - 1, whole.Size.Y * part)
        : new Vector2(whole.Size.X * (Towards.X == 0 ? part : 0.7f + (0.3f * part)), whole.End.Y + 1);

    /// <summary>Where a smaller way leaves the field, over an edge that nobody comes from.</summary>
    private Vector2 SideExit(float part) => Towards.Y == 0 ? new Vector2(whole.End.X * part, whole.End.Y + 1) : new Vector2(whole.End.X + 1, whole.End.Y * part);

    /// <summary>The ways lead to the end of the others, or to the edge on the left where that is the upper end.</summary>
    private Vector2I Towards => attackers.Y > 0 ? attackers : new Vector2I(-1, 0);

    /// <summary>The same colour, as far as it can be seen here.</summary>
    private Color Seen(Color color) => new(color, color.A * _clear);
}
