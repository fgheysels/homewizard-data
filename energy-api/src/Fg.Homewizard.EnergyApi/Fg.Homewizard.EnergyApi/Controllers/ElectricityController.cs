using System.ComponentModel.DataAnnotations;
using Fg.Homewizard.EnergyApi.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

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

        /// <summary>Returns electricity consumption by month for the inclusive year range.</summary>
        [HttpGet("monthly")]
        [Produces("application/json", "text/csv")]
        public async Task<IActionResult> GetMonthlyElectricityData(
            [FromQuery, BindRequired, Range(1, 9999)] int fromYear,
            [FromQuery, BindRequired, Range(1, 9999)] int toYear,
            CancellationToken cancellationToken)
        {
            if (fromYear > toYear)
            {
                ModelState.AddModelError(nameof(toYear), "toYear must be greater than or equal to fromYear.");
                return ValidationProblem(statusCode: StatusCodes.Status400BadRequest, modelStateDictionary: ModelState);
            }

            var result = await _energyService.GetElectricityConsumptionForPeriodAsync(
                new DateTimeOffset(fromYear, 1, 1, 0, 0, 0, TimeSpan.Zero),
                new DateTimeOffset(toYear, 12, 31, 0, 0, 0, TimeSpan.Zero),
                EnergyAggregation.Monthly, cancellationToken);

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
