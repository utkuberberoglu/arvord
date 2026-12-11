# Project knowledge (the BMAD `project_knowledge` entry point)

BMAD skills scan the project context from this folder. The real information is already
in the repo; this place only points to it. Content isn't copied here.

| Topic | File |
| --- | --- |
| Product definition, technology choices, architecture decisions (1-6), open items | [`../README.md`](../README.md) |
| Database schema: layers, mechanisms, ready-made queries | [`../db/README.md`](../db/README.md) |
| Working rules, commands, naming and simplicity preferences | [`../CLAUDE.md`](../CLAUDE.md) |
| The single source of the schema | the EF model: [`AppDbContextSchema.cs`](../BackEnd/App.Persistence/AppDbContextSchema.cs) and [`AppDbContext.cs`](../BackEnd/App.Persistence/AppDbContext.cs); each database's migrations in `BackEnd/App.Persistence/Engines/<Name>/Migrations` |
| Sample data (leave process) | [`../db/sample-organization.sql`](../db/sample-organization.sql) |
| Backend (.NET Core API) | `../BackEnd/` — `CleanWebAPI.sln`, layers: App.Domain / App.Application / App.Persistence / WebApp.API |
| How a customer's developer (and their AI tools) builds a process: designers + process code | [`processes/README.md`](processes/README.md) |

Frontend decision: no React; HTML + CSS + TypeScript (ES modules) + Web
Components. The library choice for the flow designer will be made with a spike.
Design system source: `(the owner's reference 15, not in the repository) DESIGN.md`
(not yet brought into the repo).
