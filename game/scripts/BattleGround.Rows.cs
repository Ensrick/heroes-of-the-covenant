using Covenant.Core.Definitions;
using Godot;

namespace Covenant.Game;

/// <summary>
/// What stands in rows behind the two far edges of the field: the houses, tents or fences of the place, or a hedge, and
/// woods, rocks and reeds where the map shows them. Nobody is behind it, so it hides nobody.
/// </summary>
internal sealed partial class BattleGround
{
    private static readonly Color Leaves = new("4c7538");

    private void AddRows(List<(float Depth, Action Draw)> things)
    {
        foreach (bool isRight in (bool[])[false, true])
        {
            float length = isRight ? _field.Size.X : _field.Size.Y;
            AddFront(things, isRight, length);
            for (int row = 0; row < 4; row++)
            {
                float every = 1.7f + (0.25f * row);
                for (int number = 0; (number * every) - 3 < length + 3; number++)
                {
                    uint chance = LandPainter.HashOf((number * 13) + row, (int)(_seed % 100003) + (isRight ? 7 : 3));
                    float along = (number * every) - 3 + (0.9f * Part(chance, 1));
                    AddWild(things, Behind(isRight, along, 1.3f + (1.75f * row) + (0.9f * Part(chance, 2))), row, chance);
                }
            }

            AddOwn(things, isRight, length);
        }
    }

    /// <summary>A point behind one of the far edges.</summary>
    /// <param name="isRight">Behind the edge at the upper right, or the one at the upper left.</param>
    /// <param name="along">From the farthest corner of the field, in tiles.</param>
    /// <param name="far">How far behind the edge.</param>
    private Vector2 Behind(bool isRight, float along, float far) => _field.Position + (isRight ? new Vector2(along, -far) : new Vector2(-far, along));

    /// <summary>The line right behind the edge: a fence, stakes, or a hedge with gaps.</summary>
    private void AddFront(List<(float Depth, Action Draw)> things, bool isRight, float length)
    {
        const float Piece = 2.6f;
        PlaceShape? place = _place?.Shape;
        for (int number = 0; number * Piece < length; number++)
        {
            uint chance = LandPainter.HashOf(number, (int)(_seed % 100003) + (isRight ? 17 : 13));
            (Vector2 from, Vector2 to) = (Behind(isRight, number * Piece, 0.75f), Behind(isRight, (number + 1) * Piece, 0.75f));
            Vector2 middle = (from + to) / 2;
            if (!IsDry(from) || !IsDry(to) || !IsDry(middle))
            {
                continue;
            }

            switch (place)
            {
                case PlaceShape.Pasture:
                case PlaceShape.Fields or PlaceShape.Village when chance % 5 != 0:
                    Add(things, middle, 0.8f, 0.2f, _ => _scenery.Fence(isRight ? from : to, isRight ? to : from, 3.6f));
                    break;
                case PlaceShape.Fort when chance % 7 != 0:
                    Add(things, middle, 1.6f, 0.2f, _ => _scenery.Palisade(Ground.ToView(from.X, from.Y), Ground.ToView(to.X, to.Y), 1.35f, 7));
                    break;
                case null when chance % 3 != 0 && ShownAt(middle).Shape is not (LandShape.Peaks or LandShape.Hills or LandShape.Reeds):
                    for (int bush = 0; bush < 2; bush++)
                    {
                        float size = 1.1f + (0.7f * Part(chance, bush));
                        Vector2 at = from.Lerp(to, 0.25f + (0.5f * bush));
                        int kind = (int)(chance % 97) + bush;
                        Add(things, at, 0.6f * size, 0.3f, spot => _scenery.Bush(spot, size, _here.Fit(Leaves, LandShape.Trees).Lerp(_here.Color, 0.3f).Lightened(0.05f * (kind % 3)), kind));
                    }

                    break;
                default:
                    break;
            }
        }
    }

    /// <summary>What the map shows at that point behind the field.</summary>
    private void AddWild(List<(float Depth, Action Draw)> things, Vector2 at, int row, uint chance)
    {
        Land land = ShownAt(at);
        int kind = (int)(chance % 97);
        if (_place is not null && row < 2 && _here.Shape == land.Shape && IsOpen(at))
        {
            // What belongs to the place stands in front.
            return;
        }

        switch (land.Shape)
        {
            case LandShape.Trees:
                float size = 2.5f + (1.5f * Part(chance, 3)) + (0.25f * row);
                Add(things, at, size, 0.3f, spot => _scenery.Tree(spot, size, land.Color, kind));
                break;
            case LandShape.Hills or LandShape.Peaks when chance % 3 != 0:
                float wide = 0.9f + (1.2f * Part(chance, 3));
                Add(things, at, 0.6f * wide, 0.4f * wide, spot => _scenery.Boulders(spot, wide, new Color("8d867b").Lerp(land.Color, 0.35f), kind));
                break;
            case LandShape.Reeds:
                if (chance % 7 == 0)
                {
                    Add(things, at, 2.6f, 0.3f, spot => _scenery.DeadTree(spot, 2.4f + Part(chance, 3), kind));
                    break;
                }

                float tall = 2 + Part(chance, 3);
                Add(things, at, 0.4f * tall, 0.3f, spot => _scenery.Reeds(spot, tall, land.Color.Lightened(0.22f)));
                break;
            case LandShape.Meadow or LandShape.Plain when _place is null ? chance % (row == 0 ? 4 : 3) == 0 : row == 3 && chance % 3 == 0:
                float high = 2.2f + (1.2f * Part(chance, 3));
                Add(things, at, high, 0.4f, spot => _scenery.Tree(spot, high, land.Fit(Leaves.Lerp(new Color("6b7f3a"), Part(chance, 4)), LandShape.Trees), kind));
                break;
            default:
                break;
        }
    }

