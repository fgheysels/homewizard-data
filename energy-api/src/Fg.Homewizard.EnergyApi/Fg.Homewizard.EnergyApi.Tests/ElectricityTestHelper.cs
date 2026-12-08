using System.Net;
using System.Text;
using Fg.Homewizard.EnergyApi.Clients;
using Fg.Homewizard.EnergyApi.Configuration;
using Fg.Homewizard.EnergyApi.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Fg.Homewizard.EnergyApi.Tests.Unit;

internal static class ElectricityTestHelper
{
    internal static (EnergyConsumptionRetriever Retriever, InfluxHandler Handler) CreateRetriever(string json)
    {
        var handler = new InfluxHandler(json);
        var reader = new InfluxDbReader(new HttpClient(handler),
            Options.Create(new InfluxDbSettings { InfluxDbUrl = "http://localhost", DatabaseName = "home_energy" }),
            NullLogger<InfluxDbReader>.Instance);
        return (new EnergyConsumptionRetriever(reader, NullLogger<EnergyConsumptionRetriever>.Instance), handler);
    }

    internal sealed class InfluxHandler(string json) : HttpMessageHandler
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
