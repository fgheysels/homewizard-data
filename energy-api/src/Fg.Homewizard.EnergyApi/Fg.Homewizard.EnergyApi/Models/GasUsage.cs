namespace Fg.Homewizard.EnergyApi.Models
{
    public class GasUsage
    {
        public DateTime Timestamp { get; set; }
        public decimal? GasReading { get; set; }
        public decimal? GasConsumption { get; set; }
    }
}
