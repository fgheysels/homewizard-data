using Fg.Homewizard.EnergyApi.Services;
using Microsoft.AspNetCore.Mvc;

namespace Fg.Homewizard.EnergyApi.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class GasController : ControllerBase
    {
        private readonly EnergyConsumptionRetriever _energyService;

        public GasController(EnergyConsumptionRetriever energyService)
        {
            _energyService = energyService;
        }

        [HttpGet("daily")]
        [Produces("application/json", "text/csv")]
        public async Task<IActionResult> GetDailyGasData(DateTimeOffset fromDate, DateTimeOffset toDate, CancellationToken cancellationToken)
        {
            var result = await _energyService.GetDailyGasConsumptionAsync(fromDate, toDate, cancellationToken);
            return Ok(result);
        }
    }
}
