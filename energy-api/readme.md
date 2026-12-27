## Build and deploy energy-api

The Energy API is an API which exposes the Homewizard Energy data that is stored in the InfluxDb database.

`GET /api/electricity/daily?fromDate=2024-03-10&toDate=2024-04-16` returns
daily electricity import and export in kWh. Both dates are inclusive; their date
parts are interpreted as UTC calendar days. Each result contains the day's last
cumulative meter readings and the difference from the preceding day's readings.
The response also includes the preceding day as a baseline. Consumption is null
if either day's import or export reading is missing, including for the first
result. JSON and CSV are supported.

`GET /api/electricity/monthly?fromYear=2023&toYear=2024` returns electricity
import and export in kWh for UTC calendar months with readings in the inclusive
year range. Both year parameters are required, must be between 1 and 9999, and
`fromYear` must not exceed `toYear`. Each timestamp identifies the first day of
the month. Consumption is the difference between the last available cumulative
readings in that month and the preceding month, including December of the
previous year for January. If a preceding month or a field is missing, the
corresponding consumption is null. The current month is month-to-date; missing
readings near month boundaries mean the difference may not cover exactly one
calendar month. JSON and CSV are supported.

`GET /api/electricity/yearly` returns electricity import and export for every UTC calendar
year with recorded data. Each result's timestamp identifies January 1 of that year;
the readings are the last available cumulative meter readings for that year, and
consumption is the difference from the previous year's last readings. Consumption
is null when the previous year has no readings (including the first recorded year).
The current year's consumption is year-to-date. If readings near year boundaries
are missing, the difference covers the actual time between the available readings,
which may not coincide exactly with the calendar year. JSON and CSV are supported.

`GET /api/gas/daily?fromDate=2024-03-10&toDate=2024-04-16` returns daily gas
consumption in m³. Both dates are inclusive; their date parts are interpreted as
UTC calendar days. Each result contains the day's last cumulative gas reading
and its difference from the preceding day's reading. The response includes the
preceding day as a baseline. Consumption is null when either reading is missing,
including for the first result. JSON and CSV are supported.

`GET /api/gas/monthly?fromYear=2023&toYear=2024` returns gas consumption in m³
for UTC calendar months with readings in the inclusive year range. Both years
are required, must be between 1 and 9999, and `fromYear` must not exceed
`toYear`. Each timestamp identifies the first day of the month. Consumption is
the difference between the last available cumulative readings in the month and
the preceding month, including December of the previous year for January.
Consumption is null if either period has no reading. The current month is
month-to-date. Missing readings near boundaries mean the difference may not cover
exactly one calendar month. JSON and CSV are supported.

`GET /api/gas/yearly` returns gas consumption in m³ for every UTC calendar year
with recorded data. Each timestamp identifies January 1, and consumption is the
difference between that year's last available cumulative reading and the
preceding year's. Consumption is null if either period has no reading, including
the first recorded year. The current year is year-to-date. Missing readings near
boundaries mean the difference may not cover exactly one calendar year. JSON and
CSV are supported.

Run the API tests from the `energy-api` directory with:

```powershell
dotnet test .\src\Fg.Homewizard.EnergyApi\Fg.Homewizard.EnergyApi.Tests\Fg.Homewizard.EnergyApi.Tests.Unit.csproj
```

You can pull an existing image from [Dockerhub](https://hub.docker.com/r/fgheysels/homewizard-energy-api/tags).

### Building for ARM64 devices

For detailed information, see the same section on the Data Retriever section.

```
docker buildx build . --platform linux/arm64 -f .\Dockerfile-arm64 -t homewizard-energy-api:<tag>
```

### Push to dockerhub

- Build the container locally
- Tag the container so that it can be pushed to dockerhub:
  ```
  docker tag homewizard-energy-api:001 docker.io/fgheysels/homewizard-energy-api:001
  ```
- Make sure to be logged in with Docker Hub via `docker login`
- Push the image to the repository `docker push fgheysels/homewizard-energy-api:0.0.1`

- Pull image `docker pull docker.io/fgheysels/homewizard-energy-api:0.0.1`

### Deploy

Deploy the component on a Kubernetes cluster by simply deploying the deployment manifest.

```
kubectl apply -f .\deploy\k8s\deployment.yaml -n homewizard-data
```

Before being able to deploy the deployment manifest, it is possible that some CRD's need to be installed first.
This can be done via
```
kubectl apply -f https://raw.githubusercontent.com/traefik/traefik/v2.10/docs/content/reference/dynamic-configuration/kubernetes-crd-definition-v1.yml
```