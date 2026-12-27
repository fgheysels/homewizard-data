using System.Globalization;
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
            return aggregation switch
            {
                EnergyAggregation.Daily => await GetDailyElectricityConsumptionAsync(fromDate, toDate, cancellationToken),
                EnergyAggregation.Monthly or EnergyAggregation.Yearly =>
                    await GetCalendarElectricityConsumptionAsync(fromDate, toDate, aggregation, cancellationToken),
                _ => throw new ArgumentOutOfRangeException(nameof(aggregation), aggregation, "Unknown energy aggregation.")
            };
        }
    
        private async Task<IEnumerable<PowerUsage>> GetDailyElectricityConsumptionAsync(
            DateTimeOffset fromDate, DateTimeOffset toDate, CancellationToken cancellationToken)
        {
            fromDate = fromDate.AddDays(-1);
            toDate = toDate.AddDays(1);

            string influxQuery =
                "SELECT time, last(totalpower_import_kwh) AS power_import, last(totalpower_export_kwh) AS power_import " +
                " FROM electricity " +
                $" WHERE time >= '{fromDate.Date:yyyy-MM-ddTHH:mm:ss.FFFZ}' and time < '{toDate.Date:yyyy-MM-ddTHH:mm:ss.FFFZ}' " +
                " GROUP BY time(24h)";

            var series = await _influxDbReader.QueryQLAsync(influxQuery, cancellationToken);

            var results = new List<PowerUsage>();

            if (series.ContainsData)
            {
                var electricitySerie = series.Results.First().Series.First();

                for (int i = 0; i < electricitySerie.Values.Count(); i++)
                {
                    var usage = ReadPowerUsage(electricitySerie.Values.ElementAt(i));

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

        private async Task<IEnumerable<PowerUsage>> GetCalendarElectricityConsumptionAsync(
            DateTimeOffset fromDate, DateTimeOffset toDate, EnergyAggregation aggregation, CancellationToken cancellationToken)
        {
            var bounds = GetCalendarQueryBounds(fromDate, toDate, aggregation);
            var results = new List<PowerUsage>();
            if (bounds == null)
            {
                return results;
            }

            string query =
                "SELECT last(totalpower_import_kwh) AS power_import, last(totalpower_export_kwh) AS power_export " +
                $"FROM electricity WHERE {bounds.Value.Predicate} GROUP BY time(24h) fill(none)";

            var response = await _influxDbReader.QueryQLAsync(query, cancellationToken);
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
                .Select(ReadPowerUsage)
                .OrderBy(reading => reading.Timestamp)
                .GroupBy(reading => new DateTime(reading.Timestamp.Year,
                    aggregation == EnergyAggregation.Monthly ? reading.Timestamp.Month : 1,
                    1, 0, 0, 0, DateTimeKind.Utc));

            PowerUsage? previous = null;
            foreach (var period in readings)
            {
                var usage = new PowerUsage
                {
                    Timestamp = period.Key,
                    PowerImportReading = period.LastOrDefault(reading => reading.PowerImportReading.HasValue)?.PowerImportReading,
                    PowerExportReading = period.LastOrDefault(reading => reading.PowerExportReading.HasValue)?.PowerExportReading
                };

                if (previous != null &&
                    (aggregation == EnergyAggregation.Monthly
                        ? previous.Timestamp.AddMonths(1) == period.Key
                        : previous.Timestamp.AddYears(1) == period.Key))
                {
                    usage.PowerImport = usage.PowerImportReading - previous.PowerImportReading;
                    usage.PowerExport = usage.PowerExportReading - previous.PowerExportReading;
                }

                if (period.Key >= bounds.Value.FirstPeriod && period.Key <= bounds.Value.LastPeriod)
                {
                    results.Add(usage);
                }

                previous = usage;
            }

            return results;
        }

        public async Task<IEnumerable<GasUsage>> GetGasConsumptionForPeriodAsync(
            DateTimeOffset fromDate, DateTimeOffset toDate, EnergyAggregation aggregation, CancellationToken cancellationToken = default)
        {
            return aggregation switch
            {
                EnergyAggregation.Daily => await GetDailyGasConsumptionAsync(fromDate, toDate, cancellationToken),
                EnergyAggregation.Monthly or EnergyAggregation.Yearly =>
                    await GetCalendarGasConsumptionAsync(fromDate, toDate, aggregation, cancellationToken),
                _ => throw new ArgumentOutOfRangeException(nameof(aggregation), aggregation, "Unknown energy aggregation.")
            };
        }

        private async Task<IEnumerable<GasUsage>> GetDailyGasConsumptionAsync(
            DateTimeOffset fromDate, DateTimeOffset toDate, CancellationToken cancellationToken = default)
        {
            fromDate = fromDate.AddDays(-1);
            toDate = toDate.AddDays(1);

            string query =
                "SELECT last(totalgas_m3) AS gas_reading FROM gas " +
                $"WHERE time >= '{fromDate.Date:yyyy-MM-ddTHH:mm:ss.FFFZ}' and time < '{toDate.Date:yyyy-MM-ddTHH:mm:ss.FFFZ}' " +
                "GROUP BY time(24h)";

            var response = await _influxDbReader.QueryQLAsync(query, cancellationToken);
            var results = new List<GasUsage>();
            if (!response.ContainsData)
            {
                return results;
            }

            var values = response.Results.First(result => result.ContainsData)
                .Series.First(series => series.Values != null && series.Values.Any()).Values;
            foreach (var row in values)
            {
                var usage = ReadGasUsage(row);

                var previous = results.LastOrDefault();
                if (previous != null && previous.Timestamp.Date.AddDays(1) == usage.Timestamp.Date)
                {
                    usage.GasConsumption = usage.GasReading - previous.GasReading;
                }

                results.Add(usage);
            }

            return results;
        }

        private async Task<IEnumerable<GasUsage>> GetCalendarGasConsumptionAsync(
            DateTimeOffset fromDate, DateTimeOffset toDate, EnergyAggregation aggregation, CancellationToken cancellationToken)
        {
            var bounds = GetCalendarQueryBounds(fromDate, toDate, aggregation);
            var results = new List<GasUsage>();
            if (bounds == null)
            {
                return results;
            }

            string query = "SELECT last(totalgas_m3) AS gas_reading " +
                $"FROM gas WHERE {bounds.Value.Predicate} GROUP BY time(24h) fill(none)";
            var response = await _influxDbReader.QueryQLAsync(query, cancellationToken);
            if (!response.ContainsData)
            {
                return results;
            }

            var readings = response.Results
                .Where(result => result.ContainsData)
                .SelectMany(result => result.Series)
                .Where(series => series.Values != null)
                .SelectMany(series => series.Values)
                .Select(ReadGasUsage)
                .OrderBy(reading => reading.Timestamp)
                .GroupBy(reading => new DateTime(reading.Timestamp.Year,
                    aggregation == EnergyAggregation.Monthly ? reading.Timestamp.Month : 1,
                    1, 0, 0, 0, DateTimeKind.Utc));

            GasUsage? previous = null;
            foreach (var period in readings)
            {
                var usage = new GasUsage
                {
                    Timestamp = period.Key,
                    GasReading = period.LastOrDefault(reading => reading.GasReading.HasValue)?.GasReading
                };

                if (previous != null &&
                    (aggregation == EnergyAggregation.Monthly
                        ? previous.Timestamp.AddMonths(1) == period.Key
                        : previous.Timestamp.AddYears(1) == period.Key))
                {
                    usage.GasConsumption = usage.GasReading - previous.GasReading;
                }

                if (period.Key >= bounds.Value.FirstPeriod && period.Key <= bounds.Value.LastPeriod)
                {
                    results.Add(usage);
                }

                previous = usage;
            }

            return results;
        }
        
        private static (DateTime FirstPeriod, DateTime LastPeriod, string Predicate)? GetCalendarQueryBounds(
            DateTimeOffset fromDate, DateTimeOffset toDate, EnergyAggregation aggregation)
        {
            var firstPeriod = new DateTime(fromDate.Year, aggregation == EnergyAggregation.Monthly ? fromDate.Month : 1, 1, 0, 0, 0, DateTimeKind.Utc);
            var lastPeriod = new DateTime(toDate.Year, aggregation == EnergyAggregation.Monthly ? toDate.Month : 1, 1, 0, 0, 0, DateTimeKind.Utc);
            var earliestInfluxDay = new DateTime(1677, 9, 21, 0, 0, 0, DateTimeKind.Utc);
            var latestInfluxDay = new DateTime(2262, 4, 11, 0, 0, 0, DateTimeKind.Utc);

            if (firstPeriod > lastPeriod || firstPeriod > latestInfluxDay)
            {
                return null;
            }

            var queryStart = firstPeriod == DateTime.MinValue
                ? firstPeriod
                : aggregation == EnergyAggregation.Monthly ? firstPeriod.AddMonths(-1) : firstPeriod.AddYears(-1);
            DateTime? queryEnd = lastPeriod.Year == 9999 && (aggregation == EnergyAggregation.Yearly || lastPeriod.Month == 12)
                ? null
                : aggregation == EnergyAggregation.Monthly ? lastPeriod.AddMonths(1) : lastPeriod.AddYears(1);

            if (queryEnd <= earliestInfluxDay)
            {
                return null;
            }

            var lowerBound = queryStart > earliestInfluxDay
                ? $"time >= '{queryStart.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture)}' AND "
                : "";
            // InfluxDB 1.x timestamps end in April 2262; GROUP BY otherwise defaults to now().
            var upperBound = queryEnd.HasValue && queryEnd.Value <= latestInfluxDay
                ? $"time < '{queryEnd.Value.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture)}'"
                : "time <= '2262-04-11T23:47:16.854775806Z'";
            return (firstPeriod, lastPeriod, lowerBound + upperBound);
        }

        private static GasUsage ReadGasUsage(IEnumerable<object> values)
        {
            var timestamp = (JsonElement)values.ElementAt(0);
            var reading = values.ElementAt(1);
            return new GasUsage
            {
                Timestamp = timestamp.GetDateTime(),
                GasReading = reading != null ? ((JsonElement)reading).GetDecimal() : null
            };
        }

        private static PowerUsage ReadPowerUsage(IEnumerable<object> values)
        {
            var timestamp = values.ElementAt(0);
            var powerImport = values.ElementAt(1);
            var powerExport = values.ElementAt(2);

            return new PowerUsage
            {
                Timestamp = ((JsonElement)timestamp).GetDateTime(),
                PowerImportReading = powerImport != null ? ((JsonElement)powerImport).GetDecimal() : null,
                PowerExportReading = powerExport != null ? ((JsonElement)powerExport).GetDecimal() : null
            };
        }
    }
}
