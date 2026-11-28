using Godot;
using System;

namespace BotanicGarden.WorldGen;

public class Model(Vector3I origin, Vector3I size, ushort[] data)
{
    public Vector3I origin = origin;
    public Vector3I size = size;
    public ushort[] data = data;

    public override string ToString()
    {
        return $"origin: {origin}\nsize{size}\ndata{string.Join(", ", data)}";
    }

    #region Rotations and mirrors

    private Model Transform(Vector3I newSize, Func<int, int, int, Vector3I> map)
    {
        var newData = new ushort[data.Length];
        for (int z = 0; z < size.Z; ++z)
        {
            for (int y = 0; y < size.Y; ++y)
            {
                for (int x = 0; x < size.X; ++x)
                {
                    Vector3I to = map(x, y, z);
                    int from = 4 * (x + (y + z * size.Y) * size.X);
                    int dest = 4 * (to.X + (to.Y + to.Z * newSize.Y) * newSize.X);
                    newData[dest    ] = data[from    ];
                    newData[dest + 1] = data[from + 1];
                    newData[dest + 2] = data[from + 2];
                    newData[dest + 3] = data[from + 3];
                }
            }
        }
        return new Model(map(origin.X, origin.Y, origin.Z), newSize, newData);
    }

    public Model RotateX90()  => Transform(new(size.X, size.Z, size.Y), (x, y, z) => new(x, size.Z - 1 - z, y));
    public Model RotateX180() => Transform(size, (x, y, z) => new(x, size.Y - 1 - y, size.Z - 1 - z));
    public Model RotateX270() => Transform(new(size.X, size.Z, size.Y), (x, y, z) => new(x, z, size.Y - 1 - y));

    public Model RotateY90()  => Transform(new(size.Z, size.Y, size.X), (x, y, z) => new(z, y, size.X - 1 - x));
    public Model RotateY180() => Transform(size, (x, y, z) => new(size.X - 1 - x, y, size.Z - 1 - z));
    public Model RotateY270() => Transform(new(size.Z, size.Y, size.X), (x, y, z) => new(size.Z - 1 - z, y, x));

    public Model RotateZ90()  => Transform(new(size.Y, size.X, size.Z), (x, y, z) => new(size.Y - 1 - y, x, z));
    public Model RotateZ180() => Transform(size, (x, y, z) => new(size.X - 1 - x, size.Y - 1 - y, z));
    public Model RotateZ270() => Transform(new(size.Y, size.X, size.Z), (x, y, z) => new(y, size.X - 1 - x, z));

    public Model MirrorX() => Transform(size, (x, y, z) => new(size.X - 1 - x, y, z));
    public Model MirrorY() => Transform(size, (x, y, z) => new(x, size.Y - 1 - y, z));
    public Model MirrorZ() => Transform(size, (x, y, z) => new(x, y, size.Z - 1 - z));

    public Model RandomOrientation()
    {
        Random random = new();
        Model m = random.Next(6) switch
        {
            0 => this,
            1 => RotateX90(),
            2 => RotateX180(),
            3 => RotateX270(),
            4 => RotateZ90(),
            _ => RotateZ270(),
        };
        m = random.Next(4) switch
        {
            0 => m,
            1 => m.RotateY90(),
            2 => m.RotateY180(),
            _ => m.RotateY270(),
        };
        if (random.Next(2) == 1) m = m.MirrorX();
        return m;
    }

    #endregion

    #region Rocks

    private const ushort STONE_IDX = WorldGenerator.STONE_IDX;
    private const ushort IGNORE_IDX = WorldGenerator.IGNORE_IDX;

