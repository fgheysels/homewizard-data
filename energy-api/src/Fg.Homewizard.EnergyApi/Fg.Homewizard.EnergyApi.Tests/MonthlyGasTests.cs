using Fg.Homewizard.EnergyApi.Controllers;
using Fg.Homewizard.EnergyApi.Models;
using Fg.Homewizard.EnergyApi.Services;
using Microsoft.AspNetCore.Mvc;
using static Fg.Homewizard.EnergyApi.Tests.Unit.ElectricityTestHelper;

namespace Fg.Homewizard.EnergyApi.Tests.Unit;

public class MonthlyGasTests
{
    [Fact]
    public async Task GetMonthlyGasData_YearBoundariesAndMissingMonths_ReturnsMonthlyConsumption()
    {
        var (retriever, handler) = CreateRetriever("""
            {"results":[{"series":[{"values":[
                ["2023-12-31T00:00:00Z",100],
                ["2024-01-30T00:00:00Z",115.5],
                ["2024-01-31T00:00:00Z",null],
                ["2024-02-29T00:00:00Z",120],
                ["2024-04-30T00:00:00Z",140],
                ["2024-05-31T00:00:00Z",150],
                ["2024-12-31T00:00:00Z",200],
                ["2025-01-31T00:00:00Z",225],
                ["2026-01-01T00:00:00Z",300]
            ]}]}]}
            """);

        var response = Assert.IsType<OkObjectResult>(
            await new GasController(retriever).GetMonthlyGasData(2024, 2025, CancellationToken.None));
        var months = Assert.IsAssignableFrom<IEnumerable<GasUsage>>(response.Value).ToArray();

        Assert.Equal(new[]
        {
            new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            new DateTime(2024, 2, 1, 0, 0, 0, DateTimeKind.Utc),
            new DateTime(2024, 4, 1, 0, 0, 0, DateTimeKind.Utc),
            new DateTime(2024, 5, 1, 0, 0, 0, DateTimeKind.Utc),
            new DateTime(2024, 12, 1, 0, 0, 0, DateTimeKind.Utc),
            new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc)
        }, months.Select(month => month.Timestamp));
        Assert.Equal(115.5m, months[0].GasReading);
        Assert.Equal(15.5m, months[0].GasConsumption);
        Assert.Equal(4.5m, months[1].GasConsumption);
        Assert.Null(months[2].GasConsumption);
        Assert.Equal(10m, months[3].GasConsumption);
        Assert.Null(months[4].GasConsumption);
        Assert.Equal(25m, months[5].GasConsumption);
        Assert.Contains("last(totalgas_m3)", handler.RequestBody);
        Assert.Contains("FROM gas", handler.RequestBody);
        Assert.Contains("time >= '2023-12-01T00:00:00Z'", handler.RequestBody);
        Assert.Contains("time < '2026-01-01T00:00:00Z'", handler.RequestBody);
        Assert.Contains("GROUP BY time(24h) fill(none)", handler.RequestBody);
    }

    [Fact]
    public async Task GetMonthlyGasData_MissingReading_DoesNotCalculateUntilConsecutiveReadings()
    {
        var (retriever, _) = CreateRetriever("""
            {"results":[{"series":[{"values":[
                ["2023-12-31T00:00:00Z",100],
                ["2024-01-31T00:00:00Z",null],
                ["2024-02-29T00:00:00Z",120],
                ["2024-03-31T00:00:00Z",130]
            ]}]}]}
            """);
        var response = Assert.IsType<OkObjectResult>(
            await new GasController(retriever).GetMonthlyGasData(2024, 2024, CancellationToken.None));
        var months = Assert.IsAssignableFrom<IEnumerable<GasUsage>>(response.Value).ToArray();

        Assert.Null(months[0].GasReading);
        Assert.Null(months[0].GasConsumption);
        Assert.Null(months[1].GasConsumption);
        Assert.Equal(10m, months[2].GasConsumption);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(1676)]
    [InlineData(2263)]
    [InlineData(9999)]
    public async Task GetMonthlyGasData_YearsOutsideInfluxRange_ReturnsEmptyWithoutQuery(int year)
    {
        var (retriever, handler) = CreateRetriever("""{"results":[{"statement_id":0}]}""");
        var response = Assert.IsType<OkObjectResult>(
            await new GasController(retriever).GetMonthlyGasData(year, year, CancellationToken.None));

        Assert.Empty(Assert.IsAssignableFrom<IEnumerable<GasUsage>>(response.Value));
        Assert.Empty(handler.RequestBody);
    }

    [Theory]
    [InlineData(1677, "time < '1678-01-01T00:00:00Z'")]
    [InlineData(2262, "time <= '2262-04-11T23:47:16.854775806Z'")]
    public async Task GetMonthlyGasData_YearOverlappingInfluxTimeLimit_QueriesSupportedRange(int year, string expectedBound)
    {
        var (retriever, handler) = CreateRetriever("""{"results":[{"statement_id":0}]}""");
        var response = Assert.IsType<OkObjectResult>(
            await new GasController(retriever).GetMonthlyGasData(year, year, CancellationToken.None));

        Assert.Empty(Assert.IsAssignableFrom<IEnumerable<GasUsage>>(response.Value));
        Assert.Contains(expectedBound, handler.RequestBody);
    }

    [Fact]
    public async Task GetMonthlyGasData_ReversedYears_ReturnsValidationProblem()
    {
        var (retriever, _) = CreateRetriever("""{"results":[{"statement_id":0}]}""");
        var response = Assert.IsType<BadRequestObjectResult>(
            await new GasController(retriever).GetMonthlyGasData(2025, 2024, CancellationToken.None));

        Assert.Equal(400, response.StatusCode);
        Assert.Contains("toYear", Assert.IsType<ValidationProblemDetails>(response.Value).Errors.Keys);
    }

    [Fact]
    public async Task GetGasConsumptionForPeriodAsync_SingleMonth_UsesPrecedingMonthAsBaseline()
    {
        var (retriever, handler) = CreateRetriever("""
            {"results":[{"series":[{"values":[
                ["2024-02-29T00:00:00Z",100],
                ["2024-03-31T00:00:00Z",120]
            ]}]}]}
            """);
        var months = await retriever.GetGasConsumptionForPeriodAsync(
            new DateTimeOffset(2024, 3, 10, 0, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2024, 3, 20, 0, 0, 0, TimeSpan.Zero), EnergyAggregation.Monthly);

        Assert.Equal(20m, Assert.Single(months).GasConsumption);
        Assert.Contains("time >= '2024-02-01T00:00:00Z'", handler.RequestBody);
        Assert.Contains("time < '2024-04-01T00:00:00Z'", handler.RequestBody);
    }
}
