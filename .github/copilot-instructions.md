# GitHub Copilot instructions — Jeeves

## Project context

- Jeeves is a self-hosted home automation dashboard running on a **Raspberry Pi 5**, Raspberry Pi OS Desktop **ARM64 (`aarch64`)**, booting from a USB SSD.
- The Git repository root on Jeeves is **`/home/drizzzle/jeeves`**. Open this folder (not `web/` alone) as the VS Code workspace so repository-level instructions apply.
- The frontend is **Vue 3 + TypeScript + Vite**, with **Pinia** and **Tailwind CSS**. Preserve the current component structure and existing styles.
- **Home Assistant Container** runs in Docker and exposes its API/WebSocket on port **8123**. Existing frontend authentication and live sensor subscriptions use `home-assistant-js-websocket`. Reuse these services/stores; do not build a competing auth mechanism.
- The Home page displays upcoming Google Calendar appointments through Home Assistant. Preserve the seven-calendar-day window **including today**, proper local dates, all-day events, and the existing calendar integration.
- Backend services are written in **C# / .NET 10**. The energy collector is a one-shot console application that reads Home Assistant sensor states and writes to SQLite on the SSD. A separate backend API is only a future plan.

## Canonical directory layout

```text
/home/drizzzle/
├── jeeves/                           # Git repository
│   ├── .github/copilot-instructions.md
│   ├── web/                          # Vue / TypeScript / Vite
│   └── backend/energy-collector/     # C# / .NET 10
├── jeeves-docker/                    # Live Docker config (OUTSIDE Git)
│   ├── homeassistant/compose.yaml
│   └── web/{compose.yaml,nginx.conf}
└── jeeves-data/                      # Persistent data (OUTSIDE Git)
    ├── homeassistant/config/
    └── energy/{jeeves_energy.db,collector.env}
```

Never use obsolete paths such as `/home/drizzzle/jeeves-web/jeeves` or `/home/drizzzle/jeeves-services`.

## Critical: Node.js and npm are NOT installed on the Raspberry Pi host

**Never run `npm`, `npx`, or `node` directly in the Pi terminal.** Never suggest installing Node/npm on the host to fix a command. Run them **inside Docker**, using `node:24-alpine`. The following are the tested project workflows.

### Develop the Vue app locally (hot reload)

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

- Open `http://localhost:5173` on the Pi; keep the terminal open. Stop with Ctrl+C.
- Save modified source files before checking hot reload.
- Do not confuse the Vite dev server with the production Nginx site.

### Build/deploy the Vue app to the existing Nginx site

**ALWAYS remind the user to save all VS Code files (`File → Save All`) before building.**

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

- Nginx already bind-mounts **`/home/drizzzle/jeeves/web/dist`** read-only and serves `http://jeeves.local` / `http://localhost` on port 80.
- Successful builds update the production site automatically; a normal Vue rebuild **does not require restarting Docker**.
- Use Ctrl+Shift+R in Chromium to bypass cached files. Never hand-edit `dist/`.

## Home Assistant and Docker

- Home Assistant: `http://localhost:8123` (or `http://jeeves.local:8123`). Dashboard: `http://localhost` or `http://jeeves.local`.
- Docker Compose files are **outside** the Git repository. Do not invent Compose files in `web/`.
- Existing Docker Compose project names are `homeassistant` and `jeeves-web`; keep these names when running Compose after the directory migration.
- Home Assistant uses host networking and persistent config at `/home/drizzzle/jeeves-data/homeassistant/config`.
- The Nginx container serves the built Vue `dist/` and uses the config under `~/jeeves-docker/web/`.
- Do not reset Home Assistant, re-register Xcel, regenerate certificates, or modify working device integrations without explicit need.

## C# energy collector

- Source: `~/jeeves/backend/energy-collector/`; target framework **`net10.0`**; uses `Microsoft.Data.Sqlite`.
- .NET SDK is installed on the Pi at `~/.dotnet` and **runs directly on the host**, unlike Node.

```bash
cd ~/jeeves/backend/energy-collector
dotnet restore
dotnet build
dotnet run -- --check-db
# Requires the private environment file to be loaded first:
set -a; source ~/jeeves-data/energy/collector.env; set +a
dotnet run -- --test-connection
unset JEEVES_HOME_ASSISTANT_TOKEN
# Publish after source changes:
dotnet publish -c Release -o publish
```

- Private configuration is at `~/jeeves-data/energy/collector.env` (mode `600`), **not** in the repository. Never print, commit, quote, or expose its token.
- Real SQLite database: `~/jeeves-data/energy/jeeves_energy.db`; table `energy_samples`.
- Use descriptive SQL columns such as **`power_watts`**, **`total_import_kilowatt_hours`**, **`total_export_kilowatt_hours`**, and `sampled_at_utc`—no ambiguous abbreviations like `power_w`.
- The collector requires a real **cumulative import energy sensor**. Never write fabricated samples, interpret one watts reading as hourly energy, or insert `unknown` / `unavailable` readings.
- The hourly systemd units are installed at `/etc/systemd/system/jeeves-energy-collector.{service,timer}`. **The timer is deliberately disabled** pending Xcel certificate acceptance and real sensor entity IDs. Use `sudo systemctl`, not `systemctl --user`.
- Xcel Launchpad enrollment and the existing Jeeves LFDI registration have been completed, but the meter's client-certificate acceptance has not been confirmed. Avoid calling this integration operational until sensor data proves it.

## Coding and security conventions

- Inspect relevant existing files before editing; preserve unrelated lights, sensors, calendar functionality, navigation, and authentication.
- Prefer idiomatic Vue 3 Composition API, strongly typed TypeScript, Pinia, and existing project patterns. Use C#/.NET for new backend code and parameterized SQLite commands.
- The frontend must not have embedded Home Assistant long-lived tokens, Google OAuth secrets, private keys, or SQLite database access. Keep credentials on the appropriate protected backend/HA side.
- Time handling: display appointments in **America/Denver** and store energy sample timestamps in **UTC**.
- Maintain meaningful loading, empty, unavailable, and error states; never display fake data as real readings or appointments.
- Data and secrets outside Git; ignore `node_modules/`, `dist/`, `bin/`, `obj/`, `publish/`, `*.db`, `.env`, `collector.env`, certificates and private keys.
- Before proposing commands that might alter directories, Compose files, production deployment, or Home Assistant data, examine the actual files and back up as appropriate.
- Assume the user works at Jeeves with a directly attached desktop, monitor, mouse, keyboard, and VS Code. Prefer local terminal/UI instructions rather than SSH.
- When finished with code changes, report files modified, provide a way to test in Docker or .NET as appropriate, and distinguish **local development**, **production deployment**, and **Git commit/push**.

For broader setup, architecture, commands, and status, read the repository root `README.md`.
