# Jeeves Energy Collector (.NET 10 / C#)

A small, one-shot C# console app that reads Home Assistant sensor states and writes actual readings to the existing `energy_samples` SQLite table on Jeeves's SSD. There is no fake/sample data. It is deliberately separate from the Vue frontend and from Home Assistant's own database.

## Prerequisites

On Jeeves, check the OS architecture and any installed .NET SDK:

```bash
uname -m
dotnet --version
```

If `dotnet` is missing, on 64-bit Pi OS (`aarch64`) install .NET 10 SDK *for your login only* using Microsoft's script:

```bash
sudo apt install -y curl ca-certificates
curl -fsSL https://dot.net/v1/dotnet-install.sh -o /tmp/dotnet-install.sh
bash /tmp/dotnet-install.sh --channel 10.0 --install-dir "$HOME/.dotnet"
export DOTNET_ROOT="$HOME/.dotnet"
export PATH="$DOTNET_ROOT:$PATH"
"$HOME/.dotnet/dotnet" --version
```

To persist the PATH for new terminal sessions add these lines to `~/.bashrc` (only if not present):

```bash
export DOTNET_ROOT="$HOME/.dotnet"
export PATH="$DOTNET_ROOT:$PATH"
```

If the Pi reports `armv7l`, **stop**: use an appropriate ARM32 SDK or switch to 64-bit Pi OS; do not install the ARM64 SDK. If the installer complains about missing native libraries, consult Microsoft's prerequisites for the installed Debian version.

## 1. Extract the project into the existing Jeeves Git repository (monorepo)

Your Vue/Vite project is the repository root at `/home/drizzzle/jeeves-web/jeeves`.
The collector lives independently at `services/energy-collector` beneath it. Do **not** put it under Vue's `src/`.

```bash
cd /home/drizzzle/jeeves-web/jeeves
unzip ~/Downloads/Jeeves.EnergyCollector_repo_ready.zip -d .
cd services/energy-collector
code .
```

The collector's source belongs in Git. The SQLite database, API token and runtime configuration stay in `/home/drizzzle/jeeves-data/energy/` outside the repository. Git never tracks those secrets/data.


## 2. Build and verify the existing SSD database

```bash
dotnet restore
dotnet build
# Read-only check: does not create or alter the database
dotnet run -- --check-db
```

`--check-db` should report `Database OK ... 0 existing energy samples` until data starts flowing.

## 3. Make a private config file; test the Home Assistant API

In Home Assistant, open your user profile > Security > Long-lived access tokens, create a token for **Jeeves energy collector** and copy it once.

```bash
cp collector.env.example ~/jeeves-data/energy/collector.env
chmod 600 ~/jeeves-data/energy/collector.env
nano ~/jeeves-data/energy/collector.env
```

Replace `REPLACE_WITH_HOME_ASSISTANT_LONG_LIVED_ACCESS_TOKEN`. Don't share the token or add `collector.env` to Git.

**To test manually in your Pi terminal**:

```bash
set -a
source ~/jeeves-data/energy/collector.env
set +a
dotnet run -- --test-connection
# Clears the token from the current shell after the test
unset JEEVES_HOME_ASSISTANT_TOKEN
```

You can do this while the meter is unauthorized. This just verifies Home Assistant API access.

## 4. After Xcel authorizes the meter

Go to Home Assistant > Developer tools > States to find the actual energy sensor names. In `collector.env`, uncomment/set:

- `JEEVES_ENERGY_IMPORT_ENTITY_ID=` for cumulative imported **kWh** or Wh counter (required).
- `JEEVES_ENERGY_POWER_ENTITY_ID=` for instantaneous **W** or kW (optional).
- `JEEVES_ENERGY_EXPORT_ENTITY_ID=` for cumulative exported **kWh** or Wh (optional, if your meter provides it).

The app normalizes W/kW to `power_watts`, and Wh/kWh/MWh to the columns ending in `_kilowatt_hours`. If the cumulative import entity has state `unavailable` or `unknown`, the app **does not insert a record**. A nonexistent sensor or unsupported unit produces an error, not misleading history.

Test once using the manual environment commands above but `dotnet run -- --once`; then inspect the table in DB Browser for SQLite.

## 5. Install the hourly user timer after Xcel authorization

```bash
cd /home/drizzzle/jeeves-web/jeeves/services/energy-collector
dotnet publish -c Release -o publish
mkdir -p ~/.config/systemd/user
cp jeeves-energy-collector.service jeeves-energy-collector.timer ~/.config/systemd/user/
systemctl --user daemon-reload
systemctl --user enable --now jeeves-energy-collector.timer
systemctl --user list-timers
```

To have a user timer run when `drizzzle` is not logged in (including after boot), run `sudo loginctl enable-linger drizzzle` once.

Manually trigger a sample or inspect logs:

```bash
systemctl --user start jeeves-energy-collector.service
journalctl --user -u jeeves-energy-collector.service -n 40 --no-pager
```

Stop the schedule with `systemctl --user disable --now jeeves-energy-collector.timer`.

## Git and deploy notes

The existing Vue web app and its Nginx Docker deployment are unchanged. `npm` builds only the Vue frontend; build the C# collector separately with `dotnet`.

From the repository root:

```bash
git status
git add services/energy-collector
git commit -m "Add C# energy collector"
```

The `.gitignore` inside the collector excludes `bin/`, `obj/`, `publish/`, database files and any local `collector.env`. Do not commit credentials.

## Database

Uses **your existing SQLite schema** in `/home/drizzzle/jeeves-data/energy/jeeves_energy.db`; no migration, no table creation. Fields:

`sampled_at_utc`, `meter_id`, `power_watts`, `total_import_kilowatt_hours`, `total_export_kilowatt_hours`, `source`.

Hourly consumption for an interval = new cumulative imported kWh − previous cumulative imported kWh, as long as the meter counter hasn't reset. Use UTC timestamps to preserve correct intervals across daylight-saving transitions. A timer cannot reconstruct readings that were missed while the Pi was offline; it only records what is actually available. Back up the database regularly.
