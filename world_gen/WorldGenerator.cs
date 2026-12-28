using Godot;
using System;
using BotanicGarden.Common;
using System.Linq;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Net.Http.Headers;
using System.ComponentModel;

namespace BotanicGarden.WorldGen;

public static class WorldGenerator
{
    internal const ushort IGNORE_IDX = ushort.MaxValue;
    internal const ushort VOID_IDX = 1;
    internal const ushort AIR_IDX = 0;
    internal const ushort WATER_IDX = 2;
    internal const ushort STEAM_IDX = 4;
    internal const ushort DIRT_IDX = 6144;
    internal const ushort STONE_IDX = 2048;
    internal const ushort WOOD_IDX = 2049;
    internal static readonly ushort[] LAND_SEEDS_IDX = [4096, 4101];
    internal static readonly ushort[] WATER_SEEDS_IDX = [];
    internal static readonly ushort[] GRASS_SEEDS_IDX = [10241, 10242, 10243, 10244];

    #region World Manipulation Helpers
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

    private static int ScatterModel(
        ushort[] world,
        Vector3I gridSize,
        Vector2I posMin,
        Vector2I posMax,
        int[,] heightMap,
        Model model,
        int count,
        int verticalOffset,
        ushort[] allowedSpawnBlockTypes,
        ushort[] allowedReplaceBlockTypes,
        ushort[] ignoreCopyBlockTypes,
        bool randomizeRotation,
        int maxFail
    )
    {
        Random random = new();
        int failCount = 0;

        Rect2I bounds = new(posMin, posMax);
        for (int i = 0; i < count + Math.Min(failCount, maxFail); ++i)
        {
            int x = random.Next(gridSize.X);
            int z = random.Next(gridSize.Z);
            
            if (!bounds.HasPoint(new Vector2I(x, z)))
            {
                failCount++;
                continue;
            }

            int y = heightMap[x, z] + verticalOffset;
            var position = new Vector3I(x, y, z);
            
            if (!PasteModel(world, gridSize, position, model, allowedSpawnBlockTypes, allowedReplaceBlockTypes, ignoreCopyBlockTypes, randomizeRotation)) failCount++;
        }
        return count - failCount;
    }

    // private static int 

    #endregion

    #region Generation Helpers

    private static void GenerateLandmassAndWater(
        ushort[] world,
        Vector3I gridSize,
        int[,] heightMap,
        int[,] ceilingMap,
        int VoxelCount,
        int waterLevel
    )
    {
        for (var i = 0; i < VoxelCount; i++)
        {
            var x = i % gridSize.X;
            var y = i / gridSize.X % gridSize.Y;
            var z = i / (gridSize.X * gridSize.Y);
            var idx = i * 4;

            if (y <= heightMap[x, z]) world[idx] = DIRT_IDX;
            else if (y <= waterLevel) world[idx] = WATER_IDX;
            else if (y >= ceilingMap[x, z]) world[idx] = VOID_IDX;
            else if (y < ceilingMap[x, z] && y >= ceilingMap[x, z] - 2 && GD.Randf() < 0.80) {
                // .a = random 0..255; the render shader turns it into an alpha
                var alphaSeed = (ushort)GD.RandRange(0, 255);
                CopyBlock(world, i, [STEAM_IDX, 0, 0, alphaSeed]);
            }
            else world[idx] = AIR_IDX;
        }
    }


    // Todo:
    // - fix model (round corners)
    // - use one model with rotations
    // -- add vertical connectors
    // -- abstract into a function that spawns objects in a line?
    private static void GeneratePerimiterFence(
        ushort[] world,
        Vector3I gridSize,
        int[,] heightMap
    )
    {
        {
            Vector3I fencePicketSize = new(5, 20, 2);
            int fencePicketCount = fencePicketSize.X * fencePicketSize.Y * fencePicketSize.Z;
            var fencePicketData = new ushort[4 * fencePicketCount];

            for (int i = 0; i < fencePicketCount; ++i) fencePicketData[4*i] = WOOD_IDX;
            // var corners = new Vector3I[4];
            var corners = new Vector3I[2*fencePicketSize.Z];
            for (int z = 0; z < fencePicketSize.Z; z++)
            {
                int idxL = CoordsToNo(new Vector3I(0,                   fencePicketSize.Y-1, z), fencePicketSize);
                int idxR = CoordsToNo(new Vector3I(fencePicketSize.X-1, fencePicketSize.Y-1, z), fencePicketSize);
                fencePicketData[4*idxL] = IGNORE_IDX;
                fencePicketData[4*idxR] = IGNORE_IDX;
            }

            var fencePicket = new Model(
                new Vector3I(1, 5, 2),
                fencePicketSize,
                fencePicketData
            );

            // PasteModel(world, gridSize, new Vector3I((gridSize/2).X, heightMap[(gridSize/2).X, (gridSize/2).Z], (gridSize/2).Z), fencePicket, [AIR_IDX], [DIRT_IDX, AIR_IDX, WATER_IDX], []);
        }

        // old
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
    }
    private static int[] SmartScatter(
        ushort[] world,
        Vector3I gridSize,
        int[,] heightMap,
        double regionCount,
        Model[] models,
        double modelCountPerRegion,
        int verticalOffset,
        ushort[] allowedSpawnBlockTypes,
        ushort[] allowedReplaceBlockTypes,
        ushort[] ignoreCopyBlockTypes,
        int ignorePerimeterWidth = 0,
        bool randomizeRotation = false,
        int maxFail = 20
    )
    {
        if (models.Length == 0) return [];

        double modelCountPerType = modelCountPerRegion * regionCount / models.Length;
        var counts = new int[models.Length];

        Vector2I posMin = new (ignorePerimeterWidth, ignorePerimeterWidth);
        Vector2I posMax = new(gridSize.X - ignorePerimeterWidth - 1, gridSize.Z - ignorePerimeterWidth - 1);

        for (int i = 0; i < models.Length; i++)
        {
            var model = models[i];
            counts[i] = ScatterModel(world, gridSize, posMin, posMax, heightMap, model, (int)Math.Ceiling(modelCountPerType), 1, allowedSpawnBlockTypes, allowedReplaceBlockTypes, ignoreCopyBlockTypes, randomizeRotation, maxFail);
        }
        return counts;
    }

