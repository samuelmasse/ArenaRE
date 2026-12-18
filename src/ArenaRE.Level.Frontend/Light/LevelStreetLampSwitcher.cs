namespace ArenaRE;

/// <summary>Pure city street-lamp plane toggle and distant sky object layout rules.</summary>
public static class LevelStreetLampSwitcher
{
    /// <summary>Extinguishes all lit city street lamps (<c>0x1D -> 0x1E</c>) in <paramref name="grid"/>.</summary>
    public static void ExtinguishCityStreetLamps(LevelVoxelGrid grid)
    {
        var width = Math.Clamp(grid.Meta.MapSize.X, 1, LevelVoxelGrid.GridDim);
        var height = Math.Clamp(grid.Meta.MapSize.Y, 1, LevelVoxelGrid.GridDim);
        var wallPlane = grid.WallPlane;

        for (var row = 0; row < height; row++)
        {
            var rowBase = row * LevelVoxelGrid.GridDim;

            for (var col = 0; col < width; col++)
            {
                var idx = rowBase + col;
                var word = wallPlane[idx];

                if ((word >> 8) == LevelLightConstants.WallFlatMarker
                    && (byte)(word & 0xFF) == LevelLightConstants.StreetLampLitFlat)
                {
                    wallPlane[idx] = (ushort)((LevelLightConstants.WallFlatMarker << 8)
                        | LevelLightConstants.StreetLampUnlitFlat);
                }
            }
        }
    }

    /// <summary>Ignites all city street lamps (<c>0x1E -> 0x1D</c>) and appends point light sources to <paramref name="lists"/>.</summary>
    public static void IgniteCityStreetLamps(LevelVoxelGrid grid, ref LevelLightListsData lists)
    {
        var width = Math.Clamp(grid.Meta.MapSize.X, 1, LevelVoxelGrid.GridDim);
        var height = Math.Clamp(grid.Meta.MapSize.Y, 1, LevelVoxelGrid.GridDim);
        var wallPlane = grid.WallPlane;

        for (var row = 0; row < height; row++)
        {
            var worldY = (ushort)(row * LevelVoxelGrid.TileUnits + LevelVoxelGrid.TileHalfUnits);
            var rowBase = row * LevelVoxelGrid.GridDim;

            for (var col = 0; col < width; col++)
            {
                var idx = rowBase + col;
                var word = wallPlane[idx];

                if ((word >> 8) != LevelLightConstants.WallFlatMarker)
                    continue;

                var flat = (byte)(word & 0xFF);

                if (flat == LevelLightConstants.StreetLampUnlitFlat)
                {
                    flat = LevelLightConstants.StreetLampLitFlat;
                    wallPlane[idx] = (ushort)((LevelLightConstants.WallFlatMarker << 8)
                        | LevelLightConstants.StreetLampLitFlat);
                }

                if (flat == LevelLightConstants.StreetLampLitFlat
                    && lists.LevelLightCount < LevelLightConstants.MaxLevelLights)
                {
                    var worldX = (ushort)(col * LevelVoxelGrid.TileUnits + LevelVoxelGrid.TileHalfUnits);
                    lists.LevelLights[lists.LevelLightCount++] = new(worldX, worldY, LevelLightConstants.StreetLampRadius);
                }
            }
        }
    }

    /// <summary>Computes deterministic distant mountain and cloud counts from location seed and climate.</summary>
    public static (int MountainCount, int CloudCount, string MountainVariantPrefix) ComputeSkyObjectLayout(WorldSession session)
    {
        var seed = session.Geography.Location.LocationSeed;
        var mountainCount = (int)((seed & 0x03) + 2);
        var isClear = session.Geography.Weather.ActiveWeatherCode == WorldGeography.WeatherClear;
        var cloudCount = isClear ? (int)(((seed >> 2) & 0x03) + 1) : 0;
        var climate = session.Geography.Weather.ClimateCode;
        var prefix = climate switch
        {
            WorldGeography.ClimateDesert => "DMNTN",
            1 or 5 => "SMNTN",
            _ => "TMNTN",
        };
        return (mountainCount, cloudCount, prefix);
    }
}
