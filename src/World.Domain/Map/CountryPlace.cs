namespace StrikeSector.World.Domain.Map;

public sealed class CountryPlace
{
    public string Country { get; set; } = "";
    public long SourceId { get; set; }
    public string Name { get; set; } = "";
    public string Kind { get; set; } = "";
    public double Latitude { get; set; }
    public double Longitude { get; set; }
}