    /// <summary>What belongs to the place itself. It stands where the map shows open land beside it.</summary>
    private void AddOwn(List<(float Depth, Action Draw)> things, bool isRight, float length)
    {
        switch (_place?.Shape)
        {
            case PlaceShape.Castle or PlaceShape.Town:
                // The wall is where the place is. From the farthest corner one sees it on both sides.
                bool hasWall = isRight != _isMirrored || _attackers is { X: 1, Y: 1 };
                if (hasWall)
                {
                    Wall(2.3f);
                }

                Row(hasWall ? 4.6f : 2.6f, 2.9f, 1.4f, 2.6f, House(4.4f));
                Row(hasWall ? 7.6f : 5.8f, 3.1f, 1.4f, 2.6f, House(4.8f));
                break;
            case PlaceShape.Village:
                Row(2.9f, 5.6f, 1.4f, 2.4f, House(4.3f));
                Row(6, 6.5f, 1.4f, 2.4f, House(4.3f));
                Row(2.4f, 7.5f, 0.6f, 1.6f, (at, _) => _scenery.Haystack(at, 1.9f));
                break;
            case PlaceShape.Fields:
                Row(2.3f, 4.2f, 0.8f, 1.9f, (at, chance) => _scenery.Haystack(at, 2 + (0.7f * Part(chance, 5))));
                Row(4.8f, 5.4f, 0.8f, 1.9f, (at, chance) => _scenery.Haystack(at, 2.2f + (0.7f * Part(chance, 5))));
                break;
            case PlaceShape.Pasture:
                Color[] hides = [new("8a5a3a"), new("e6dfd2"), new("6b4630"), new("c79a68")];
                Row(2.4f, 4.4f, 0.8f, 1.2f, (at, chance) => _scenery.Cow(at, 4.6f, hides[chance % 4], chance % 2 == 0 ? 1 : -1));
                Row(4.6f, 5.6f, 0.8f, 1.2f, (at, chance) => _scenery.Cow(at, 4.6f, hides[chance / 4 % 4], chance % 3 == 0 ? 1 : -1));
                Row(3.4f, 12, 0.8f, 1.6f, (at, _) => _scenery.Haystack(at, 2));
                break;
            case PlaceShape.Vineyard:
                foreach (float far in (float[])[1.1f, 2.5f, 3.9f, 5.3f])
                {
                    Row(far, 1.15f, 0.4f, 1.6f, (at, chance) => _scenery.VinePlant(at, 1.7f, (int)(chance % 97)), isEven: true);
                }

                break;
            case PlaceShape.Fishery:
                Row(2.2f, 5.2f, 1, 0.8f, (at, chance) => _scenery.Boat(at, 2.4f, (int)(chance % 97)));
                Row(1.4f, 2.2f, 0.4f, 0.8f, (at, chance) => _scenery.Reeds(at, 1.4f + Part(chance, 5), _here.Fit(new Color("7c8b54"), LandShape.Reeds)));
                Row(5, 8, 1.4f, 2.4f, House(3.8f));
                break;
            case PlaceShape.Mine:
                Row(2.5f, 4.3f, 1, 1.2f, (at, chance) => _scenery.Spoil(at, 2.2f, (int)(chance % 97)));
                Row(4.9f, 3.6f, 1, 1.4f, (at, chance) => _scenery.Boulders(at, 2.4f, new Color("8b847a"), (int)(chance % 97)));
                Row(1.3f, 6.4f, 0.4f, 2.2f, (at, chance) => _scenery.DeadTree(at, 2.2f, (int)(chance % 97)));
                break;
            case PlaceShape.Temple:
                Row(1.5f, 3, 0.6f, 3, (at, chance) => _scenery.Pillar(at, 2.6f, chance % 3 == 0 ? 1 : 0.8f * Part(chance, 5)), isEven: true);
                Row(1.9f, 9, 1.5f, 0.6f, (at, chance) => _scenery.FallenPillar(at, 2.4f, chance % 2 == 0 ? new Vector2(1, 0) : new Vector2(0.4f, -0.9f)));
                Row(3.9f, 2.1f, 0.6f, 3.6f, (at, chance) => _scenery.Cypress(at, 3 + (0.8f * Part(chance, 5)), _here.Fit(new Color("3d6236"), LandShape.Trees)), isEven: true);
                break;
            case PlaceShape.Camp:
                Color[] cloths = [new("a58d66"), new("8f7a5a"), new("b39a70"), new("7f7460")];
                Row(2.5f, 4.2f, 1, 1.9f, (at, chance) => _scenery.Tent(at, 2.3f + (0.4f * Part(chance, 5)), cloths[chance % 4]));
                Row(5.2f, 4.8f, 1, 1.9f, (at, chance) => _scenery.Tent(at, 2.4f, cloths[chance / 4 % 4]));
                break;
            case PlaceShape.Mound:
                Row(1.7f, 2.7f, 0.6f, 1.6f, (at, chance) => _scenery.OldStone(at, 1.9f + (0.5f * Part(chance, 5)), (int)(chance % 97)));
                Row(5, 6.4f, 2, 1.4f, (at, chance) => _scenery.Hill(at, 4.4f + Part(chance, 5), _here.Fit(new Color("6d7a4a"), LandShape.Meadow)));
                Row(3.4f, 6, 0.5f, 2.6f, (at, chance) => _scenery.DeadTree(at, 2.6f, (int)(chance % 97)));
                break;
            case PlaceShape.Fort:
                Row(3.4f, 5.6f, 1.4f, 2.4f, (at, chance) => _scenery.Home(HouseShape.Longhouse, at, 4.2f, (int)(chance % 97), 0.3f));
                Row(2.2f, 12, 0.8f, 3.4f, (at, _) => _scenery.WoodenTower(at, 0.62f, 2.5f, new Color("5b4a35")));
                break;
            case PlaceShape.Cave:
                Row(1.6f, 2.5f, 0.8f, 1.2f, (at, chance) => _scenery.Boulders(at, 1.7f + (0.9f * Part(chance, 5)), new Color("7d766d"), (int)(chance % 97)));
                Row(3.6f, 2.8f, 1.2f, 1.9f, (at, chance) => _scenery.Boulders(at, 2.9f + (1.1f * Part(chance, 5)), new Color("746d65"), (int)(chance % 89)));
                Row(2.7f, 5.4f, 0.5f, 2.8f, (at, chance) => _scenery.DeadTree(at, 2.5f + (0.6f * Part(chance, 5)), (int)(chance % 97)));
                break;
            default:
                break;
        }

        // About as many as this one after the other.
        void Row(float far, float every, float reach, float high, Action<Vector2, uint> draw, bool isEven = false)
        {
            for (int number = 0; number * every < length + 4; number++)
            {
                uint chance = LandPainter.HashOf((number * 31) + (int)(far * 10), (int)(_seed % 100003) + (isRight ? 27 : 23));
                float loose = isEven ? 0.1f : 0.5f;
                Vector2 at = Behind(isRight, ((number + 0.3f + (loose * Part(chance, 1))) * every) - 1, far + (isEven ? 0 : 0.8f * Part(chance, 2)));
                if (IsOpen(at))
                {
                    Add(things, at, high, reach, spot => draw(spot, chance));
                }
            }
        }

        Action<Vector2, uint> House(float size) => (at, chance) => _scenery.Home(_houses, at, size * (0.92f + (0.16f * Part(chance, 5))), (int)(chance % 97), 0.12f);

        void Wall(float far)
        {
            const float Half = 1.5f;
            for (float along = Half; along < length + 3; along += 2 * Half)
            {
                Vector2 at = Behind(isRight, along, far);
                if (IsOpen(at))
                {
                    Add(things, at, 1.6f, 0.5f, spot =>
                    {
                        if (Scenery.FenceOf(_houses) == FenceShape.Stakes)
                        {
                            Vector2 half = isRight ? new Vector2(Half, 0) : new Vector2(0, -Half);
                            _scenery.Palisade(Ground.ToView(spot.X - half.X, spot.Y - half.Y), Ground.ToView(spot.X + half.X, spot.Y + half.Y), 1.45f, 8, _houses.Build?.FenceColor is { } wood ? new Color(wood) : null);
                        }
                        else
                        {
                            _scenery.Rampart(spot, Half, 1.45f, isRight, _houses.Build?.FenceColor is { } stone ? new Color(stone) : null);
                        }
                    });
                }
            }
        }
    }

    /// <summary>No water and no road, so that something can stand there.</summary>
    private bool IsDry(Vector2 at) => ShownAt(at).Shape is not (LandShape.Water or LandShape.Road);

    /// <summary>Land on which people build. In woods, on hills and in marshes the land itself shows.</summary>
    private bool IsOpen(Vector2 at) => ShownAt(at).Shape is LandShape.Meadow or LandShape.Plain || (IsDry(at) && _here.Shape == ShownAt(at).Shape);

    /// <summary>From 0 to almost 1, and always the same for the same numbers.</summary>
    private static float Part(uint chance, int number) => LandPainter.HashOf((int)(chance % 1000003), number) % 997 / 997f;
}
