# Jeeves

**A self-hosted, touchscreen-friendly home automation and monitoring dashboard built with Vue 3, TypeScript, C#, Home Assistant, Docker, and SQLite—running on a Raspberry Pi 5.**

Jeeves brings home controls and household information into a single browser dashboard. It currently integrates with Home Assistant for live device states, lighting control, and upcoming Google Calendar appointments. The next major feature is independently storing electricity consumption from an Xcel smart meter for long-term charts.

> **Project status (December 2026):** The Vue dashboard, Home Assistant, lighting controls, live environmental sensors, and seven-day Google Calendar agenda are working in development. The C# energy collector builds, connects to Home Assistant, and validates its SQLite database. **Xcel meter authorization is still pending**, so automated energy readings are intentionally disabled. Features and availability can evolve; the repository is under active development.

## Contents

- [Features and status](#features-and-status)
- [Technology stack](#technology-stack)
- [System architecture](#system-architecture)
- [Repository and Pi directory structure](#repository-and-pi-directory-structure)
- [Addresses and ports](#addresses-and-ports)
- [Prerequisites](#prerequisites)
- [Frontend development with Docker](#frontend-development-with-docker)
- [Build and publish the Vue website](#build-and-publish-the-vue-website)
- [Docker and Home Assistant administration](#docker-and-home-assistant-administration)
- [C# energy collector](#c-energy-collector)
- [SQLite database](#sqlite-database)
- [Google Calendar](#google-calendar)
- [Git and GitHub workflow](#git-and-github-workflow)
- [Backups and security](#backups-and-security)
- [Troubleshooting](#troubleshooting)
- [Roadmap](#roadmap)

## Features and status

| Feature | Status | Notes |
| --- | --- | --- |
| Raspberry Pi 5 with USB SSD boot | Working | Raspberry Pi OS Desktop, ARM64 |
| Vue 3 dashboard served through Nginx | Working | Available on the local network |
| Home Assistant login and WebSocket updates | Working | Reuses Home Assistant authentication |
| Environmental sensors | Working | Temperature, humidity, and battery information from connected sensors |
| Lighting and smart-device controls | Working | Individual device availability depends on Home Assistant |
| Google Calendar on Home page | Working in local development | Real appointments for today plus the next six days; production requires a Vue rebuild |
| SQLite energy history | Ready | Local database on SSD with `energy_samples` table |
| C# energy collector | Built and tested | .NET 10, HA API authentication and database checks verified |
| Hourly energy timer | Installed, disabled | Waiting for Xcel meter certificate acceptance and energy sensor IDs |
| Energy usage charts / history API | Planned | Will display data stored independently of Xcel's historical charts |
| Fullscreen touchscreen/kiosk experience | Planned | Frontend designed for use with a dedicated monitor |

## Technology stack

| Layer | Technology |
| --- | --- |
| Hardware / OS | Raspberry Pi 5, Raspberry Pi OS Desktop 64-bit, USB SSD |
| Frontend | Vue 3, TypeScript, Vite, Pinia, Tailwind CSS |
| Frontend-to-HA integration | `home-assistant-js-websocket`, authenticated WebSocket connection |
| Backend / scheduled jobs | C# / .NET 10 (`net10.0`) |
| Database | SQLite (`Microsoft.Data.Sqlite` in C#) |
| Home automation | Home Assistant Container |
| Deployment | Docker Compose, Nginx, `node:24-alpine` for Vue tooling |
| Scheduling | `systemd` service and hourly timer |
| Development | VS Code, GitHub Copilot, Git, DB Browser for SQLite |

**Important environment rule:** Node.js and npm are **not installed directly on the Raspberry Pi**. Vue development and builds run inside a temporary Docker container. In contrast, **the .NET SDK is installed directly on the Pi** in `~/.dotnet`.

## System architecture

```text
Google Calendar ──────┐
Govee temperature ────┤
Lights / smart plugs ─┼──> Home Assistant (Docker, port 8123)
                      │       │
Xcel smart meter ─────┘       ├──> authenticated WebSocket ──> Vue 3 / Jeeves UI
  (authorization pending)     │                                (Nginx, port 80)
                              └──> REST sensor states
                                        │
                                  C# Energy Collector
                                  (.NET 10, hourly*)
                                        │
                                  SQLite on SSD
                                        │
                               Future ASP.NET Core API
                                        │
                                 Energy charts in Vue

* Hourly timer installed but currently disabled until the meter is authorized.
```

Home Assistant owns the device integrations. The Vue dashboard provides a custom user interface. The C# collector will persist **actual cumulative energy readings** to an independent SQLite file, so historical data is not tied to Xcel's website retention or visualizations.

## Repository and Pi directory structure

The GitHub repository is [chrisdrzal/jeeves](https://github.com/chrisdrzal/jeeves). Open **`/home/drizzzle/jeeves`** as the VS Code workspace.

```text
/home/drizzzle/
├── jeeves/                              # Git repository (tracked source code)
│   ├── .git/
│   ├── .github/
│   │   └── copilot-instructions.md      # Instructions for GitHub Copilot
│   ├── README.md                        # This file
│   ├── web/                             # Vue 3 / Vite / TypeScript app
│   │   ├── src/
│   │   ├── public/
│   │   ├── package.json
│   │   ├── package-lock.json
│   │   ├── vite.config.ts
│   │   ├── node_modules/                 # Ignored by Git
│   │   └── dist/                         # Production build, ignored by Git
│   └── backend/
│       └── energy-collector/
│           ├── Program.cs
│           ├── Jeeves.EnergyCollector.csproj
│           ├── collector.env.example
│           ├── jeeves-energy-collector.service
│           ├── jeeves-energy-collector.timer
│           └── publish/                 # Compiled output, ignored by Git
│
├── jeeves-docker/                       # Local deployment files (NOT in Git)
│   ├── homeassistant/
│   │   └── compose.yaml
│   └── web/
│       ├── compose.yaml
│       └── nginx.conf
│
└── jeeves-data/                         # Persistent SSD data (NOT in Git)
    ├── homeassistant/
    │   └── config/                      # Home Assistant integrations/history
    └── energy/
        ├── jeeves_energy.db             # SQLite database
        └── collector.env                # Private API token/config, mode 600
```

The repository was reorganized in December 2026. **Do not use older paths** such as `~/jeeves-web/jeeves` or `~/jeeves-services` in new scripts, docs, or Docker mounts.

`~/jeeves-docker` and `~/jeeves-data` intentionally live **outside** the public GitHub repository. A clone of this repository alone does not contain Home Assistant data, Docker Compose configuration, Google credentials, or energy history.

## Addresses and ports

| URL | Purpose |
| --- | --- |
| `http://localhost:5173` | Vite development site, while the Docker dev command is running on Jeeves |
| `http://jeeves.local:5173` | Development site from another LAN device (when reachable) |
| `http://localhost` | Production Jeeves site on the Pi (Nginx, port 80) |
| `http://jeeves.local` | Production Jeeves site from the LAN |
| `http://localhost:8123` | Home Assistant on the Pi |
| `http://jeeves.local:8123` | Home Assistant from the LAN |

These are local-network HTTP URLs, not an internet-facing hosted service. Browser authentication storage for `localhost` and `jeeves.local` can be different; connecting Home Assistant again from a new origin may be necessary.

## Prerequisites

The current Jeeves Pi has:

- Raspberry Pi OS Desktop, 64-bit (`uname -m` prints `aarch64`).
- Docker and Docker Compose installed; containers use automatic restart unless stopped.
- Git, VS Code, Chromium, and the mounted SSD.
- SQLite tools and **DB Browser for SQLite** (`sqlitebrowser`).
- .NET 10 SDK installed in `~/.dotnet` (previously confirmed version `10.0.405`; run `dotnet --version` to check the current version).
- Home Assistant configured with compatible local smart-home devices and Google Calendar access.

**Do not install Node.js/npm directly on the Pi** simply to run the frontend. The documented Docker commands are the supported project workflow.

If `.NET` is installed but `dotnet` is not found, ensure `~/.bashrc` includes:

```bash
export DOTNET_ROOT="$HOME/.dotnet"
export PATH="$DOTNET_ROOT:$PATH"
```

Then open a new terminal or run `source ~/.bashrc`.

## Frontend development with Docker

**1. In VS Code, choose `File → Save All` before testing changes.**

**2. On the Pi's local terminal, run:**

```bash
cd ~/jeeves/web

sudo docker run --rm -it \
  --user "$(id -u):$(id -g)" \
  -e npm_config_cache=/tmp/npm-cache \
  -p 5173:5173 \
  -v "$PWD:/app" \
  -w /app \
  node:24-alpine \
  sh -c 'npm ci && npm run dev -- --host 0.0.0.0'
```

**3. Open [`http://localhost:5173`](http://localhost:5173)** in Chromium on Jeeves. Vite hot-reloads on saved source changes. Keep the terminal open and press **Ctrl+C** to stop the development server.

The production site at `http://localhost` continues to serve its last built version independently of Vite.

## Build and publish the Vue website

**Always save all files in VS Code before building.** The commands below run npm **inside Docker**, not on the Pi host.

```bash
cd ~/jeeves/web

sudo docker run --rm \
  --user "$(id -u):$(id -g)" \
  -e npm_config_cache=/tmp/npm-cache \
  -v "$PWD:/app" \
  -w /app \
  node:24-alpine \
  sh -c 'npm ci && npm run build'
```

The build writes to `~/jeeves/web/dist`. Nginx bind-mounts that directory **read-only**, so a successful build updates the live website automatically: no Nginx restart is normally necessary. Open `http://jeeves.local` and press **Ctrl+Shift+R** in Chromium to load the updated files.

This is **deployment**, not a GitHub push. Use VS Code Source Control to commit and sync source changes separately.

## Docker and Home Assistant administration

The production containers are **`homeassistant`** and **`jeeves-web`**. Compose configurations live outside Git, under `~/jeeves-docker`.

### Inspect the containers

```bash
sudo docker ps --format 'table {{.Names}}\t{{.Status}}\t{{.Ports}}'
sudo docker logs --tail 50 homeassistant
sudo docker logs --tail 50 jeeves-web
```

### Start/reconcile the existing Compose projects

```bash
sudo docker compose -p homeassistant \
  -f ~/jeeves-docker/homeassistant/compose.yaml up -d

sudo docker compose -p jeeves-web \
  -f ~/jeeves-docker/web/compose.yaml up -d
```

Using `-p` preserves the project names established before the folder migration.

### Validate Compose configuration before making deployment changes

```bash
sudo docker compose -p homeassistant \
  -f ~/jeeves-docker/homeassistant/compose.yaml config -q
sudo docker compose -p jeeves-web \
  -f ~/jeeves-docker/web/compose.yaml config -q
```

### Inspect Docker bind mounts

```bash
for container in homeassistant jeeves-web; do
  echo "===== $container ====="
  sudo docker inspect "$container" \
    --format '{{range .Mounts}}{{println .Source " -> " .Destination}}{{end}}'
done
```

Important mappings:

| Container | Host path | Container path |
| --- | --- | --- |
| Home Assistant | `~/jeeves-data/homeassistant/config` | `/config` |
| Home Assistant | `/run/dbus` | `/run/dbus` (read-only) |
| Home Assistant | `/etc/localtime` | `/etc/localtime` (read-only) |
| Jeeves Web / Nginx | `~/jeeves/web/dist` | `/usr/share/nginx/html` (read-only) |
| Jeeves Web / Nginx | `~/jeeves-docker/web/nginx.conf` | Nginx default site configuration |

Home Assistant uses host networking; the Nginx web container publishes port 80. Both were configured to use `restart: unless-stopped`. If Home Assistant updates are needed, back up its config first and update the Docker image separately from OS `apt upgrade`. A Vue production build never updates the Home Assistant container.

## C# energy collector

The collector is a **.NET 10 one-shot console application**, **not** a continuously running service and **not** a Node.js program. It queries Home Assistant's REST sensor states when invoked and records at most one actual energy sample in SQLite. The Linux timer is responsible for running it hourly.

### Build and test (works without Xcel authorization)

```bash
cd ~/jeeves/backend/energy-collector

dotnet restore
dotnet build
dotnet run -- --check-db
```

The `--check-db` command is read-only and should confirm that `energy_samples` exists. Current project setup was tested with zero stored energy samples.

### Configure and test Home Assistant API access

Create a Home Assistant **long-lived access token** from the user's profile → Security. Store it **only** in the private file `~/jeeves-data/energy/collector.env`, not in this repository.

```bash
cd ~/jeeves/backend/energy-collector
test -f ~/jeeves-data/energy/collector.env || cp collector.env.example ~/jeeves-data/energy/collector.env
chmod 600 ~/jeeves-data/energy/collector.env
code ~/jeeves-data/energy/collector.env
```

The example file documents these environment variables:

| Variable | Purpose |
| --- | --- |
| `JEEVES_HOME_ASSISTANT_URL` | Typically `http://127.0.0.1:8123/` |
| `JEEVES_HOME_ASSISTANT_TOKEN` | Private Home Assistant long-lived access token |
| `JEEVES_ENERGY_DATABASE_PATH` | Full path to the SSD SQLite database |
| `JEEVES_ENERGY_METER_ID` | Logical identifier, currently `xcel_main` |
| `JEEVES_ENERGY_IMPORT_ENTITY_ID` | **Required for collecting**: cumulative imported energy sensor |
| `JEEVES_ENERGY_POWER_ENTITY_ID` | Optional instantaneous power sensor |
| `JEEVES_ENERGY_EXPORT_ENTITY_ID` | Optional cumulative exported energy sensor |

**If `collector.env` already exists, edit it; don't overwrite it with the example.** Save it using VS Code (`Ctrl+S`) and keep its permissions restricted (`chmod 600`). Never publish or screenshot a token.

Test connectivity from a Pi terminal:

```bash
cd ~/jeeves/backend/energy-collector
set -a
source ~/jeeves-data/energy/collector.env
set +a
dotnet run -- --test-connection
unset JEEVES_HOME_ASSISTANT_TOKEN
```

The test should report `Home Assistant API authentication OK.` The Xcel meter authorization is a separate issue.

### Enable real readings only after Xcel authorization

Xcel Launchpad enrollment is confirmed and the existing Jeeves LFDI was registered, **but the meter was still rejecting the certificate at the last check**. Do not generate a new certificate or use simulated readings as if they were actual consumption.

When authorized, find the real entity IDs in **Home Assistant → Developer tools → States** and set the three `JEEVES_ENERGY_*_ENTITY_ID` variables as appropriate. A **cumulative import kWh/Wh counter** is required; an instantaneous watts reading alone cannot reliably measure hourly consumption. The collector converts supported units to watts and kilowatt-hours and skips unavailable cumulative values.

Then test one actual collection and inspect the database:

```bash
cd ~/jeeves/backend/energy-collector
set -a
source ~/jeeves-data/energy/collector.env
set +a
dotnet run -- --once
unset JEEVES_HOME_ASSISTANT_TOKEN

sqlite3 ~/jeeves-data/energy/jeeves_energy.db \
  'SELECT sampled_at_utc, power_watts, total_import_kilowatt_hours FROM energy_samples ORDER BY sampled_at_utc DESC LIMIT 10;'
```

### Publish and schedule hourly collection

```bash
cd ~/jeeves/backend/energy-collector
dotnet publish -c Release -o publish
```

Jeeves already has the collector's **system-wide** service and timer files installed at:

```text
/etc/systemd/system/jeeves-energy-collector.service
/etc/systemd/system/jeeves-energy-collector.timer
```

The service runs as Linux user `drizzzle` and uses `~/jeeves-data/energy/collector.env`. The timer specifies `OnCalendar=hourly`, `Persistent=true`, and is **currently disabled**. Only enable it after real readings have been verified:

```bash
# Inspect existing configuration/status
sudo systemctl cat jeeves-energy-collector.service
systemctl is-enabled jeeves-energy-collector.timer
systemctl is-active jeeves-energy-collector.timer

# Enable ONLY when the Xcel sensor works:
sudo systemctl enable --now jeeves-energy-collector.timer

# Inspect runs and logs:
systemctl list-timers --all | grep jeeves
sudo journalctl -u jeeves-energy-collector.service -n 50 --no-pager

# Stop scheduling if required:
sudo systemctl disable --now jeeves-energy-collector.timer
```

If editing the `.service` / `.timer` source files, reinstall them with `sudo install -m 644 ... /etc/systemd/system/` and run `sudo systemctl daemon-reload`; do not assume merely editing the Git repository updates already installed unit files.

## SQLite database

**File:** `/home/drizzzle/jeeves-data/energy/jeeves_energy.db` (on the SSD)

**Main table:** `energy_samples`

| Column | Meaning |
| --- | --- |
| `id` | Unique row identifier |
| `sampled_at_utc` | Timestamp captured in UTC |
| `meter_id` | Logical meter identifier |
| `power_watts` | Instantaneous power at sampling time |
| `total_import_kilowatt_hours` | Cumulative imported electricity |
| `total_export_kilowatt_hours` | Cumulative exported electricity, if available |
| `source` | Data source (for example, Home Assistant) |

An index on `(meter_id, sampled_at_utc)` and a unique constraint support historical queries. Hourly usage is computed from the **difference between successive cumulative imported-energy readings** (accounting for potential resets, gaps, and outliers). One sample per hour gives roughly 8,760 records per year per meter.

The `DB Browser for SQLite` GUI is installed on Jeeves; launch it via the desktop icon or:

```bash
sqlitebrowser
```

Useful read-only SQL commands:

```bash
sqlite3 ~/jeeves-data/energy/jeeves_energy.db '.schema energy_samples'
sqlite3 ~/jeeves-data/energy/jeeves_energy.db 'PRAGMA integrity_check;'
sqlite3 ~/jeeves-data/energy/jeeves_energy.db 'SELECT COUNT(*) FROM energy_samples;'
sqlite3 ~/jeeves-data/energy/jeeves_energy.db \
  'SELECT sampled_at_utc, meter_id, power_watts, total_import_kilowatt_hours FROM energy_samples ORDER BY sampled_at_utc DESC LIMIT 25;'
```

## Google Calendar

The Home page displays an upcoming agenda of **today and the next six calendar days** using real Google Calendar events obtained via the Home Assistant integration. The calendar is not retrieved directly from Google by an unauthenticated browser script; it uses the existing Home Assistant connection. Time/date display should be appropriate for **America/Denver**, including all-day and recurring events.

If calendar data is missing, check the **Google Calendar integration and calendar entities in Home Assistant**, then check Jeeves's authenticated Home Assistant connection and the browser console. The calendar was recently confirmed working in **local Vite development**. Deploy it to Nginx with the standard production build command above.

## Git and GitHub workflow

Use VS Code **File → Save All**, then **Source Control → Commit → Sync Changes**. The existing remote is [chrisdrzal/jeeves](https://github.com/chrisdrzal/jeeves), branch `main`. Publishing to GitHub **does not** rebuild the live Vue site on the Raspberry Pi.

Equivalent terminal commands:

```bash
cd ~/jeeves
git status --short
git diff --check
git add README.md .github/copilot-instructions.md
git commit -m "Document Jeeves architecture and development workflow"
git push origin main
```

The real project `.gitignore` should exclude generated output, secrets, local databases, C# `bin/`, `obj/`, `publish/`, Vue `node_modules/`, and `dist/`. Review `git status` before every commit. Do not stage private `collector.env` or Home Assistant configuration.

Repository-wide Copilot instructions live in **`.github/copilot-instructions.md`**. They explain why `npm run dev` **must run inside Docker** on Jeeves, plus the current directory structure and C# workflow.

## Backups and security

- Home Assistant configuration and the SQLite database are **not** in the GitHub repository. Back them up separately, ideally to another device/NAS in addition to the SSD.
- Back up SQLite safely while the database is open using SQLite's backup mechanism:

  ```bash
  mkdir -p ~/jeeves-backups
  sqlite3 ~/jeeves-data/energy/jeeves_energy.db \
    ".backup '$HOME/jeeves-backups/jeeves_energy_backup.db'"
  ```

- Keep long-lived access tokens in `collector.env` with permissions `600`; revoke and replace any token exposed in logs, screenshots, or messages.
- No private keys, LFDI identifiers, Wi-Fi passwords, Google OAuth credentials, or API tokens belong in public documentation or Git.
- Before upgrades, changes to bind mounts, or folder migrations, inspect Compose files, confirm the correct SSD mount, back up persistent data, and validate Docker configuration.
- A temporary USB mass-storage boot timeout was seen following an OS upgrade and resolved after fully powering off and reconnecting the SSD. If it recurs, investigate SSD power, USB cable/enclosure, and boot diagnostics rather than reinstalling the OS.

## Troubleshooting

| Symptom | Check |
| --- | --- |
| `npm: command not found` | Expected on Pi host. Use the `node:24-alpine` Docker command above. |
| `dotnet: command not found` | Verify `~/.dotnet/dotnet --version`, then load the `~/.bashrc` PATH exports. |
| `localhost:5173` not responding | Start the development Docker command, check port 5173 isn't already in use, keep the terminal running. |
| Production site shows old UI | Save files, rebuild `~/jeeves/web`, then Chromium Ctrl+Shift+R. |
| Jeeves page says Home Assistant disconnected | Verify HA at port 8123; reconnect from the current browser origin. `localhost` and `jeeves.local` may have distinct stored credentials. |
| Home Assistant seems to have lost devices | Inspect Docker `/config` mount; it must point to `~/jeeves-data/homeassistant/config`. Do not reset or onboard as a fresh installation. |
| Collector cannot find SQLite | Confirm file path and permissions in `~/jeeves-data/energy/collector.env`. |
| Collector has no energy records | Expected until the Xcel certificate is accepted, the cumulative import entity ID is known, and the hourly timer is enabled. |
| Docker fails after moving folders | Validate both Compose files and inspect live mounts; keep the existing Compose project names. |

## Roadmap

- Complete Xcel smart meter IEEE 2030.5 client-certificate authorization; verify real Home Assistant power/energy sensors.
- Configure and enable the hourly C# collector, retaining independent energy history on the SSD.
- Build an ASP.NET Core API for database-backed historical energy charts in Vue.
- Add charts for watts, daily/monthly kilowatt-hours, estimated costs, and comparisons over time.
- Polish the Home page for a dedicated touchscreen, including weather, lights, environmental data, and calendar.
- Explore additional integrations (such as cameras, system health, and other devices) without replacing the working foundation.

---

**Jeeves is a personal, local-first project.** The Git repository contains application source, not a complete export of the installed Home Assistant system or household data. Keep this README updated as integrations, deployment settings, and functionality change.