    private static int[] GenerateRocks(
        ushort[] world,
        Vector3I gridSize,
        int[,] heightMap,
        double regionCount
    )
    {
        Model[] rocks = Model.rocks;
        int countPerRegion = 32;
        int verticalOffset = 1;
        return SmartScatter(world, gridSize, heightMap, regionCount, rocks, countPerRegion, verticalOffset, [AIR_IDX, DIRT_IDX, WATER_IDX], [AIR_IDX, DIRT_IDX, WATER_IDX], [], 0, true);
    }

    private static int[] GenerateLandSeeds(
        ushort[] world,
        Vector3I gridSize,
        int[,] heightMap,
        double regionCount
    )
    {
        Model[] landSeeds = [.. LAND_SEEDS_IDX.Select(
            SEED_IDX => new Model (
                new Vector3I(0,0,0),
                new Vector3I(1,1,1),
                [SEED_IDX,1,1,1]
            )
        )];
        int countPerRegion = 96;
        int verticalOffset = 0;
        return SmartScatter(world, gridSize, heightMap, regionCount, landSeeds, countPerRegion, verticalOffset, [AIR_IDX], [AIR_IDX], [], 5, false);
    }

    private static int[] GenerateWaterSeeds(
        ushort[] world,
        Vector3I gridSize,
        int[,] heightMap,
        double regionCount
    )
    {
        Model[] waterSeeds = [.. WATER_SEEDS_IDX.Select(
            SEED_IDX => new Model (
                new Vector3I(0,1,0),
                new Vector3I(1,2,1),
                [IGNORE_IDX,1,1,1, SEED_IDX,1,1,1]
            )
        )];
        int countPerRegion = 96;
        int verticalOffset = 0;
        return SmartScatter(world, gridSize, heightMap, regionCount, waterSeeds, countPerRegion, verticalOffset, [WATER_IDX], [WATER_IDX], [], 5, false);
    }

    private static int[] GenerateGrass(
        ushort[] world,
        Vector3I gridSize,
        int[,] heightMap,
        double regionCount
    )
    {
        Model[] grassSeeds = [.. GRASS_SEEDS_IDX.Select(
            SEED_IDX => new Model (
                new Vector3I(0,1,0),
                new Vector3I(1,2,1),
                [IGNORE_IDX,1,1,1, SEED_IDX,1,1,1]
            )
        )];
        int countPerRegion = 16384;
        int verticalOffset = 0;
        return SmartScatter(world, gridSize, heightMap, regionCount, grassSeeds, countPerRegion, verticalOffset, [AIR_IDX], [AIR_IDX], [], 0, false);
    }

    #endregion

    public static ushort[] Generate(
        Vector3I gridSize,
        int minTerrainHeight,
        int maxTerrainHeight,
        int waterLevel
    )
    {
        int VoxelCount = gridSize.X * gridSize.Z * gridSize.Y;
        int terrainHeight = maxTerrainHeight - minTerrainHeight;
        int ceilingHeight = 20;

        Vector3I regionSize = new(128, 1, 128);
        double regionCount = 1.0 * (gridSize.X * gridSize.Z) / (regionSize.X * regionSize.Z);

        var world = new ushort[VoxelCount * 4];

        // Generate Height map and Ceiling map
        var map = DiamondSquare.Generate(gridSize.X, gridSize.Z, DiamondSquare.StartIterForRegionSize(gridSize.X, gridSize.Z, 128));
        DiamondSquare.Standardize(map, gridSize.X, gridSize.Z, .175f);
        int[,] heightMap  = map.Convert(x => (int)((x * terrainHeight) + minTerrainHeight));
        int[,] ceilingMap = map.Convert(x => (int)((x * ceilingHeight) + (gridSize.Y - ceilingHeight)));

        GenerateLandmassAndWater(world, gridSize, heightMap, ceilingMap, VoxelCount, waterLevel);
        GeneratePerimiterFence(world, gridSize, heightMap);
        // change rock models to be more unique
        GenerateRocks(world, gridSize, heightMap, regionCount);
        GenerateLandSeeds(world, gridSize, heightMap, regionCount);
        GenerateWaterSeeds(world, gridSize, heightMap, regionCount);
        GenerateGrass(world, gridSize, heightMap, regionCount);

        return world;
    }
}
