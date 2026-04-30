using System;

namespace XIVRolladeck.Types;

public class ParsedPFAddress
{
    public string? Server     { get; set; }
    public string? Datacenter { get; set; }
    public string? District   { get; set; }
    public int?    Ward       { get; set; }
    public int?    Plot       { get; set; }

    // Enough to identify and badge a venue (server not required)
    public bool HasAddress => District != null && Ward.HasValue && Plot.HasValue;

    // Full address including server — required for Lifestream navigation
    public bool IsComplete => Server != null && HasAddress;

    // Argument passed to Lifestream.TryExecuteCommand()
    public string? LifestreamArg =>
        IsComplete ? $"{Server} {District} {Ward} {Plot}" : null;
}

public record EnrichedPFListing
{
    public ulong              ListingId    { get; init; }
    public string            Description  { get; init; } = "";
    public DateTime          ReceivedAt   { get; init; }
    public ParsedPFAddress?  Address      { get; init; }
    public VenueInfo?        MatchedVenue { get; init; }
    public bool              IsOpenNow    { get; init; }

    // True when district+ward+plot were parsed (server optional)
    public bool HasVenueAddress   => Address?.HasAddress == true;
    public bool HasRolladeckMatch => MatchedVenue != null;
}
