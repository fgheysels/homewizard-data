using System.Globalization;
using System.Text;
using System.Text.Json;
using Fg.Homewizard.EnergyApi.Controllers;
using Fg.Homewizard.EnergyApi.Infra;
using Fg.Homewizard.EnergyApi.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Formatters;
using static Fg.Homewizard.EnergyApi.Tests.Unit.ElectricityTestHelper;

namespace Fg.Homewizard.EnergyApi.Tests.Unit;

public class DailyGasTests
{
    [Fact]
    public async Task GetDailyGasData_RangeAcrossLeapDay_ReturnsBaselineAndConsumption()
    {
        var (retriever, handler) = CreateRetriever("""
            {"results":[{"series":[{"values":[
                ["2024-02-28T00:00:00Z",100.25],
                ["2024-02-29T00:00:00Z",103.75],
                ["2024-03-01T00:00:00Z",108]
            ]}]}]}
            """);
        var controller = new GasController(retriever);

        var response = Assert.IsType<OkObjectResult>(await controller.GetDailyGasData(
            new DateTimeOffset(2024, 2, 29, 0, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2024, 3, 1, 0, 0, 0, TimeSpan.Zero), CancellationToken.None));

        var days = Assert.IsAssignableFrom<IEnumerable<GasUsage>>(response.Value).ToArray();
        Assert.Equal(3, days.Length);
        Assert.Equal(new DateTime(2024, 2, 28, 0, 0, 0, DateTimeKind.Utc), days[0].Timestamp);
        Assert.Equal(100.25m, days[0].GasReading);
        Assert.Null(days[0].GasConsumption);
        Assert.Equal(103.75m, days[1].GasReading);
        Assert.Equal(3.5m, days[1].GasConsumption);
        Assert.Equal(4.25m, days[2].GasConsumption);
        Assert.Contains("last(totalgas_m3)", handler.RequestBody);
        Assert.Contains("FROM gas", handler.RequestBody);
        Assert.Contains("time >= '2024-02-28T00:00:00Z'", handler.RequestBody);
        Assert.Contains("time < '2024-03-02T00:00:00Z'", handler.RequestBody);
        Assert.Contains("GROUP BY time(24h)", handler.RequestBody);
    }

    [Fact]
    public async Task GetDailyGasData_MissingReadings_DoesNotCalculateAcrossGaps()
    {
        var (retriever, _) = CreateRetriever("""
            {"results":[{"series":[{"values":[
                ["2024-01-01T00:00:00Z",100],
                ["2024-01-02T00:00:00Z",null],
                ["2024-01-03T00:00:00Z",110],
                ["2024-01-04T00:00:00Z",115],
                ["2024-01-06T00:00:00Z",120],
                ["2024-01-07T00:00:00Z",125]
            ]}]}]}
            """);
        var controller = new GasController(retriever);

        var response = Assert.IsType<OkObjectResult>(await controller.GetDailyGasData(
            new DateTimeOffset(2024, 1, 2, 0, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2024, 1, 7, 0, 0, 0, TimeSpan.Zero), CancellationToken.None));

        var days = Assert.IsAssignableFrom<IEnumerable<GasUsage>>(response.Value).ToArray();
        Assert.Null(days[1].GasReading);
        Assert.Null(days[1].GasConsumption);
        Assert.Null(days[2].GasConsumption);
        Assert.Equal(5m, days[3].GasConsumption);
        Assert.Null(days[4].GasConsumption);
        Assert.Equal(5m, days[5].GasConsumption);
    }

    [Fact]
    public async Task GetDailyGasData_NoReadings_ReturnsEmptyResult()
    {
        var (retriever, _) = CreateRetriever("""{"results":[{"statement_id":0}]}""");
        var controller = new GasController(retriever);

        var response = Assert.IsType<OkObjectResult>(await controller.GetDailyGasData(
            new DateTimeOffset(2024, 1, 1, 0, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2024, 1, 2, 0, 0, 0, TimeSpan.Zero), CancellationToken.None));

        Assert.Empty(Assert.IsAssignableFrom<IEnumerable<GasUsage>>(response.Value));
    }

    [Fact]
    public async Task GetDailyGasData_JsonAndCsvResponses_IncludeReadingAndConsumption()
    {
        var (retriever, _) = CreateRetriever("""
            {"results":[{"series":[{"values":[
                ["2024-01-01T00:00:00Z",100],
                ["2024-01-02T00:00:00Z",105]
            ]}]}]}
            """);
        var response = Assert.IsType<OkObjectResult>(await new GasController(retriever).GetDailyGasData(
            new DateTimeOffset(2024, 1, 2, 0, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2024, 1, 2, 0, 0, 0, TimeSpan.Zero), CancellationToken.None));

        var json = JsonSerializer.Serialize(response.Value, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        using var document = JsonDocument.Parse(json);
        Assert.Equal(105m, document.RootElement[1].GetProperty("gasReading").GetDecimal());
        Assert.Equal(5m, document.RootElement[1].GetProperty("gasConsumption").GetDecimal());
        Assert.Equal(JsonValueKind.Null, document.RootElement[0].GetProperty("gasConsumption").ValueKind);

        var context = new DefaultHttpContext();
        await using var body = new MemoryStream();
        context.Response.Body = body;
        var writeContext = new OutputFormatterWriteContext(context,
            (stream, encoding) => new StreamWriter(stream, encoding), typeof(IEnumerable<GasUsage>), response.Value);
        await new CsvFormatter().WriteResponseBodyAsync(writeContext, Encoding.UTF8);
        body.Position = 0;
        using var reader = new StreamReader(body);
        var lines = (await reader.ReadToEndAsync()).Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        var separator = CultureInfo.CurrentCulture.TextInfo.ListSeparator;
        Assert.Equal($"Timestamp{separator}GasReading{separator}GasConsumption", lines[0]);
        Assert.EndsWith($"{separator}100{separator}", lines[1]);
        Assert.EndsWith($"{separator}105{separator}5", lines[2]);
    }

    [Fact]
    public async Task GetDailyGasData_InfluxQueryError_ThrowsInvalidOperationException()
    {
        var (retriever, _) = CreateRetriever("""{"results":[{"error":"invalid query"}]}""");
        var controller = new GasController(retriever);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => controller.GetDailyGasData(
            new DateTimeOffset(2024, 1, 1, 0, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2024, 1, 2, 0, 0, 0, TimeSpan.Zero), CancellationToken.None));

        Assert.Contains("invalid query", error.Message);
    }
}
