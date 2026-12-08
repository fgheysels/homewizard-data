using Fg.Homewizard.EnergyApi.Controllers;
using Fg.Homewizard.EnergyApi.Models;
using Fg.Homewizard.EnergyApi.Services;
using Microsoft.AspNetCore.Mvc;
using static Fg.Homewizard.EnergyApi.Tests.Unit.ElectricityTestHelper;

namespace Fg.Homewizard.EnergyApi.Tests.Unit;

public class MonthlyElectricityTests
{
    [Fact]
    public async Task GetMonthlyElectricityData_SingleYear_QueriesOnlyRequestedYearAndPreviousMonth()
    {
        var (retriever, handler) = CreateRetriever("""
            {"results":[{"series":[{"values":[
                ["2024-12-31T00:00:00Z",100,20],
                ["2025-01-31T00:00:00Z",120,25],
                ["2025-12-31T00:00:00Z",200,40]
            ]}]}]}
            """);
        var controller = new ElectricityController(retriever);

        var response = Assert.IsType<OkObjectResult>(
            await controller.GetMonthlyElectricityData(2025, 2025, CancellationToken.None));
        var months = Assert.IsAssignableFrom<IEnumerable<PowerUsage>>(response.Value).ToArray();

        Assert.Equal(2, months.Length);
        Assert.Equal(20m, months[0].PowerImport);
        Assert.Equal(5m, months[0].PowerExport);
        Assert.Contains("time >= '2024-12-01T00:00:00Z'", handler.RequestBody);
        Assert.Contains("time < '2026-01-01T00:00:00Z'", handler.RequestBody);
    }

