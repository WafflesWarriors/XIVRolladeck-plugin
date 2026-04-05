using System;
using System.Collections.Generic;
using System.Linq;

namespace XIVRolladeck.Types;

public static class WorldToDcMap
{
    /// <summary>
    /// Derived from RegionData at static init time — no manual maintenance required.
    /// Adding a world to RegionData automatically makes it available here.
    /// </summary>
    public static readonly Dictionary<string, string> Map =
        RegionData.Regions
            .SelectMany(region => region.Value
                .SelectMany(dc => dc.Value
                    .Select(world => (world, dc: dc.Key))))
            .ToDictionary(x => x.world, x => x.dc, StringComparer.OrdinalIgnoreCase);
}