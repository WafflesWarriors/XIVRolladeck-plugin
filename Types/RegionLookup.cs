using System.Collections.Generic;
using System.Linq;
using XIVRolladeck.Types;

public static class RegionLookup
{
    public static readonly Dictionary<string, string> DataCenterToRegion =
        RegionData.Regions
            .SelectMany(region => region.Value.Keys.Select(dc => new { dc, region.Key }))
            .ToDictionary(x => x.dc, x => x.Key);
}
