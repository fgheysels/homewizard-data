using Fg.Homewizard.EnergyApi.Services;
using Microsoft.AspNetCore.Mvc;

namespace Fg.Homewizard.EnergyApi.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class ElectricityController : ControllerBase
    {
        private readonly EnergyConsumptionRetriever _energyService;

        public ElectricityController(EnergyConsumptionRetriever energyService)
        {
            _energyService = energyService;
        }

        [HttpGet("daily")]
        [Produces("application/json", "text/csv")]
        public async Task<IActionResult> GetDailyElectricityData(DateTimeOffset fromDate, DateTimeOffset toDate)
        {
            var result = await _energyService.GetElectricityConsumptionForPeriodAsync(fromDate, toDate, EnergyAggregation.Daily);

            return Ok(result);
        }

        /// <summary>Returns electricity consumption for every year with recorded data.</summary>
        [HttpGet("yearly")]
        [Produces("application/json", "text/csv")]
        public async Task<IActionResult> GetYearlyElectricityData(CancellationToken cancellationToken)
        {
            var result = await _energyService.GetElectricityConsumptionForPeriodAsync(
                DateTimeOffset.MinValue, DateTimeOffset.MaxValue, EnergyAggregation.Yearly, cancellationToken);

            return Ok(result);
        }
    }
}
