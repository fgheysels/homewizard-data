using System.Text.Json;
using Fg.Homewizard.EnergyApi.Clients;
using Fg.Homewizard.EnergyApi.Models;

namespace Fg.Homewizard.EnergyApi.Services
{
    public class EnergyConsumptionRetriever
    {
        private readonly InfluxDbReader _influxDbReader;
        private readonly ILogger<EnergyConsumptionRetriever> _logger;

        public EnergyConsumptionRetriever(InfluxDbReader dbReader, ILogger<EnergyConsumptionRetriever> logger)
        {
            _influxDbReader = dbReader;
            _logger = logger;
        }

        public async Task<IEnumerable<PowerUsage>> GetElectricityConsumptionForPeriodAsync(DateTimeOffset fromDate, DateTimeOffset toDate, EnergyAggregation aggregation, CancellationToken cancellationToken = default)
        {
            if (aggregation == EnergyAggregation.Yearly)
            {
                return await GetYearlyElectricityConsumptionAsync(fromDate, toDate, cancellationToken);
            }

            string interval = aggregation switch
            {
                EnergyAggregation.Daily => "24h",
                EnergyAggregation.Monthly => throw new NotSupportedException($"The {aggregation} aggregation is not supported yet."),
                _ => throw new ArgumentOutOfRangeException(nameof(aggregation), aggregation, "Unknown energy aggregation.")
            };

            fromDate = fromDate.AddDays(-1);
            toDate = toDate.AddDays(1);

            string influxQuery =
                "SELECT time, last(totalpower_import_kwh) AS power_import, last(totalpower_export_kwh) AS power_import " +
                " FROM electricity " +
                $" WHERE time >= '{fromDate.Date:yyyy-MM-ddTHH:mm:ss.FFFZ}' and time < '{toDate.Date:yyyy-MM-ddTHH:mm:ss.FFFZ}' " +
                $" GROUP BY time({interval})";

            var series = await _influxDbReader.QueryQLAsync(influxQuery, cancellationToken);

            var results = new List<PowerUsage>();

            if (series.ContainsData)
            {
                var electricitySerie = series.Results.First().Series.First();

                for (int i = 0; i < electricitySerie.Values.Count(); i++)
                {
                    var dataEntry = electricitySerie.Values.ElementAt(i);

                    var dateTimeObject = dataEntry.ElementAt(0);
                    var powerImportObject = dataEntry.ElementAt(1);
                    var powerExportObject = dataEntry.ElementAt(2);

                    PowerUsage usage = new PowerUsage
                    {
                        Timestamp = ((JsonElement)dateTimeObject).GetDateTime(),
                        PowerImportReading = powerImportObject != null ? ((JsonElement)powerImportObject).GetDecimal() : null,
                        PowerExportReading = powerExportObject != null ? ((JsonElement)powerExportObject).GetDecimal() : null
                    };

                    if (i != 0 &&
                        usage.PowerImportReading != null && usage.PowerExportReading != null &&
                        results[i - 1].PowerImportReading != null && results[i - 1].PowerExportReading != null)
                    {
                        usage.PowerExport = usage.PowerExportReading.Value - results[i - 1].PowerExportReading.Value;
                        usage.PowerImport = usage.PowerImportReading.Value - results[i - 1].PowerImportReading.Value;
                    }

                    results.Add(usage);

                }
            }

            return results;
        }

        private async Task<IEnumerable<PowerUsage>> GetYearlyElectricityConsumptionAsync(
            DateTimeOffset fromDate, DateTimeOffset toDate, CancellationToken cancellationToken)
        {
            // GROUP BY otherwise defaults its upper time bound to now, omitting future-dated readings.
            const string query =
                "SELECT last(totalpower_import_kwh) AS power_import, last(totalpower_export_kwh) AS power_export " +
                "FROM electricity WHERE time <= '2262-04-11T23:47:16.854775806Z' GROUP BY time(24h) fill(none)";

            var response = await _influxDbReader.QueryQLAsync(query, cancellationToken);
            var results = new List<PowerUsage>();
            if (!response.ContainsData)
            {
                return results;
            }

            var readings = response.Results
                .Where(result => result.ContainsData)
                .SelectMany(result => result.Series)
                .Where(series => series.Values != null)
                .SelectMany(series => series.Values)
                .Select(values => values.ToArray())
                .Select(values => new PowerUsage
                {
                    Timestamp = ((JsonElement)values[0]).GetDateTime(),
                    PowerImportReading = values[1] != null ? ((JsonElement)values[1]).GetDecimal() : null,
                    PowerExportReading = values[2] != null ? ((JsonElement)values[2]).GetDecimal() : null
                })
                .OrderBy(reading => reading.Timestamp)
                .GroupBy(reading => reading.Timestamp.Year);

            PowerUsage? previous = null;
            foreach (var year in readings)
            {
                var usage = new PowerUsage
                {
                    Timestamp = new DateTime(year.Key, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                    PowerImportReading = year.LastOrDefault(reading => reading.PowerImportReading.HasValue)?.PowerImportReading,
                    PowerExportReading = year.LastOrDefault(reading => reading.PowerExportReading.HasValue)?.PowerExportReading
                };

                if (previous != null && previous.Timestamp.Year == year.Key - 1)
                {
                    usage.PowerImport = usage.PowerImportReading - previous.PowerImportReading;
                    usage.PowerExport = usage.PowerExportReading - previous.PowerExportReading;
                }

                if (year.Key >= fromDate.Year && year.Key <= toDate.Year)
                {
                    results.Add(usage);
                }

                previous = usage;
            }

            return results;
        }
    }
}
