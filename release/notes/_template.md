# Arvord <version> — release note

Package: `Arvord-update.zip` · SDK: `App.Sdk <x.y>`

## What's new

- …

## Applying it

1. Stop the API and back up the database.
2. Extract the package to a folder and run, from inside it:
   `powershell -ExecutionPolicy Bypass -File update.ps1 -Target <installation folder>`
   If you have changed any of the product files by hand, the script lists them and stops; after taking your changes, run it again
   with `-Force` (a copy of the changed files stays under `release/backup/`).
3. Build and start the API: it applies the new migrations to its database itself (`Database:Engine`). Your own processes
   (`BackEnd/App.Processes`) and `appsettings.json` didn't change.

If you pull with Git: add the product repo as a remote only to pull from, merge the `v<version>` tag,
then step 3.

## Migrations

| File | What it does | Customer data impact |
|---|---|---|
| `<Migration>` (`Engines/<Name>/Migrations`) | … | None / … (the behaviour is preserved) |

## For process code (SDK)

- New SDK members: …
- Aging (`[Obsolete]`) members: … (they keep working)
