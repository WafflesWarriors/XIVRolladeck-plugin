using XIVRolladeck.Types;

namespace XIVRolladeck.Types
{
    public class Venue
    {
        public string Name { get; set; } = "(Unnamed Venue)";
        public string RawAddress { get; set; } = "";
        public HousingZone? Zone { get; set; }
        public int? Ward { get; set; }
        public int? Plot { get; set; }
        public Subdivision? Subdivision { get; set; }

        public LiveDJ? Dj { get; set; }
        public bool IsLive => Dj != null;

        public string? DjName => Dj?.DjName;
        public string? TwitchUrl => Dj?.TwitchUrl;
        public string? DataCenter => Dj?.DataCenter;
        public string? World => Dj?.World;
        public string? VenueLogoUrl  => Dj?.VenueLogoUrl;
        public string? VenueBannerUrl => Dj?.VenueBannerUrl;
        public string? VenueId       => Dj?.VenueId;

        public Venue() { }

        public Venue(string name, string rawAddress, LiveDJ? dj = null)
        {
            Name = string.IsNullOrWhiteSpace(name) ? "(Unnamed Venue)" : name;
            RawAddress = rawAddress ?? "";
            Dj = dj;
        }
    }
}

