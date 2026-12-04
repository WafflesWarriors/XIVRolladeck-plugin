using System;
using XIVRolladeck.Types;

namespace XIVRolladeck.Systems;

/// <summary>
/// Fills in a saved venue from the Rolladeck venue directory. Favourites synced from the
/// website start life as stubs (just a name and an ID); everything else — logo, banner,
/// world, address, Lifestream string — is only known once the venue has been seen live.
/// The directory knows all of it up front, so we can complete the stub without waiting.
/// Only empty fields are filled; anything already known is left alone.
/// </summary>
public static class VenueEnricher
{
    /// <summary>Directory and website IDs come both with and without a "venue-" prefix.</summary>
    public static string NormalizeId(string id)
    {
        id = id.Trim();
        return id.StartsWith("venue-", StringComparison.OrdinalIgnoreCase) ? id[6..] : id;
    }

    /// <summary>Returns true if anything on <paramref name="venue"/> was changed.</summary>
    public static bool Fill(Venue venue, VenueInfo info)
    {
        var dj = venue.Dj;
        if (dj == null) return false;

        bool changed = false;

        void Text(string? current, string? value, Action<string> set)
        {
            if (string.IsNullOrWhiteSpace(current) && !string.IsNullOrWhiteSpace(value)) { set(value!); changed = true; }
        }

        Text(dj.VenueName,      info.Name,       v => dj.VenueName = v);
        Text(dj.VenueLogoUrl,   info.LogoUrl,    v => dj.VenueLogoUrl = v);
        Text(dj.VenueBannerUrl, info.BannerUrl,  v => dj.VenueBannerUrl = v);
        Text(dj.World,          info.Server,     v => dj.World = v);
        Text(dj.DataCenter,     info.Datacenter, v => dj.DataCenter = v);
        Text(dj.Region,         info.Region,     v => dj.Region = v);
        Text(dj.District,       info.District,   v => dj.District = v);
        Text(dj.Lifestream,     info.Lifestream, v => dj.Lifestream = v);

        if (dj.Ward == null && info.Ward != null) { dj.Ward = info.Ward; changed = true; }
        if (dj.Plot == null && info.Plot != null) { dj.Plot = info.Plot; changed = true; }

        if (venue.Ward == null && info.Ward != null) { venue.Ward = info.Ward; changed = true; }
        if (venue.Plot == null && info.Plot != null) { venue.Plot = info.Plot; changed = true; }

        if (string.IsNullOrWhiteSpace(venue.RawAddress) &&
            !string.IsNullOrWhiteSpace(info.District) && info.Ward != null && info.Plot != null)
        {
            venue.RawAddress = $"{info.District}, Ward {info.Ward}, Plot {info.Plot}";
            changed = true;
        }

        if (venue.Zone == null &&
            Enum.TryParse<HousingZone>(info.District?.Replace(" ", "") ?? "", true, out var zone))
        {
            venue.Zone = zone;
            changed = true;
        }

        return changed;
    }
}
