using Fg.Homewizard.EnergyApi.Controllers;
using Fg.Homewizard.EnergyApi.Models;
using Fg.Homewizard.EnergyApi.Services;
using Microsoft.AspNetCore.Mvc;
using static Fg.Homewizard.EnergyApi.Tests.Unit.ElectricityTestHelper;

namespace Fg.Homewizard.EnergyApi.Tests.Unit;

public class DailyElectricityTests
{
    [Fact]
    public async Task GetDailyElectricityData_ConsecutiveDailyReadings_ReturnsConsumptionDifferences()
    {
        var (retriever, handler) = CreateRetriever("""
            {"results":[{"series":[{"values":[
                ["2021-12-31T00:00:00Z",100,20],
                ["2022-01-01T00:00:00Z",105,22]
            ]}]}]}
            """);
        var controller = new ElectricityController(retriever);
        var response = Assert.IsType<OkObjectResult>(await controller.GetDailyElectricityData(
            new DateTimeOffset(2022, 1, 1, 0, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2022, 1, 1, 0, 0, 0, TimeSpan.Zero)));
        var days = Assert.IsAssignableFrom<IEnumerable<PowerUsage>>(response.Value).ToArray();
        Assert.Equal(5m, days[1].PowerImport);
        Assert.Equal(2m, days[1].PowerExport);
        Assert.Contains("time >= '2021-12-31T00:00:00Z'", handler.RequestBody);
        Assert.Contains("time < '2022-01-02T00:00:00Z'", handler.RequestBody);
        Assert.Contains("GROUP BY time(24h)", handler.RequestBody);
    }

    [Fact]
    public async Task GetElectricityConsumptionForPeriodAsync_DailyRangeAcrossLeapDay_ReturnsBaselineAndDifferences()
    {
        var (retriever, handler) = CreateRetriever("""
            {"results":[{"series":[{"values":[
                ["2024-02-28T00:00:00Z",100.25,20.5],
                ["2024-02-29T00:00:00Z",103.75,22],
                ["2024-03-01T00:00:00Z",108,25.25]
            ]}]}]}
            """);

        var result = (await retriever.GetElectricityConsumptionForPeriodAsync(
            new DateTimeOffset(2024, 2, 29, 0, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2024, 3, 1, 0, 0, 0, TimeSpan.Zero), EnergyAggregation.Daily)).ToArray();

        Assert.Equal(3, result.Length);
        Assert.Equal(new DateTime(2024, 2, 28, 0, 0, 0, DateTimeKind.Utc), result[0].Timestamp);
        Assert.Equal(100.25m, result[0].PowerImportReading);
        Assert.Equal(20.5m, result[0].PowerExportReading);
        Assert.Null(result[0].PowerImport);
        Assert.Null(result[0].PowerExport);
        Assert.Equal(3.5m, result[1].PowerImport);
        Assert.Equal(1.5m, result[1].PowerExport);
        Assert.Equal(4.25m, result[2].PowerImport);
        Assert.Equal(3.25m, result[2].PowerExport);
        Assert.Contains("time >= '2024-02-28T00:00:00Z'", handler.RequestBody);
        Assert.Contains("time < '2024-03-02T00:00:00Z'", handler.RequestBody);
    }

    [Fact]
    public async Task GetElectricityConsumptionForPeriodAsync_DailyReadingMissing_ResumesAfterTwoReadings()
    {
        var (retriever, _) = CreateRetriever("""
            {"results":[{"series":[{"values":[
                ["2024-01-01T00:00:00Z",100,20],
                ["2024-01-02T00:00:00Z",null,null],
                ["2024-01-03T00:00:00Z",110,24],
                ["2024-01-04T00:00:00Z",115,26]
            ]}]}]}
            """);

        var result = (await retriever.GetElectricityConsumptionForPeriodAsync(
            new DateTimeOffset(2024, 1, 2, 0, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2024, 1, 4, 0, 0, 0, TimeSpan.Zero), EnergyAggregation.Daily)).ToArray();

        Assert.Equal(4, result.Length);
        Assert.Null(result[1].PowerImportReading);
        Assert.Null(result[1].PowerExportReading);
        Assert.Null(result[1].PowerImport);
        Assert.Null(result[1].PowerExport);
        Assert.Null(result[2].PowerImport);
        Assert.Null(result[2].PowerExport);
        Assert.Equal(5m, result[3].PowerImport);
        Assert.Equal(2m, result[3].PowerExport);
    }

    [Theory]
    [InlineData("null", "20")]
    [InlineData("100", "null")]
    public async Task GetElectricityConsumptionForPeriodAsync_PreviousDailyReadingIncomplete_ReturnsNullConsumption(string import, string export)
    {
        var (retriever, _) = CreateRetriever($$"""
            {"results":[{"series":[{"values":[
                ["2024-01-01T00:00:00Z",{{import}},{{export}}],
                ["2024-01-02T00:00:00Z",110,25],
                ["2024-01-03T00:00:00Z",115,27]
            ]}]}]}
            """);

        var result = (await retriever.GetElectricityConsumptionForPeriodAsync(
            new DateTimeOffset(2024, 1, 2, 0, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2024, 1, 3, 0, 0, 0, TimeSpan.Zero), EnergyAggregation.Daily)).ToArray();

        Assert.Equal(3, result.Length);
        Assert.Null(result[1].PowerImport);
        Assert.Null(result[1].PowerExport);
        Assert.Equal(5m, result[2].PowerImport);
        Assert.Equal(2m, result[2].PowerExport);
    }

    [Fact]
    public async Task GetDailyElectricityData_NoReadings_ReturnsEmptyResult()
    {
        var (retriever, _) = CreateRetriever("""{"results":[{"statement_id":0}]}""");
        var controller = new ElectricityController(retriever);

        var response = Assert.IsType<OkObjectResult>(await controller.GetDailyElectricityData(
            new DateTimeOffset(2024, 1, 1, 0, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2024, 1, 2, 0, 0, 0, TimeSpan.Zero)));

        Assert.Empty(Assert.IsAssignableFrom<IEnumerable<PowerUsage>>(response.Value));
    }

    [Fact]
    public async Task GetDailyElectricityData_InfluxQueryError_ThrowsInvalidOperationException()
    {
        var (retriever, _) = CreateRetriever("""{"results":[{"error":"invalid query"}]}""");
        var controller = new ElectricityController(retriever);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => controller.GetDailyElectricityData(
            new DateTimeOffset(2024, 1, 1, 0, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2024, 1, 2, 0, 0, 0, TimeSpan.Zero)));

        Assert.Contains("invalid query", error.Message);
    }
}
