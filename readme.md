# HomeWizard data

This project collects electricity and gas measurements from a HomeWizard P1
meter and stores them beyond the retention period of the HomeWizard app. The
stored data is exposed through an API for analysis, including battery
simulations in Excel.

## Components

![Component overview](./static/img/overview.jpg)

- **Data Retriever** periodically reads the P1 meter and writes measurements.
- **InfluxDB** stores the electricity and gas history.
- **Energy API** exposes the stored data to clients.

The components can run on a Raspberry Pi using either deployment method:

- [Docker Compose installation](./docker-compose.md)
- [K3s installation](./k3s.md)

## Use the data in Excel

In Excel, select **Data > From Web** and enter the energy API URL with
`fromDate` and `toDate` query parameters:

![Fetch data from web](./static/img/excel_fetch_data.jpg)

For example, the default Docker Compose URL is:

```text
http://192.168.1.20:8081/api/electricity/daily?fromDate=2024-03-10&toDate=2024-04-16
```

For K3s with the included Traefik ingress, use `/energy-api/` instead of
`/api/`:

```text
http://192.168.1.20/energy-api/electricity/daily?fromDate=2024-03-10&toDate=2024-04-16
```

Replace the IP address and port as needed for your installation.

In the dialog that appears, select **To Table**:

![Transform data](./static/img/excel_convert_data.jpg)

Accept the default options with no delimiter:

![Table conversion](./static/img/excel_to_table.jpg)

Expand each record using the column header:

![Expand records](./static/img/excel_convert_data2.jpg)

Select the columns, then use **Close & Load** to load the table into Excel:

![Tabular data](./static/img/excel_expanded_data.jpg)

## Building from source

The Data Retriever and Energy API source projects target .NET 11 and require
the .NET 11 SDK to build. They enable .NET 11 runtime async for asynchronous
operations. Images built from this checkout use .NET 11, including ARM64 images
for Raspberry Pi.

For component-specific build and operations information, see:

- [Data Retriever](./dataretriever/readme.md)
- [Energy API](./energy-api/readme.md)
- [InfluxDB](./influxdb/readme.md)