    [Fact]
    public async Task GetMonthlyElectricityData_YearRangeAcrossBoundaries_ReturnsMonthlyDifferences()
    {
        var (retriever, handler) = CreateRetriever("""
            {"results":[{"series":[{"values":[
                ["2022-12-31T00:00:00Z",100,20],
                ["2023-01-01T00:00:00Z",105,21],
                ["2023-01-31T00:00:00Z",120,25],
                ["2023-02-28T00:00:00Z",140,30],
                ["2023-11-30T00:00:00Z",200,40],
                ["2023-12-31T00:00:00Z",230,46],
                ["2024-01-31T00:00:00Z",250,50],
                ["2024-02-29T00:00:00Z",260,52],
                ["2024-11-30T00:00:00Z",300,60],
                ["2024-12-31T00:00:00Z",350,70],
                ["2025-01-01T00:00:00Z",400,80]
            ]}]}]}
            """);
        var controller = new ElectricityController(retriever);

        var response = Assert.IsType<OkObjectResult>(
            await controller.GetMonthlyElectricityData(2023, 2024, CancellationToken.None));
        var months = Assert.IsAssignableFrom<IEnumerable<PowerUsage>>(response.Value).ToArray();

        Assert.Equal(new[]
        {
            new DateTime(2023, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            new DateTime(2023, 2, 1, 0, 0, 0, DateTimeKind.Utc),
            new DateTime(2023, 11, 1, 0, 0, 0, DateTimeKind.Utc),
            new DateTime(2023, 12, 1, 0, 0, 0, DateTimeKind.Utc),
            new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            new DateTime(2024, 2, 1, 0, 0, 0, DateTimeKind.Utc),
            new DateTime(2024, 11, 1, 0, 0, 0, DateTimeKind.Utc),
            new DateTime(2024, 12, 1, 0, 0, 0, DateTimeKind.Utc)
        }, months.Select(month => month.Timestamp));
        Assert.Equal(20m, months[0].PowerImport);
        Assert.Equal(5m, months[0].PowerExport);
        Assert.Equal(120m, months[0].PowerImportReading);
        Assert.Equal(20m, months[1].PowerImport);
        Assert.Null(months[2].PowerImport);
        Assert.Null(months[2].PowerExport);
        Assert.Equal(30m, months[3].PowerImport);
        Assert.Equal(20m, months[4].PowerImport);
        Assert.Equal(4m, months[4].PowerExport);
        Assert.Equal(10m, months[5].PowerImport);
        Assert.Null(months[6].PowerImport);
        Assert.Equal(50m, months[7].PowerImport);
        Assert.Equal(10m, months[7].PowerExport);
        Assert.Contains("time >= '2022-12-01T00:00:00Z'", handler.RequestBody);
        Assert.Contains("time < '2025-01-01T00:00:00Z'", handler.RequestBody);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(1676)]
    [InlineData(2263)]
    [InlineData(9999)]
    public async Task GetMonthlyElectricityData_YearsOutsideInfluxRange_ReturnsEmptyWithoutQuery(int year)
    {
        var (retriever, handler) = CreateRetriever("""{"results":[{"statement_id":0}]}""");
        var controller = new ElectricityController(retriever);

        var response = Assert.IsType<OkObjectResult>(
            await controller.GetMonthlyElectricityData(year, year, CancellationToken.None));

        Assert.Empty(Assert.IsAssignableFrom<IEnumerable<PowerUsage>>(response.Value));
        Assert.Empty(handler.RequestBody);
    }

    [Fact]
    public async Task GetMonthlyElectricityData_InfluxTimeLimitYears_UsesSupportedBounds()
    {
        var (retriever, handler) = CreateRetriever("""{"results":[{"statement_id":0}]}""");
        var controller = new ElectricityController(retriever);

        await controller.GetMonthlyElectricityData(1677, 2262, CancellationToken.None);

        Assert.Contains("time <= '2262-04-11T23:47:16.854775806Z'", handler.RequestBody);
        Assert.DoesNotContain("time >= '1676", handler.RequestBody);
    }

    [Theory]
    [InlineData(1677, "time < '1678-01-01T00:00:00Z'")]
    [InlineData(2262, "time >= '2261-12-01T00:00:00Z'")]
    public async Task GetMonthlyElectricityData_YearOverlappingInfluxTimeLimit_KeepsBoundWithinRange(int year, string expectedBound)
    {
        var (retriever, handler) = CreateRetriever("""{"results":[{"statement_id":0}]}""");
        var controller = new ElectricityController(retriever);

        await controller.GetMonthlyElectricityData(year, year, CancellationToken.None);

        Assert.Contains(expectedBound, handler.RequestBody);
    }

    [Fact]
    public async Task GetElectricityConsumptionForPeriodAsync_SingleMonth_QueriesPreviousMonthAndSelectedMonth()
    {
        var (retriever, handler) = CreateRetriever("""
            {"results":[{"series":[{"values":[
                ["2024-02-29T00:00:00Z",100,20],
                ["2024-03-31T00:00:00Z",125,25]
            ]}]}]}
            """);

        var result = await retriever.GetElectricityConsumptionForPeriodAsync(
            new DateTimeOffset(2024, 3, 10, 0, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2024, 3, 20, 0, 0, 0, TimeSpan.Zero),
            EnergyAggregation.Monthly);

        Assert.Equal(25m, Assert.Single(result).PowerImport);
        Assert.Contains("time >= '2024-02-01T00:00:00Z'", handler.RequestBody);
        Assert.Contains("time < '2024-04-01T00:00:00Z'", handler.RequestBody);
    }

    [Fact]
    public async Task GetElectricityConsumptionForPeriodAsync_FirstMonthlyReading_ReturnsNullConsumption()
    {
        var (retriever, _) = CreateRetriever("""
            {"results":[{"series":[{"values":[
                ["2024-01-31T00:00:00Z",100,20],
                ["2024-02-29T00:00:00Z",125,25]
            ]}]}]}
            """);

        var result = (await retriever.GetElectricityConsumptionForPeriodAsync(
            new DateTimeOffset(2024, 1, 1, 0, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2024, 12, 31, 0, 0, 0, TimeSpan.Zero),
            EnergyAggregation.Monthly)).ToArray();

        Assert.Equal(2, result.Length);
        Assert.Null(result[0].PowerImport);
        Assert.Null(result[0].PowerExport);
        Assert.Equal(25m, result[1].PowerImport);
        Assert.Equal(5m, result[1].PowerExport);
    }

    [Fact]
    public async Task GetElectricityConsumptionForPeriodAsync_MonthlyReadingsIncomplete_UsesLastAvailableReadingPerField()
    {
        var (retriever, _) = CreateRetriever("""
            {"results":[{"series":[{"values":[
                ["2023-12-30T00:00:00Z",100,20],
                ["2023-12-31T00:00:00Z",110,null],
                ["2024-01-30T00:00:00Z",150,30],
                ["2024-01-31T00:00:00Z",160,null],
                ["2024-02-29T00:00:00Z",170,null],
                ["2024-03-31T00:00:00Z",180,40]
            ]}]}]}
            """);

        var result = (await retriever.GetElectricityConsumptionForPeriodAsync(
            new DateTimeOffset(2024, 1, 1, 0, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2024, 3, 31, 0, 0, 0, TimeSpan.Zero),
            EnergyAggregation.Monthly)).ToArray();

        Assert.Equal(3, result.Length);
        Assert.Equal(50m, result[0].PowerImport);
        Assert.Equal(10m, result[0].PowerExport);
        Assert.Equal(30m, result[0].PowerExportReading);
        Assert.Equal(10m, result[1].PowerImport);
        Assert.Null(result[1].PowerExport);
        Assert.Equal(10m, result[2].PowerImport);
        Assert.Null(result[2].PowerExport);
    }

    [Fact]
    public async Task GetMonthlyElectricityData_NoReadings_ReturnsEmptyResult()
    {
        var (retriever, _) = CreateRetriever("""{"results":[{"statement_id":0}]}""");
        var controller = new ElectricityController(retriever);

        var response = Assert.IsType<OkObjectResult>(
            await controller.GetMonthlyElectricityData(2023, 2024, CancellationToken.None));

        Assert.Empty(Assert.IsAssignableFrom<IEnumerable<PowerUsage>>(response.Value));
    }

    [Fact]
    public async Task GetMonthlyElectricityData_ReversedYears_ReturnsValidationProblem()
    {
        var (retriever, _) = CreateRetriever("""{"results":[{"statement_id":0}]}""");
        var controller = new ElectricityController(retriever);

        var response = Assert.IsType<BadRequestObjectResult>(
            await controller.GetMonthlyElectricityData(2024, 2023, CancellationToken.None));

        Assert.Equal(400, response.StatusCode);
        var problem = Assert.IsType<ValidationProblemDetails>(response.Value);
        Assert.Contains("toYear", problem.Errors.Keys);
    }

    [Fact]
    public async Task GetMonthlyElectricityData_InfluxQueryError_ThrowsInvalidOperationException()
    {
        var (retriever, _) = CreateRetriever("""{"results":[{"error":"invalid query"}]}""");
        var controller = new ElectricityController(retriever);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            controller.GetMonthlyElectricityData(2023, 2024, CancellationToken.None));

        Assert.Contains("invalid query", exception.Message);
    }
}
