# Project overview

This repository collects and stores household energy measurements for the long term.
A HomeWizard P1 meter exposes the measurements through its local API.  The project
is primarily intended to preserve electricity and gas history beyond the retention
period of the HomeWizard application and make that history available for analysis,
including battery-simulation calculations in Excel.

The solution consists of three deployed components:

1. `dataretriever` is a .NET 11 console application that periodically reads the P1 meter
   and writes measurements to InfluxDB.
2. `influxdb` is InfluxDB 1.8.10, which persists the measurements on a Raspberry Pi.
3. `energy-api` is a .NET 11 ASP.NET Core API that reads InfluxDB and exposes the stored
   data to clients such as Microsoft Excel.

# Repository layout

- `readme.md` - project overview and Excel usage.
- `dataretriever/` - the collection application, its Dockerfiles, and Kubernetes manifest.
- `energy-api/` - the ASP.NET Core API, its Dockerfiles, and Kubernetes manifest.
- `influxdb/` - the InfluxDB Kubernetes StatefulSet, service, ingress, and operations notes.
- `misc/` - additional project resources.
- `static/` - documentation images.

# Technology and architecture

- Both application projects target .NET 11 and use C# with nullable reference types,
  implicit usings, and runtime async enabled.
- Data collector and API configuration is read from environment variables by the
  Microsoft.Extensions.Configuration packages.
- The collector uses `Fg.HomeWizard.EnergyApi.Client` to communicate with the P1 meter.
- InfluxDB communication uses HTTP and InfluxDB line protocol or InfluxQL.
- The API uses controllers, dependency injection, `HttpClient`, Swagger/Swashbuckle,
  JSON, and CSV output.
- Kubernetes resources use namespaces, Deployments or a StatefulSet, Services,
  persistent storage, and Traefik IngressRoute resources.
- The production runtime is a Raspberry Pi ARM64 K3s cluster.

# Data flow

1. The datacollector discovers the configured HomeWizard P1 host and reads its current
   measurements.
2. The collector writes two measurement series to the `home_energy` database:
   - `electricity`: `totalpower_import_kwh` and `totalpower_export_kwh`
   - `gas`: `totalgas_m3`
3. The measurements are tagged with the HomeWizard device ID and calendar dimensions.
4. The energy API queries InfluxDB and returns electricity usage for a requested period.
5. Traefik exposes the API externally under `/energy-api/`; the path is rewritten to
   `/api/`.

# Data collector conventions

- Keep collection and persistence concerns in `dataretriever/src/Fg.Homewizard.DataCollector/`.
- `Program.cs` owns scheduling and orchestration.
- `Settings/` contains configuration models.
- `Persistence/InfluxDbWriter.cs` owns InfluxDB writes and line protocol generation.
- The Kubernetes deployment uses a 10-minute collection interval.
- Collection timing is aligned to the configured interval; preserve cancellation and
  graceful console shutdown behavior.
- Do not write electricity and gas measurements outside the collector's existing result
  handling pattern.
- Preserve the existing measurement tags and field names because they are part of the
  stored InfluxDB schema.

# Energy API conventions

- Keep application code under
  `energy-api/src/Fg.Homewizard.EnergyApi/Fg.Homewizard.EnergyApi/`.
- `Controllers/` contains HTTP endpoints.
- `Services/` contains data aggregation and calculation logic.
- `Clients/` contains InfluxDB HTTP access.
- `Models/` contains API response types.
- `Configuration/` contains strongly typed configuration models.
- Keep API routes lower-case and controller-based unless an existing requirement
  intentionally changes that convention.
- Preserve support for JSON and CSV where it is declared by a controller.
- Swagger UI is served at `/api/docs`.
- InfluxQL query and response-model changes must remain compatible with InfluxDB 1.8.

# Configuration

Use the standard double-underscore environment-variable convention.

Data collector:

- `RequestIntervalInMinutes`
- `HomeWizard__P1HostName`
- `InfluxDb__InfluxDbAddress`
- `InfluxDb__DatabaseName`

Energy API:

- `InfluxDb__InfluxDbUrl`
- `InfluxDb__DatabaseName`
- `Logging__LogLevel__Default`

Configuration required for a component must be validated with clear startup errors,
following the existing `ConfigurationErrorsException` approach in the collector.

# Building

Install the .NET 11 SDK and run commands from the relevant project directory.

Data collector:

```powershell
dotnet restore .\src\Fg.Homewizard.DataCollector\Fg.Homewizard.DataCollector.sln
dotnet build .\src\Fg.Homewizard.DataCollector\Fg.Homewizard.DataCollector.sln
dotnet run --project .\src\Fg.Homewizard.DataCollector\Fg.Homewizard.DataCollector.csproj
```

Energy API:

```powershell
dotnet restore .\src\Fg.Homewizard.EnergyApi\Fg.Homewizard.EnergyApi.sln
dotnet build .\src\Fg.Homewizard.EnergyApi\Fg.Homewizard.EnergyApi.sln
dotnet run --project .\src\Fg.Homewizard.EnergyApi\Fg.Homewizard.EnergyApi\Fg.Homewizard.EnergyApi.csproj
```

Run the smallest relevant solution build after a C# change.  There is currently no
automated test project in the repository.

# Docker and Kubernetes

- Keep Docker build context behavior in mind: Dockerfiles are located inside their
  application project folders.
- The data collector has an ARM64 Dockerfile.
- The energy API has AMD64 and ARM64 Dockerfiles.
- Build ARM64 images on an ARM64 system or with Docker buildx.
- Kubernetes deployments and services use the `homewizard-data` namespace.
- InfluxDB uses the `influxdb` namespace and stores data at `/var/lib/influxdb`.
- Preserve the collector's `hostNetwork: true` setting if mDNS discovery must remain
  available from Kubernetes.
- Component-specific deployment instructions are in the relevant component
  `readme.md` files.