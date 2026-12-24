# Project knowledge (the BMAD `project_knowledge` entry point)

BMAD skills scan the project context from this folder. The real information is already
in the repo; this place only points to it. Content isn't copied here.

| Topic | File |
| --- | --- |
| Product definition, technology choices, architecture decisions (1-12), open items | [`../README.md`](../README.md) |
| Database schema: layers, mechanisms, ready-made queries | [`../db/README.md`](../db/README.md) |
| Working rules, commands, naming and simplicity preferences | [`../CLAUDE.md`](../CLAUDE.md) |
| The single source of the schema | the EF model: [`AppDbContextSchema.cs`](../BackEnd/App.Persistence/AppDbContextSchema.cs) and [`AppDbContext.cs`](../BackEnd/App.Persistence/AppDbContext.cs); each database's migrations in `BackEnd/App.Persistence/Engines/<Name>/Migrations` |
| Sample data: an organization; a leave process | [`../db/sample-organization.sql`](../db/sample-organization.sql); [`../db/sample-leave-request.sql`](../db/sample-leave-request.sql) + [`../BackEnd/App.Processes/LeaveRequest/`](../BackEnd/App.Processes/LeaveRequest/) |
| Backend (.NET Core API) | `../BackEnd/` — `CleanWebAPI.sln`, layers: App.Domain / App.Application / App.Persistence / WebApp.API |
| How a customer's developer (and their AI tools) builds a process: designers + process code | [`processes/README.md`](processes/README.md) |

Frontend decision: no React; HTML + CSS + TypeScript (ES modules) + Web
Components. The flow designer is hand-written SVG (`<bpm-flow>`), no library.
Design system source:
[`DESIGN.md`](../_bmad-output/planning-artifacts/ux-designs/ux-BPM-2026-10-29-redesign/DESIGN.md); its values are the CSS
variables in [`tokens.css`](../FrontEnd/css/tokens.css).
