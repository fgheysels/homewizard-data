# K3s installation

The Kubernetes manifests deploy InfluxDB, the Data Retriever, and the Energy
API to a K3s cluster. The collector uses host networking for P1 meter discovery.
Traefik exposes the API under `/energy-api/` and rewrites requests to `/api/`.

## Prerequisites

- A running K3s cluster with `kubectl` access and Traefik installed, including
  the Traefik `IngressRoute` and `Middleware` CRDs.
- A HomeWizard P1 meter on the network with its local API enabled.
- Container images suitable for the cluster's architecture. The checked-in
  application manifests reference published ARM64 images.
- A node for the InfluxDB persistent volume. The checked-in manifest selects a
  node named `raspberrypi` and the local path `/var/lib/influxdb`; adjust the
  node name and path in `influxdb/deploy/deployment.yaml` for your cluster.

Before deploying, review the image tags and configuration in the manifests.
In particular, set `HomeWizard__P1HostName` in
`dataretriever/deploy/k8s/deployment.yaml` to your P1 meter's discovery name.
Both applications use the `home_energy` database by default.

If reusing existing InfluxDB data, stop the other collector and InfluxDB
instance first, and make and verify a backup. Never run two InfluxDB instances
against the same data directory. Restore any backup to the configured path
before deploying InfluxDB.

## Deploy

Run these commands from the repository root:

```bash
kubectl apply -f influxdb/deploy/deployment.yaml
kubectl -n influxdb rollout status statefulset/influxdb
```

For a new installation without an existing `home_energy` database, create it:

```bash
kubectl -n influxdb exec influxdb-0 -- influx -execute 'CREATE DATABASE "home_energy" WITH DURATION 10000d'
```

For restored data, verify that `home_energy` exists and retains its expected
retention policy instead of recreating it. See the [InfluxDB operations
notes](./influxdb/readme.md) for backup, restore, and database inspection.

Deploy the applications:

```bash
kubectl apply -f dataretriever/deploy/k8s/deployment.yaml
kubectl apply -f energy-api/deploy/k8s/deployment.yaml
kubectl -n homewizard-data get pods
```

The included Traefik ingress makes daily electricity data available at:

```text
http://<cluster-ip>/energy-api/electricity/daily?fromDate=2024-03-10&toDate=2024-04-16
```

For component-specific build and deployment details, see the [Data Retriever
readme](./dataretriever/readme.md) and [Energy API readme](./energy-api/readme.md).
