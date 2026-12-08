using System.Net;
using System.Text;
using Fg.Homewizard.EnergyApi.Clients;
using Fg.Homewizard.EnergyApi.Configuration;
using Fg.Homewizard.EnergyApi.Controllers;
using Fg.Homewizard.EnergyApi.Models;
using Fg.Homewizard.EnergyApi.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Fg.Homewizard.EnergyApi.Tests.Unit;

public class YearlyElectricityTests
{
    [Fact]
    public async Task YearlyEndpointUsesLastReadingPerYearAndDoesNotBridgeMissingYears()
    {
        var (retriever, handler) = CreateRetriever("""
            {"results":[{"series":[{"name":"electricity","columns":["time","power_import","power_export"],"values":[
                ["2020-06-01T00:00:00Z",100,20],
                ["2020-12-31T00:00:00Z",150,30],
                ["2021-01-01T00:00:00Z",160,32],
                ["2021-12-31T00:00:00Z",300,70],
                ["2023-01-01T00:00:00Z",400,80],
                ["2024-02-29T00:00:00Z",450,90]
            ]}]}]}
            """);
        var controller = new ElectricityController(retriever);

        var result = Assert.IsType<OkObjectResult>(await controller.GetYearlyElectricityData(CancellationToken.None));
        var years = Assert.IsAssignableFrom<IEnumerable<PowerUsage>>(result.Value).ToArray();

        Assert.Equal(new[] { 2020, 2021, 2023, 2024 }, years.Select(y => y.Timestamp.Year));
        Assert.Equal(new DateTime(2021, 1, 1, 0, 0, 0, DateTimeKind.Utc), years[1].Timestamp);
        Assert.Null(years[0].PowerImport);
        Assert.Null(years[0].PowerExport);
        Assert.Equal(150m, years[1].PowerImport);
        Assert.Equal(40m, years[1].PowerExport);
        Assert.Equal(300m, years[1].PowerImportReading);
        Assert.Null(years[2].PowerImport);
        Assert.Null(years[2].PowerExport);
        Assert.Equal(50m, years[3].PowerImport);
        Assert.Equal(10m, years[3].PowerExport);
        Assert.Contains("GROUP BY time(24h) fill(none)", handler.RequestBody);
        Assert.Contains("time <= '2262-04-11T23:47:16.854775806Z'", handler.RequestBody);
    }

    [Fact]
    public async Task YearlyRangeRetainsPreviousYearAsBaseline()
    {
        var (retriever, _) = CreateRetriever("""
            {"results":[{"series":[{"values":[
                ["2020-12-31T00:00:00Z",100,20],
                ["2021-12-31T00:00:00Z",150,30],
                ["2022-01-01T00:00:00Z",200,40]
            ]}]}]}
            """);

        var result = await retriever.GetElectricityConsumptionForPeriodAsync(
            new DateTimeOffset(2021, 1, 1, 0, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2021, 12, 31, 0, 0, 0, TimeSpan.Zero), EnergyAggregation.Yearly);

        var year = Assert.Single(result);
        Assert.Equal(2021, year.Timestamp.Year);
        Assert.Equal(50m, year.PowerImport);
        Assert.Equal(10m, year.PowerExport);
    }

    [Fact]
    public async Task YearlyReturnsEmptyWhenThereAreNoReadings()
    {
        var (retriever, _) = CreateRetriever("""{"results":[{"statement_id":0}]}""");
        var result = await retriever.GetElectricityConsumptionForPeriodAsync(
            DateTimeOffset.MinValue, DateTimeOffset.MaxValue, EnergyAggregation.Yearly);
        Assert.Empty(result);
    }

    [Fact]
    public async Task YearlyLeavesUnavailableFieldConsumptionNull()
    {
        var (retriever, _) = CreateRetriever("""
            {"results":[{"series":[{"values":[
                ["2020-12-31T00:00:00Z",100,null],
                ["2021-12-31T00:00:00Z",150,30]
            ]}]}]}
            """);
        var result = (await retriever.GetElectricityConsumptionForPeriodAsync(
            DateTimeOffset.MinValue, DateTimeOffset.MaxValue, EnergyAggregation.Yearly)).ToArray();
        Assert.Equal(50m, result[1].PowerImport);
        Assert.Null(result[1].PowerExport);
    }

    [Fact]
    public async Task YearlyUsesLastAvailableReadingForEachField()
    {
        var (retriever, _) = CreateRetriever("""
            {"results":[{"series":[{"values":[
                ["2020-12-30T00:00:00Z",100,20],
                ["2020-12-31T00:00:00Z",110,null],
                ["2021-12-30T00:00:00Z",150,30],
                ["2021-12-31T00:00:00Z",160,null]
            ]}]}]}
            """);
        var result = (await retriever.GetElectricityConsumptionForPeriodAsync(
            DateTimeOffset.MinValue, DateTimeOffset.MaxValue, EnergyAggregation.Yearly)).ToArray();
        Assert.Equal(50m, result[1].PowerImport);
        Assert.Equal(10m, result[1].PowerExport);
        Assert.Equal(30m, result[1].PowerExportReading);
    }

    [Fact]
    public async Task InfluxQueryErrorIsNotReportedAsAnEmptyYearlyResult()
    {
        var (retriever, _) = CreateRetriever("""{"results":[{"error":"invalid query"}]}""");
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            retriever.GetElectricityConsumptionForPeriodAsync(
                DateTimeOffset.MinValue, DateTimeOffset.MaxValue, EnergyAggregation.Yearly));
        Assert.Contains("invalid query", exception.Message);
    }

    [Fact]
    public async Task DailyEndpointStillUsesDailyReadingsAndDifference()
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

    private static (EnergyConsumptionRetriever Retriever, InfluxHandler Handler) CreateRetriever(string json)
    {
        var handler = new InfluxHandler(json);
        var reader = new InfluxDbReader(new HttpClient(handler),
            Options.Create(new InfluxDbSettings { InfluxDbUrl = "http://localhost", DatabaseName = "home_energy" }),
            NullLogger<InfluxDbReader>.Instance);
        return (new EnergyConsumptionRetriever(reader, NullLogger<EnergyConsumptionRetriever>.Instance), handler);
    }

    private sealed class InfluxHandler(string json) : HttpMessageHandler
    {
        public string RequestBody { get; private set; } = "";

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestBody = await request.Content!.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            };
        }
    }
}
