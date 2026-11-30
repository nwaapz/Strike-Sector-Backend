# Start World API on localhost

From the repo root (`d:\Projects\strike-sector2`), paste this in a terminal:

```
dotnet run --project Back-End/src/World.Api/World.Api.csproj --launch-profile http
```

That binds **http://localhost:5156** (Unity Global Map and `/hubs/map` use this URL).

Admin UI: http://localhost:5156/admin/login

Postgres must already be running with the `World` connection string in `Back-End/src/World.Api/appsettings.json`.

## Upgrade to settlements

Stop the API and worker and back up the World database before applying migration
`20261130140000_Settlements`. From the repository root, with the EF Core CLI installed:

```powershell
dotnet ef database update --project Back-End/src/World.Infrastructure --startup-project Back-End/src/World.Api
```

The migration keeps existing wallet balances and gives each existing player a settlement
at their current HQ. It uses the old production settings as the starting rates for those
settlements. Legacy resource hex rows are retained for rollback and no longer used.
Restoring a database backup is the preferred rollback after players have earned resources
under the new economy. The down migration removes settlement state and can only narrow
wallet balances back to integers if all amounts still fit.

Open **Admin → Settlements** to set the desired settlement count and supply real place names
and coordinates, including villages. New worlds need this setup before accepting players.
The **Server Config** resource rates provide defaults for new settlements. Edit individual
bot settlement rates before players claim them.

Save the active map again to capture its current settlement, player and economy state.
Legacy layout-only maps cannot replace a world that already has settlements.
