# JitDexServer

.NET 10 Blazor Web App using Interactive Server rendering. The original JitDex field-journal pages, styles, illustrations, camera/upload controls, collection, details, account previews and accessibility preferences now run from this project.

## Run

Install the .NET 10 SDK, then run from this directory:

```powershell
dotnet restore JitDexServer.csproj
dotnet run --project JitDexServer.csproj
```

Open the localhost URL printed by the app. For HTTPS, trust the development certificate with `dotnet dev-certs https --trust` and use `dotnet run --project JitDexServer.csproj --launch-profile https`.

## Hosting and configuration

Deploy the ASP.NET Core application, rather than just its wwwroot folder:

```powershell
dotnet publish JitDexServer.csproj -c Release
```

The host needs .NET 10 and support for Blazor Server's live connection (enable WebSockets). Azure App Service is one option. Use HTTPS for camera access on phones and other remote devices. A phone cannot use your PC's localhost address or automatically trust its development certificate.

The server project keeps the original project's UserSecretsId so existing local configuration can be used without copying values. .NET loads User Secrets in Development; deployed applications need their configuration supplied separately through the host's settings or a secret manager. Keys and database connection strings belong on the server. No database, authentication or AI integration is implemented in this prototype.

## Routes

| Screen | Route |
| --- | --- |
| Landing | / |
| Signup / login previews | /signup, /login |
| Collection / Jit details | /jits, /jits/{id} |
| Camera / upload | /camera |
| Leaderboard preview | /leaderboard |
| Account / preferences / statistics | /account, /account/settings, /account/stats |

Collection, Capture and Account share the original responsive navigation. Examples are local SVG illustrations and fixed descriptions, not AI results. Login/signup validate demonstration input but do not authenticate or save accounts. Use made-up details: interactive form values are processed by the server.

## Photos and session state

Camera access uses browser JavaScript with video only (no microphone), rear-camera preference and device selection when available. JPEG, PNG and WebP uploads up to 15 MB are validated in the browser. HEIC is unsupported. Image bytes stay in browser object URLs; only preview metadata passes through .NET interop.

Keep photo adds a sighting to a scoped JournalState for the current Blazor circuit. Photos and preferences survive interactive navigation and a successful temporary reconnect, but are not persistent: a refresh, new tab, server restart or expired circuit starts a new session. Download photos to keep permanent copies. Sightings and preferences are isolated between user circuits.

Camera tracks and unkept previews are released on navigation; browser-side cleanup also handles camera removal when server-side JS interop is unavailable. The reconnect dialog handles connection interruptions. Hardware camera access and physical mobile behavior still require manual testing.

## Checks

```powershell
dotnet build JitDexServer.csproj
node --test tests/photoCapture.test.mjs
```

Manually verify camera permission allow/deny, capture/retake, upload validation, Keep photo -> collection -> detail -> download, leaving the camera while permission is pending, connection loss/reconnect, example descriptions and Listen, form validation, settings and statistics. Check keyboard navigation and phone/desktop layouts.
