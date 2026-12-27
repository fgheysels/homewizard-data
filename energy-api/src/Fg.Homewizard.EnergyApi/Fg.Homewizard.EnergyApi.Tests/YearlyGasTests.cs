using Fg.Homewizard.EnergyApi.Controllers;
using Fg.Homewizard.EnergyApi.Models;
using Fg.Homewizard.EnergyApi.Services;
using Microsoft.AspNetCore.Mvc;
using static Fg.Homewizard.EnergyApi.Tests.Unit.ElectricityTestHelper;

namespace Fg.Homewizard.EnergyApi.Tests.Unit;

public class YearlyGasTests
{
    [Fact]
    public async Task GetYearlyGasData_MissingYears_ReturnsConsumptionOnlyForConsecutiveYears()
    {
        var (retriever, handler) = CreateRetriever("""
            {"results":[{"series":[{"values":[
                ["2020-06-01T00:00:00Z",100],
                ["2020-12-31T00:00:00Z",150],
                ["2021-12-30T00:00:00Z",300],
                ["2021-12-31T00:00:00Z",null],
                ["2023-01-01T00:00:00Z",400],
                ["2024-02-29T00:00:00Z",450]
            ]}]}]}
            """);
        var response = Assert.IsType<OkObjectResult>(
            await new GasController(retriever).GetYearlyGasData(CancellationToken.None));
        var years = Assert.IsAssignableFrom<IEnumerable<GasUsage>>(response.Value).ToArray();

        Assert.Equal(new[] { 2020, 2021, 2023, 2024 }, years.Select(year => year.Timestamp.Year));
        Assert.Equal(new DateTime(2021, 1, 1, 0, 0, 0, DateTimeKind.Utc), years[1].Timestamp);
        Assert.Null(years[0].GasConsumption);
        Assert.Equal(300m, years[1].GasReading);
        Assert.Equal(150m, years[1].GasConsumption);
        Assert.Null(years[2].GasConsumption);
        Assert.Equal(50m, years[3].GasConsumption);
        Assert.Contains("FROM gas", handler.RequestBody);
        Assert.Contains("GROUP BY time(24h) fill(none)", handler.RequestBody);
        Assert.Contains("time <= '2262-04-11T23:47:16.854775806Z'", handler.RequestBody);
    }

    [Fact]
    public async Task GetGasConsumptionForPeriodAsync_YearlyRange_UsesPrecedingYearAsBaseline()
    {
        var (retriever, handler) = CreateRetriever("""
            {"results":[{"series":[{"values":[
                ["2020-12-31T00:00:00Z",100],
                ["2021-12-31T00:00:00Z",150],
                ["2022-01-01T00:00:00Z",200]
            ]}]}]}
            """);
        var years = await retriever.GetGasConsumptionForPeriodAsync(
            new DateTimeOffset(2021, 1, 1, 0, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2021, 12, 31, 0, 0, 0, TimeSpan.Zero), EnergyAggregation.Yearly);

        Assert.Equal(50m, Assert.Single(years).GasConsumption);
        Assert.Contains("time >= '2020-01-01T00:00:00Z'", handler.RequestBody);
        Assert.Contains("time < '2022-01-01T00:00:00Z'", handler.RequestBody);
    }

    [Fact]
    public async Task GetYearlyGasData_NoReadings_ReturnsEmptyResult()
    {
        var (retriever, _) = CreateRetriever("""{"results":[{"statement_id":0}]}""");
        var response = Assert.IsType<OkObjectResult>(
            await new GasController(retriever).GetYearlyGasData(CancellationToken.None));

        Assert.Empty(Assert.IsAssignableFrom<IEnumerable<GasUsage>>(response.Value));
    }

    [Fact]
    public async Task GetYearlyGasData_InfluxQueryError_ThrowsInvalidOperationException()
    {
        var (retriever, _) = CreateRetriever("""{"results":[{"error":"invalid query"}]}""");
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new GasController(retriever).GetYearlyGasData(CancellationToken.None));

        Assert.Contains("invalid query", error.Message);
    }
}
