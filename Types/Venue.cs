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

        public Venue() { }

        public Venue(string name, string rawAddress, LiveDJ? dj = null)
        {
            Name = string.IsNullOrWhiteSpace(name) ? "(Unnamed Venue)" : name;
            RawAddress = rawAddress ?? "";
            Dj = dj;
        }
    }
}
