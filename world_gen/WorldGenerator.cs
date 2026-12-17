using Godot;
using System;
using BotanicGarden.Common;
using System.Linq;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace BotanicGarden.WorldGen;

/**
 * To add a new flower add it to the seeds_idx | works for flowers on land NOT IN WATER
 */
public static class WorldGenerator
{
    internal const ushort WATER_IDX = 2;
    internal const ushort DIRT_IDX = 6144;
    internal const ushort STONE_IDX = 2048;
    internal const ushort WOOD_IDX = 2049;
    internal const ushort AIR_IDX = 0;
    internal const ushort VOID_IDX = 1;
    internal static readonly ushort[] LAND_SEEDS_IDX = [4096, 4101];
    internal static readonly ushort[] WATER_SEEDS_IDX = [];
    internal const ushort IGNORE_IDX = ushort.MaxValue;
    internal static readonly ushort[] GRASS_SEEDS = [10241, 10242, 10243, 10244];

    private static int CoordsToNo(Vector3I coords, Vector3I size)
    {
        Debug.Assert(InBounds(coords, size));
        var index = coords.X + (coords.Y  + coords.Z * size.Y) * size.X;
        return index;
    }

    private static Vector3I NoToCoords(int index, Vector3I gridSize)
    {
        var x = index % gridSize.X;
        var y = index / gridSize.X % gridSize.Y;
        var z = index / (gridSize.X * gridSize.Y);
        var v = new Vector3I(x, y, z);
        return v;
    }

    private static bool InBounds(Vector3I c, Vector3I size)
    {
        return c.X >= 0 && c.X < size.X &&
               c.Y >= 0 && c.Y < size.Y &&
               c.Z >= 0 && c.Z < size.Z;
    }

    private static bool BlockInBlockList(ushort block, ushort[] blockList)
    {
        foreach(var b in blockList) if (block == b) return true;
        return false;
    }

    private static void CopyBlock(ushort[]toTable, int toNumber, ushort[] fromTable, int fromNumber = 0)
    {
        toTable[4 * toNumber    ] = fromTable[4 * fromNumber    ];
        toTable[4 * toNumber + 1] = fromTable[4 * fromNumber + 1];
        toTable[4 * toNumber + 2] = fromTable[4 * fromNumber + 2];
        toTable[4 * toNumber + 3] = fromTable[4 * fromNumber + 3];
    }

    private static bool PasteModel(
        ushort[] world,
        Vector3I gridSize,
        Vector3I position,
        Model model,
        ushort[] allowedSpawnBlockTypes,
        ushort[] allowedReplaceBlockTypes,
        ushort[] ignoreCopyBlockTypes,
        bool randomizeRotation = false
    )
    {
        if (!InBounds(position, gridSize)) return false;
        ushort spawnBlock = world[4 * CoordsToNo(position, gridSize)];
        if (!BlockInBlockList(spawnBlock, allowedSpawnBlockTypes)) return false;
        
        ignoreCopyBlockTypes = [..ignoreCopyBlockTypes, IGNORE_IDX];

        if (randomizeRotation) model = model.RandomOrientation();

        var minWorld = position;
        var maxWorld = gridSize - position;

        var minModel = model.origin;
        var maxModel = model.size - model.origin;

        var min = -new Vector3I(
            Math.Min(minWorld.X, minModel.X),
            Math.Min(minWorld.Y, minModel.Y),
            Math.Min(minWorld.Z, minModel.Z)
        );
        var max = new Vector3I(
            Math.Min(maxWorld.X, maxModel.X),
            Math.Min(maxWorld.Y, maxModel.Y),
            Math.Min(maxWorld.Z, maxModel.Z)
        );

        for (int x = min.X; x < max.X; ++x)
        {
            for (int y = min.Y; y < max.Y; ++y)
            {
                for (int z = min.Z; z < max.Z; ++z)
                {
                    var p = new Vector3I(x, y, z);
                    Vector3I coordsWorld = p + position;
                    Vector3I coordsModel = p + model.origin;
                    int noWorld = CoordsToNo(coordsWorld, gridSize);
                    int noModel = CoordsToNo(coordsModel, model.size);

                    if (!BlockInBlockList(world[4 * noWorld], allowedReplaceBlockTypes)) continue;
                    if (BlockInBlockList(model.data[4 * noModel], ignoreCopyBlockTypes)) continue;
                    CopyBlock(world, noWorld, model.data, noModel);
                }
            }
        }

        return true;
    }

