# Demo (ASP.NET Core MVC)

This is a small ASP.NET Core MVC project (targeting .NET 9.0) containing job board, accounts, employer and admin areas.

## What this repo contains
- ASP.NET Core MVC app (Razor views) with controllers in `Controllers/` and views in `Views/`.
- EF Core migrations in `Migrations/` (use `dotnet ef database update` to apply).
- Local sample data files in `Data/` and an attachable `DB.mdf`/`DB_log.ldf` in the repo root.
- Client assets under `wwwroot/`.

## Prerequisites
- .NET 9 SDK installed: https://dotnet.microsoft.com
- (Optional) SQL Server Express / LocalDB if you prefer using `DB.mdf` rather than an external DB
- (Optional) Git and GitHub CLI (`gh`) if you plan to push the repo

## Quick run (Windows / PowerShell)
Open PowerShell in the project root (`C:\Users\ooich\Downloads\Demo`) and run:

```powershell
# restore and build
dotnet restore
dotnet build

# set development environment (optional)
$env:ASPNETCORE_ENVIRONMENT = 'Development'

# apply EF Core migrations if required (requires dotnet-ef)
# dotnet tool install --global dotnet-ef
# dotnet ef database update

# run the app
dotnet run
```

After `dotnet run`, open the URL printed to the console (typically `https://localhost:5001` or `http://localhost:5000`).

## Database notes
- The project includes `DB.mdf` and `DB_log.ldf` — you can attach these to a local SQL Server/LocalDB instance or configure your own connection string in `appsettings.json` / `appsettings.Development.json`.
- If using EF migrations instead of the MDF file, run `dotnet ef database update` after ensuring your connection string is correct.

## Git & GitHub (recap)
1. Initialize and commit locally:
```powershell
git init
git add .
git commit -m "Initial commit"
```
2. Create repo and push (using GitHub CLI):
```powershell
gh repo create Demo --public --source=. --remote=origin --push
```
Or create a repo at https://github.com/new and then:
```powershell
git branch -M main
git remote add origin https://github.com/<your-username>/<repo>.git
git push -u origin main
```

## Notes
- A `.gitignore` file was added to exclude build, IDE, and sensitive files (see `.gitignore`).
- Ensure you do not commit secrets like dev connection strings or certificates.

If you'd like, I can now: initialize git locally and make the initial commit for you, or create the GitHub repo and push — tell me which and whether to use `gh` (GitHub CLI) or provide the remote URL for pushing.