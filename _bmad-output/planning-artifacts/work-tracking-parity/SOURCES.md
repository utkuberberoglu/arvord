# Work tracking parity — sources

The work tracker is brought to the features and behaviour of the market's issue trackers (user decision 2026-11-06; the plan
`tamam-eksikleri-tamamlamak-i-in-shimmying-sundae.md`). This file is the record of independent
development: what each phase was designed from.

## The rules

- Only public information: vendors' public documentation and help pages read without signing in, the Scrum Guide (CC BY-SA
  4.0), general Agile and Kanban literature, our own product and our own judgement.
- Never: a signed-in account of another product used for this work; inspecting another product's code, bundles, network
  traffic or undocumented APIs (with REA, browser tools or anything else); copying another product's texts, icons,
  illustrations, fonts, screenshots, CSS or measurements; another vendor's design-system components, icons or fonts.
- No other product's names in ours: the product says ticket, type, project, board, backlog, sprint; its query language,
  automation placeholders and commit commands have names of their own.
- Our own look: tokens in `FrontEnd/css/tokens.css`, our own icons (`dom.ts` → `lineDrawing`), Montserrat and Open Sans (OFL).
- A layout may follow a common pattern (columns of cards, a detail panel beside the work, a toolbar above it); the colours,
  icons, type, spacing, texts and brand are ours.

## Sources by phase

### Planning (2026-11-06)

- Atlassian Support, "What are team-managed and company-managed spaces?":
  https://support.atlassian.com/jira-software-cloud/docs/what-are-team-managed-and-company-managed-projects/
- Atlassian Support, automation triggers / actions / conditions (lists of what such rules can do):
  https://support.atlassian.com/cloud-automation/docs/jira-automation-triggers/ ,
  https://support.atlassian.com/cloud-automation/docs/jira-automation-actions/ ,
  https://support.atlassian.com/cloud-automation/docs/jira-automation-conditions/
- Atlassian, "What are plans?" (cross-team planning): https://support.atlassian.com/jira-software-cloud/docs/what-is-advanced-roadmaps/
- Atlassian Community, project/space template choice and the rename to "spaces" / "work items" (2025):
  https://community.atlassian.com/learning/lesson/jira-project-template-types
- Atlassian Customer Agreement (its restrictions on building competing products and reverse engineering) and trademark
  guidelines: https://www.atlassian.com/legal/atlassian-customer-agreement , https://www.atlassian.com/legal/trademark
- The Scrum Guide (2020, CC BY-SA 4.0); Kanban: Taiichi Ohno (Toyota Production System), David J. Anderson, "Kanban" (2010).

### The product examined (user decision 2026-11-06)

- The user decided that examining the reference product and using the same features and layout is fine, without copying it one to
  one and without any of its brand. Examined with REA, read only, on the user's own site: the board (its Group menu: assignee, epic,
  labels, priority, sub-task, team), the backlog, the list (its selection bar: edit fields, change status, delete), the ticket view
  and the summary. Applied: the bulk change's bar at the bottom of the list, the board's Group menu (assignee, epic, priority,
  parent), "Assign to me" under the assignee. Nothing of its texts, icons, fonts, colours or brand was taken.

### The last four (2026-11-06): saved filters, bulk change, swimlanes / quick filters / WIP limits, burndown and velocity

- Saved filters, bulk edits, swimlanes, quick filters and work-in-progress limits are general practice of task boards and of Kanban
  (WIP limits: the Kanban method's public literature); burndown and velocity charts: the Scrum literature (the Scrum Guide, CC BY-SA
  4.0, and common agile writing). The model (one filter rule over the list's own parameters, the board's filters as a project's
  filters without an owner, the charts replayed from our own history), the names and the texts are our own.

### P3a (2026-11-06): resolutions, versions, components, votes, web links, reactions

- That a tracker's tickets carry a resolution next to their status, fix and affected versions, components with a lead, votes, web
  links, a flag and the time remaining, and that a version is released (its unfinished work moved on): general knowledge of issue
  trackers and of release planning (e.g. Bugzilla's public documentation of resolutions; Semantic Versioning, semver.org). The
  model (the resolution following the Done category, the version's state its own and the rest derived), the names and the texts are
  our own.

### P2 (2026-11-06): rich text

- That a tracker's descriptions and comments carry headings, lists, check lists, tables, code blocks, coloured panels, links, mentions
  and pictures: general knowledge of rich-text editors and of Markdown (CommonMark is public). Our format is our own JSON document
  (`RichText`), designed for this product; no other product's document format, editor, icons or texts were looked at. The editor uses
  the browser's own `contenteditable`.

### P1b-P1c (2026-11-06): two project kinds, setups, detailed permissions

- That a tracker's projects come in two kinds (one set up by the project's own people, one using the company's shared setup) and
  that its permissions are many small rights rather than three: the public article "What are team-managed and company-managed
  spaces?" listed above, and general knowledge of access control. The model (a setup owned by the company or by one project; the
  kind derived from it; 21 permissions each following Work or Admin until a rule is written), the names and the texts are our own.

### P1a (2026-11-06): project templates, features (Scrum / Kanban), category, colour, archive, trash

- What the templates and the features are, in general: the Scrum Guide (sprints, backlog, estimation) and the Kanban method
  (continuous flow, no sprints); the public page "Choose a space in Jira" listed above (that templates and kinds are chosen
  separately). The template set, their texts, the rule "sprints are planned in the backlog" and the archive / trash behaviour
  are our own.

### P0 (2026-11-06): any file, word search, live screens, unique indexes on PostgreSQL

No outside source: attachments, search and live refresh follow the product's own chat and archive search; the unique index
rule follows SQL Server's own behaviour.