    public static int ScatterModel(
        ushort[] world,
        Vector3I gridSize,
        Model model,
        int count,
        int verticalOffset,
        int[,] heightMap,
        ushort[] allowedSpawnBlockTypes,
        ushort[] allowedReplaceBlockTypes,
        ushort[] ignoreCopyBlockTypes,
        bool randomizeRotation = false,
        int maxFail = 20
    )
    {
        Random random = new();
        int successCount = 0;
        int failCount = 0;
        for (int i = 0; i < count; ++i)
        {
            int x = random.Next(gridSize.X);
            int z = random.Next(gridSize.Z);
            int y = heightMap[x, z] + verticalOffset;

            var position = new Vector3I(x, y, z);


            if (PasteModel(world, gridSize, position, model, allowedSpawnBlockTypes, allowedReplaceBlockTypes, ignoreCopyBlockTypes, randomizeRotation))
            {
                successCount++;
            } else
            {
                failCount++;
                if (failCount < maxFail) --i;
            }
        }
        return successCount;
    }

    public static ushort[] Generate(
        Vector3I gridSize,
        int minTerrainHeight,
        int maxTerrainHeight,
        int waterLevel
        // float waterPercentage
    )
    {
        int VoxelCount = gridSize.X * gridSize.Z * gridSize.Y;
        int terrainHeight = maxTerrainHeight - minTerrainHeight;
        int ceilingHeight = 20;
        // int ceilingHeight = 8;
        // int ceilingHeight = 0;
        // int waterLevel = minTerrainHeight + (int)Math.Floor(terrainHeight * waterPercentage);

        Vector3I regionSize = new(128, 1, 128);
        double regionCount = 1.0 * (gridSize.X * gridSize.Z) / (regionSize.X * regionSize.Z);

        var world = new ushort[VoxelCount * 4];

        #region Generate Height Map

        var map = DiamondSquare.Generate(gridSize.X, gridSize.Z, DiamondSquare.StartIterForRegionSize(gridSize.X, gridSize.Z, 128));
        DiamondSquare.Standardize(map, gridSize.X, gridSize.Z, .175f);
        int[,] heightMap  = map.Convert(x => (int)((x * terrainHeight) + minTerrainHeight));
        int[,] ceilingMap = map.Convert(x => (int)((x * ceilingHeight) + (gridSize.Y - ceilingHeight)));

        // GD.PrintS(ceilingMap);

        #endregion

        #region Generate Landmass and Water

        for (var i = 0; i < VoxelCount; i++)
        {
            var x = i % gridSize.X;
            var y = i / gridSize.X % gridSize.Y;
            var z = i / (gridSize.X * gridSize.Y);
            var idx = i * 4;

            if (y <= heightMap[x, z])       world[idx] = DIRT_IDX;
            else if (y <= waterLevel)       world[idx] = WATER_IDX;
            else if (y >= ceilingMap[x, z]) world[idx] = VOID_IDX;
            else                            world[idx] = AIR_IDX;
        }
        #endregion

        // // This is to help steam spread faster over land
        // #region Generate Void Stairs at the Top of the World

        // for (int x = 0; x < gridSize.X; ++x)
        // {
        //     for (int z = 0; z < gridSize.Z; ++z)
        //     {
        //         int y = gridSize.Y - 1;
        //         if (heightMap[x, z] <= waterLevel)
        //         {
        //             int i = CoordsToNo(new Vector3I(x, y, z), gridSize);
        //             CopyBlock(world, i, [VOID_IDX, 0, 0, 0]);
        //         }
        //     }
        // }

        // #endregion

        // // Todo: wth do i do with this
        #region Generate Perimeter Fence

        {
            Vector3I fencePicketSize = new(2, 20, 5);
            int fencePicketCount = fencePicketSize.X * fencePicketSize.Y * fencePicketSize.Z;
            var fencePicketData = new ushort[4 * fencePicketCount];

            for (int i = 0; i < fencePicketCount; ++i) fencePicketData[4*i] = WOOD_IDX;

            var fencePicket = new Model(
                new Vector3I(1, 5, 2),
                fencePicketSize,
                fencePicketData
            );
            {
                var startPosition = new Vector2I(3, 8);
                var offset = new Vector2I(0, 7);
                for (int i = 0; i < gridSize.Z/offset.Y; ++i)
                {
                    Vector2I xz = startPosition + offset * i;
                    var position = new Vector3I(xz.X, heightMap[xz.X, xz.Y]+1, xz.Y);
                    // GD.PrintS(position);
                    PasteModel(world, gridSize, position, fencePicket, [AIR_IDX], [DIRT_IDX, AIR_IDX, WATER_IDX], []);
                }
            }
            {
                var startPosition = new Vector2I(gridSize.X - 3, 8);
                var offset = new Vector2I(0, 7);
                for (int i = 0; i < gridSize.Z/offset.Y; ++i)
                {
                    Vector2I xz = startPosition + offset * i;
                    var position = new Vector3I(xz.X, heightMap[xz.X, xz.Y]+1, xz.Y);
                    // GD.PrintS(position);
                    PasteModel(world, gridSize, position, fencePicket, [AIR_IDX], [DIRT_IDX, AIR_IDX, WATER_IDX], []);
                }
            }
        }

        {
            Vector3I fencePicketSize = new(5, 20, 2);
            int fencePicketCount = fencePicketSize.X * fencePicketSize.Y * fencePicketSize.Z;
            var fencePicketData = new ushort[4 * fencePicketCount];

            for (int i = 0; i < fencePicketCount; ++i) fencePicketData[4*i] = WOOD_IDX;

            var fencePicket = new Model(
                new Vector3I(1, 5, 2),
                fencePicketSize,
                fencePicketData
            );

            {
                var startPosition = new Vector2I(8, 3);
                var offset = new Vector2I(7, 0);
                for (int i = 0; i < gridSize.X/offset.X; ++i)
                {
                    Vector2I xz = startPosition + offset * i;
                    var position = new Vector3I(xz.X, heightMap[xz.X, xz.Y]+1, xz.Y);
                    // GD.PrintS(position);
                    PasteModel(world, gridSize, position, fencePicket, [AIR_IDX], [DIRT_IDX, AIR_IDX, WATER_IDX], []);
                }
            }
            {
                var startPosition = new Vector2I(8, gridSize.X - 3);
                var offset = new Vector2I(7, 0);
                for (int i = 0; i < gridSize.X/offset.X; ++i)
                {
                    Vector2I xz = startPosition + offset * i;
                    var position = new Vector3I(xz.X, heightMap[xz.X, xz.Y]+1, xz.Y);
                    GD.PrintS(position);
                    PasteModel(world, gridSize, position, fencePicket, [AIR_IDX], [DIRT_IDX, AIR_IDX, WATER_IDX], []);
                }
            }
        }

        #endregion

        // Todo: implement
        #region Generate Lampposts
        #endregion

        // Todo: add new rock models
        #region Scatter rocks

        // new Model(
        //     new Vector3I(1, 1, 1),
        //     new Vector3I(3, 3, 3),
        //     [
        //         AIR_IDX  ,0,0,0, STONE_IDX,0,0,0, STONE_IDX,0,0,0,
        //         STONE_IDX,0,0,0, AIR_IDX  ,0,0,0, STONE_IDX,0,0,0,
        //         STONE_IDX,0,0,0, STONE_IDX,0,0,0, STONE_IDX,0,0,0,

        //         AIR_IDX  ,0,0,0, STONE_IDX,0,0,0, STONE_IDX,0,0,0,
        //         AIR_IDX  ,0,0,0, STONE_IDX,0,0,0, STONE_IDX,0,0,0,
        //         STONE_IDX,0,0,0, AIR_IDX  ,0,0,0, AIR_IDX  ,0,0,0,

        //         STONE_IDX,0,0,0, STONE_IDX,0,0,0, AIR_IDX  ,0,0,0,
        //         STONE_IDX,0,0,0, STONE_IDX,0,0,0, STONE_IDX,0,0,0,
        //         AIR_IDX  ,0,0,0, STONE_IDX,0,0,0, STONE_IDX,0,0,0
        //     ]
        // )

        Model[] rocks = Model.rocks;

        const double rocksCountPerRegion = 32;
        if (rocks.Length != 0)
        {
            double rocksCountPerRockType = rocksCountPerRegion * regionCount / rocks.Length;
            foreach (var rock in rocks)
            {
                int count = ScatterModel(world, gridSize, rock, (int)Math.Ceiling(rocksCountPerRockType), 1, heightMap, [AIR_IDX, DIRT_IDX, WATER_IDX], [AIR_IDX, DIRT_IDX, WATER_IDX], [], true);
            }
        }

        // Paste Random rock cube (debugging)
        // var random_size = new Vector3I(20, 20, 20);
        // var random_len = random_size.X * random_size.Y * random_size.Z;
        // var random_array = new ushort[random_len];
        // var random = new Random();
        // for (int i = 0; i < random_len; ++i) random_array[i] = (random.Next() % 2 == 0) ? STONE_IDX : AIR_IDX;
        // var rock_test2 = new Model(
        //     random_size / 2,
        //     random_size,
        //     random_array
        // );
        // GD.PrintS(rock_test2);
        // PasteModel(world, gridSize, new Vector3I(128, 64, 128), rock_test2, [AIR_IDX, DIRT_IDX, WATER_IDX], [AIR_IDX, DIRT_IDX, WATER_IDX], []);

        #endregion

        #region Scatter seeds

        // Create flower models
        Model[] landFlowers = [.. LAND_SEEDS_IDX.Select(
            SEED_IDX => new Model (
                new Vector3I(0,1,0),
                new Vector3I(1,2,1),
                [IGNORE_IDX,1,1,1, SEED_IDX,1,1,1]
            )
        )];
        Model[] waterFlowers = [.. WATER_SEEDS_IDX.Select(
            SEED_IDX => new Model (
                new Vector3I(0,1,0),
                new Vector3I(1,2,1),
                [IGNORE_IDX,1,1,1, SEED_IDX,1,1,1]
            )
        )];

        // Calculate how many flowers to spawn
        const double landFlowerCountPerRegion = 64;
        const double waterFlowerCountPerRegion = 64;

        if (landFlowers.Length != 0)
        {
            double landFlowerCountPerFlowerType = landFlowerCountPerRegion * regionCount / landFlowers.Length;
            foreach (var landFlower in landFlowers)
            {
                int count = ScatterModel(world, gridSize, landFlower, (int)Math.Ceiling(landFlowerCountPerFlowerType), 1, heightMap, [AIR_IDX], [DIRT_IDX, AIR_IDX], []);
            }
        }
        if (waterFlowers.Length != 0)
        {
            double waterFlowerCountPerFlowerType = waterFlowerCountPerRegion * regionCount / waterFlowers.Length;
            foreach (var waterFlower in waterFlowers){
                int count = ScatterModel(world, gridSize, waterFlower, (int)Math.Ceiling(waterFlowerCountPerFlowerType), 1, heightMap, [AIR_IDX], [DIRT_IDX, WATER_IDX], []);
            }
        }
        
        #endregion

        #region Scatter grass

        // Create flower models
        Model[] grass = [.. GRASS_SEEDS.Select(
            SEED_IDX => new Model (
                new Vector3I(0,1,0),
                new Vector3I(1,2,1),
                [IGNORE_IDX,1,1,1, SEED_IDX,1,1,1]
            )
        )];
        
        const double grassCountPerRegion = 16384;
        // const double grassCountPerRegion = 0;

        if (grass.Length != 0)
        {
            double landGrassCountPerFlowerType = grassCountPerRegion * regionCount / grass.Length;
            foreach (var landFlower in grass)
            {
                int count = ScatterModel(world, gridSize, landFlower, (int)Math.Ceiling(landGrassCountPerFlowerType), 1, heightMap, [AIR_IDX], [DIRT_IDX, AIR_IDX], []);
            }
        }
        
        #endregion
        
        return world;
    }
}