    public static readonly Model[] rocks = [
        // 2x2 chipped cube
        new Model(
            new Vector3I(1, 1, 1),
            new Vector3I(2, 2, 2),
            [
                STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,
                STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,

                STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,
                STONE_IDX ,0,0,0, IGNORE_IDX,0,0,0
            ]
        ),

        // 2x2 wedge
        new Model(
            new Vector3I(1, 1, 1),
            new Vector3I(2, 2, 2),
            [
                STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,
                STONE_IDX ,0,0,0, IGNORE_IDX,0,0,0,

                STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,
                STONE_IDX ,0,0,0, IGNORE_IDX,0,0,0
            ]
        ),

        // 3x3 round boulder
        new Model(
            new Vector3I(1, 1, 1),
            new Vector3I(3, 3, 3),
            [
                IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, IGNORE_IDX,0,0,0,
                STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,
                IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, IGNORE_IDX,0,0,0,

                STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,
                STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,
                STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,

                IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, IGNORE_IDX,0,0,0,
                STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,
                IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, IGNORE_IDX,0,0,0
            ]
        ),

        // 3x3 flat slab
        new Model(
            new Vector3I(1, 1, 1),
            new Vector3I(3, 3, 3),
            [
                STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,
                IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,
                IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0,

                STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,
                STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,
                IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, IGNORE_IDX,0,0,0,

                STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,
                STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, IGNORE_IDX,0,0,0,
                IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0
            ]
        ),

        // 3x3 dented chunk
        new Model(
            new Vector3I(1, 1, 1),
            new Vector3I(3, 3, 3),
            [
                STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, IGNORE_IDX,0,0,0,
                STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, IGNORE_IDX,0,0,0,
                IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0,

                STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,
                STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,
                IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,

                STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,
                STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, IGNORE_IDX,0,0,0,
                IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, IGNORE_IDX,0,0,0
            ]
        ),

        // 3x3 leaning rock
        new Model(
            new Vector3I(1, 1, 1),
            new Vector3I(3, 3, 3),
            [
                IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,
                IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0,
                IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0,

                STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,
                IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,
                IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0,

                STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, IGNORE_IDX,0,0,0,
                STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,
                IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0
            ]
        ),

        // 5x5 round boulder
        new Model(
            new Vector3I(2, 2, 2),
            new Vector3I(5, 5, 5),
            [
                IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0,
                IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, IGNORE_IDX,0,0,0,
                IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, IGNORE_IDX,0,0,0,
                IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, IGNORE_IDX,0,0,0,
                IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0,

                IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, IGNORE_IDX,0,0,0,
                STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,
                STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,
                STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,
                IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0,

                IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, IGNORE_IDX,0,0,0,
                STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,
                STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,
                STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,
                IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, IGNORE_IDX,0,0,0,

                IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, IGNORE_IDX,0,0,0,
                STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,
                STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, IGNORE_IDX,0,0,0,
                STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,
                IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, IGNORE_IDX,0,0,0,

                IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0,
                IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, IGNORE_IDX,0,0,0,
                IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, IGNORE_IDX,0,0,0,
                IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0,
                IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0
            ]
        ),

        // 5x5 flat slab
        new Model(
            new Vector3I(2, 2, 2),
            new Vector3I(5, 5, 5),
            [
                IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, IGNORE_IDX,0,0,0,
                IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,
                IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,
                IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, IGNORE_IDX,0,0,0,
                IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0,

                STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,
                STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,
                STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,
                IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,
                IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0,

                STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,
                STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,
                STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,
                IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,
                IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0,

                STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,
                STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,
                STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,
                IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,
                IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0,

                IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, IGNORE_IDX,0,0,0,
                STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, IGNORE_IDX,0,0,0,
                STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0,
                IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0,
                IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0
            ]
        ),

        // 5x5 leaning rock
        new Model(
            new Vector3I(2, 2, 2),
            new Vector3I(5, 5, 5),
            [
                IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0,
                IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0,
                IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0,
                IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0,
                IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0,

                IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, IGNORE_IDX,0,0,0,
                IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, IGNORE_IDX,0,0,0,
                IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,
                IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, IGNORE_IDX,0,0,0,
                IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0,

                IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, IGNORE_IDX,0,0,0,
                IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,
                IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,
                IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,
                IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, IGNORE_IDX,0,0,0,

                IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0,
                IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, IGNORE_IDX,0,0,0,
                IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,
                IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,
                IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, IGNORE_IDX,0,0,0,

                IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0,
                IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0,
                IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0,
                IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0,
                IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0
            ]
        ),

        // 5x5 split rock
        new Model(
            new Vector3I(2, 2, 2),
            new Vector3I(5, 5, 5),
            [
                IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0,
                IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, IGNORE_IDX,0,0,0,
                IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, IGNORE_IDX,0,0,0,
                IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, IGNORE_IDX,0,0,0,
                IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0,

                IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, IGNORE_IDX,0,0,0,
                STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,
                STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,
                STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,
                IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, IGNORE_IDX,0,0,0,

                STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,
                STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,
                STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,
                STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,
                STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,

                IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, IGNORE_IDX,0,0,0,
                STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,
                STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,
                STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0,
                IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, IGNORE_IDX,0,0,0,

                IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0,
                IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, IGNORE_IDX,0,0,0,
                IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, STONE_IDX ,0,0,0, IGNORE_IDX,0,0,0,
                IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, IGNORE_IDX,0,0,0, STONE_IDX ,0,0,0, IGNORE_IDX,0,0,0,
                IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0, IGNORE_IDX,0,0,0
            ]
        ),
    ];

    #endregion
}
