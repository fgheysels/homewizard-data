# Docker Compose on Raspberry Pi

The Compose stack runs all three components on a 64-bit Raspberry Pi with Docker
Engine and the Docker Compose plugin. It pulls the published ARM64 application
images from Docker Hub; source code and a .NET SDK are not needed on the Pi.
The Kubernetes manifests remain available for K3s deployments.

## Prerequisites

- A 64-bit Linux installation on the Pi, with network access to the P1 meter
  and the container registries. Check that `dpkg --print-architecture` returns
  `arm64` on Raspberry Pi OS.
- Docker Engine and the Docker Compose plugin. Docker Desktop is not required.
- A P1 meter with its local API enabled, and an existing writable directory for
  InfluxDB data. When migrating from K3s, back up the data and stop the existing
  collector and InfluxDB before starting Compose; see the migration section below.

For 64-bit Raspberry Pi OS based on Debian Bookworm or Trixie, install Docker
from its official Debian repository:

```bash
sudo apt update
sudo apt install ca-certificates curl
sudo install -m 0755 -d /etc/apt/keyrings
sudo curl -fsSL https://download.docker.com/linux/debian/gpg -o /etc/apt/keyrings/docker.asc
sudo chmod a+r /etc/apt/keyrings/docker.asc
sudo tee /etc/apt/sources.list.d/docker.sources <<EOF
Types: deb
URIs: https://download.docker.com/linux/debian
Suites: $(. /etc/os-release && echo "$VERSION_CODENAME")
Components: stable
Architectures: $(dpkg --print-architecture)
Signed-By: /etc/apt/keyrings/docker.asc
EOF
sudo apt update
sudo apt install docker-ce docker-ce-cli containerd.io docker-buildx-plugin docker-compose-plugin
sudo systemctl enable --now docker
sudo docker compose version
sudo docker run hello-world
```

For other operating systems or existing conflicting packages, consult the
[Docker installation instructions](https://docs.docker.com/engine/install/debian/).
Check whether any conflicting packages are needed by the existing K3s setup
before removing them. The commands below assume your user can access Docker;
otherwise prefix them with `sudo`. Membership of the `docker` group grants
root-level privileges.

## Start the stack

Copy `compose.yaml` and `.env.example` to the same directory on the Pi. From
that directory:

1. If migrating from K3s, stop its collector and InfluxDB workload and back up
   the existing data as described below.
2. Copy `.env.example` to `.env` and set `HOMEWIZARD_P1_HOSTNAME` to the P1
   meter's discovery name. The meter's local API must be enabled. Set or confirm
   the three image references in `.env`; optionally change the collection
   interval or API port.
3. Run `docker compose pull` followed by `docker compose up -d`.
4. Check `docker compose ps` and `docker compose logs -f`. The collector waits
   for InfluxDB and its `home_energy` database before starting.

The image references `INFLUXDB_IMAGE`, `DATARETRIEVER_IMAGE` and
`ENERGY_API_IMAGE` are required. The example uses the tags in the Kubernetes
manifests; the published application images may not contain changes made since
those tags were published. Use ARM64 application images and an InfluxDB 1.8
image compatible with the existing data.

All services use Docker's `json-file` logging driver with rotation: up to three
5 MB files per container. View recent logs with
`docker compose logs -f --tail=100` or add a service name (`influxdb`,
`dataretriever`, or `energy-api`). Older logs are discarded as files rotate, and
Docker removes a container's logs when the container is removed.

The API is available at `http://<pi-ip>:8081/api/` and its Swagger UI at
`http://<pi-ip>:8081/api/docs` by default, leaving host port 8080 available for
Pi-hole. Set `ENERGY_API_PORT` in `.env` to another free host port if needed;
update an existing `.env` file if it still specifies port 8080. For example:

```
http://<pi-ip>:8081/api/electricity/daily?fromDate=2024-03-10&toDate=2024-04-16
```

Compose does not include Traefik: existing Kubernetes URLs under `/energy-api/`
must be changed to `/api/` and the configured API port. The API is published on
the Pi's network interfaces without authentication; restrict access using your
network or firewall. InfluxDB is published only on the Pi's loopback interface
for the collector, which uses host networking for mDNS discovery. The API accesses
InfluxDB through the Compose network. This host-network arrangement requires
Linux and port 8086 to be free on the Pi.

InfluxDB uses `/var/lib/influxdb` on the Pi by default, matching the K3s
deployment. The directory must already exist and be writable by the container;
Compose will not create it. Data survives `docker compose down`. Back up this
directory regularly; deleting it deletes the stored measurements.

To use a different location, set `INFLUXDB_DATA_DIR` in `.env` to an existing
directory. An empty directory is initialized with the `home_energy` database
and InfluxDB's default infinite retention policy.

## Moving existing K3s data

Stop the K3s InfluxDB workload and the collector before migrating; never run two
InfluxDB instances against the same data directory. Make and verify a backup
first. On the same Pi, check that `/var/lib/influxdb` contains the existing
InfluxDB data before starting Compose. Alternatively, restore a backup into
the configured data directory. Existing databases and
retention policies are preserved. Ensure the restored data contains
`home_energy`. If the InfluxDB container is unhealthy because that database is
missing, create it before starting the applications:

```bash
docker compose up -d influxdb
docker compose exec influxdb influx -execute 'CREATE DATABASE "home_energy" WITH DURATION 10000d'
docker compose up -d
```

To stop the stack, run `docker compose down`. To update images, change their
tags in `.env` if needed, then run `docker compose pull` and
`docker compose up -d`.
