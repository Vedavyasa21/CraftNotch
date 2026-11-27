namespace CraftNotch.Models;

public class WeatherInfo
{
    public string City { get; set; } = "Current Location";
    public string Temperature { get; set; } = "24°";
    public string HighLow { get; set; } = "H 27° L 19°";
    public string Condition { get; set; } = "Clear";
    public string Icon { get; set; } = "☀️";
}
