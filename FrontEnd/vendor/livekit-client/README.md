# livekit-client (the meeting page's library)

The product's only external library at runtime (an exception to README decision 7, user decision 2026-10-15). Only the meeting
page (`meeting.html`, with an import map) and only `ts/components/meeting-room.ts` load it; no other page or file
sees this library.

| | |
|---|---|
| Package | `livekit-client` 2.22.3 (npm), license Apache-2.0 (`LICENSE`) |
| File | `dist/livekit-client.esm.mjs`, unchanged; only its extension was made `.js` (the server doesn't recognise `.mjs` as JavaScript) |
| SHA-256 of the original file | `23e6b0966c20ccaba8d39343035fcc49e64aa46c93e772ca0a3f1b5a6d30b573` |
| Packages embedded in it | `THIRD-PARTY-NOTICES.txt` (all freely licensed: Apache-2.0, MIT, BSD-3-Clause, 0BSD). `@bufbuild/protobuf` carries no license file in the package; its source is `github.com/bufbuild/protobuf-es` |
| Types | the `package.json` dev dependency `livekit-client` (the same version, pinned exactly) |
| Source | `github.com/livekit/client-sdk-js`; for the "the code is ours" requirement its fork `github.com/utkuberberoglu/client-sdk-js` (tag `v2.22.3`, the same commit as the original) |

**Changing the version:** first the fork is synced on GitHub with "Sync fork" (so that the new version's tag is in the fork too), then the version in `package.json` changes (`npm install --save-dev --save-exact livekit-client@x`), `dist/livekit-client.esm.mjs`
is copied here as `livekit-client.js`, `LICENSE` and `THIRD-PARTY-NOTICES.txt` are refreshed, and this table is updated. The server
side (LiveKit) is pinned separately: `release/download-livekit.ps1`.
