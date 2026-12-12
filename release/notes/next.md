# Arvord <next> — release note

Package: `Arvord-update.zip` · SDK: `App.Sdk 1.18` (unchanged)

## What's new

- **The product's name on its screens is Arvord.** The menu, the sign-in, password and setup pages and every tab title
  said "BPM"; they say "Arvord" now. Where no company name is set, the authenticator app's entry for two-step sign-in
  (`Auth:IssuerName` empty) and the phone's test notification are named "Arvord" too, and the phone app names itself
  `Arvord-App` in the administrator's list of sign-ins. Nothing to do: an authenticator entry made before keeps its old
  name and its codes keep working (the key under them did not change), and signed-in people stay signed in.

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

None.

## For process code (SDK)

No change.
