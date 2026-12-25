<!-- The repository's front page. GitHub shows this file before the root README.md, which stays the developers' notes.
     Its words follow the website (Website/index.html) and its prices the sales plan
     (_bmad-output/planning-artifacts/sales-and-launch-plan.html, section 15): change them there first, then here.
     No other companies' product names (decision of 2026-11-03), except what an installation needs.
     The pictures in readme/ are made by readme/make.py. -->

<p align="center">
  <a href="https://arvord.com"><img src="readme/banner.svg" width="100%" alt="Arvord: your approvals, tickets and teamwork, on servers you own."></a>
</p>

<h3 align="center">One platform for the work your company runs on</h3>

<p align="center">
  Arvord brings processes, work tracking, chat and meetings into one place.<br>
  Your developers shape it, your data stays inside, and the AI assistant only sees what you can see.
</p>

<p align="center">
  ✓&nbsp;Free&nbsp;for&nbsp;small&nbsp;companies &nbsp;&nbsp; ✓&nbsp;Runs&nbsp;on&nbsp;your&nbsp;servers &nbsp;&nbsp; ✓&nbsp;Source&nbsp;code&nbsp;included
</p>

<p align="center">
  <a href="#install"><img src="readme/download.svg" height="44" alt="Download free"></a>
</p>

<p align="center">
  <a href="#see-it-at-work">See how it works</a>
  &nbsp;·&nbsp; <a href="#install">Install</a>
  &nbsp;·&nbsp; <a href="#pricing">Pricing</a>
  &nbsp;·&nbsp; <a href="https://arvord.com">arvord.com</a>
</p>

## See it at work

<picture>
  <source media="(prefers-reduced-motion: reduce)" srcset="readme/tour-still.png">
  <img src="readme/tour.gif" width="100%" alt="An animated tour: a purchase request is approved in its process flow, its ticket moves to Done on the sprint board, the team talks about it in a channel and in a video meeting, and the last approval is given from a phone.">
</picture>

**One request, every kind of work.** Follow a purchase request from its approval to the team's board, its channel, a
meeting and a phone, without leaving Arvord.

## Six kinds of work. One platform.

Approvals, requests, views, orders, relations and discussions: the six letters of Arvord, built as one product rather
than six tools bolted together.

<table>
<tr><td><b>A · Approvals</b><br>Processes and forms</td><td>Draw a process in the flow designer, give each step its own form, and publish a new version while the running ones finish on the old.<br><sub>Flow designer · Step forms · Versions · Delegation</sub></td></tr>
<tr><td><b>R · Requests</b><br>Projects and tickets</td><td>Boards, backlogs and sprints. Every project keeps its own ticket workflow, and any ticket can start an approval.<br><sub>Boards · Sprints · Custom fields · Time tracking</sub></td></tr>
<tr><td><b>V · Views</b><br>Your work at a glance</td><td>Home shows what is waiting for you. The process monitor shows what is stuck and why, and reports read straight from your data.<br><sub>My work · Process monitor · Reports · Search</sub></td></tr>
<tr><td><b>O · Orders</b><br>Stock and trade</td><td>Quotes, purchases, sales, stock counts and production come as ready-made processes that your developers can change.<br><sub>Quotes · Stock · Production · Lots and serials</sub></td></tr>
<tr><td><b>R · Relations</b><br>Customers and suppliers</td><td>Each company on its own page, with its quotes and orders beside it, so sales and purchasing look at the same record.<br><sub>Companies · Quotes · Order history</sub></td></tr>
<tr><td><b>D · Discussions</b><br>Chat and meetings</td><td>Channels, direct messages and threads, with video meetings in the browser and on the phone. Mentions reach people wherever they are.<br><sub>Channels · Threads · Meetings · Mentions</sub></td></tr>
</table>

What all six share: one sign-in, one organization chart, one search and one audit log, with the same rules for who may
see what, so work moves between them without copying anything.

## How it works

<img src="readme/how-it-works.svg" width="100%" alt="People use Arvord on the web and in the company's own phone app, and the company's own tools call the same API. On the company's servers: the Arvord API, the developers' process code in C#, the database (SQL Server or PostgreSQL), the AI assistant's model and the meetings server. Phone notifications go through Apple and Google with no text in them.">

- **Your records never leave your servers.** Processes, messages, meetings and the assistant stay inside. Even phone
  notifications carry no text: the words come from your own server. Once a month the server tells us that it runs -
  its address, the company name if you have set one, its version and database, how many people have an account and how many
  of them a password, and nothing else - and hears whether a new version is out.
- **Built to be changed.** Change anything: your developers get the whole source, write the rules in C#, and every
  screen runs on an API your own tools can call with the same permissions. Updates change the product's own code and
  never overwrite the processes your developers write.
- **AI on your terms.** The assistant runs on your own server, reads with your permissions, and your records never train
  a model. Counts, dates and totals come from Arvord itself; the model only puts them into words.
- **Records that stay.** Every action is written once, every change has a name and a time, and your company decides how
  long they stay. Two-step sign-in with an authenticator app.
- **Your company's own app.** Build the iPhone and Android app under your own name, from the same source, and approve a
  step right from the notification.

A rule on a process step is a few lines of C#:

```csharp
// Runs when someone presses Approve on the Purchase step
[Action("…")]
public ActionResult OnApprove(ActionRequest<PurchaseFormData> request)
{
    if (request.Form.Total > 50_000 && request.Form.Budget is null)
        return ActionResult.Reject("Pick a budget line first.");
    return ActionResult.Continue();
}
```

## Install

**You need** the .NET 10 SDK, Node.js (only for the TypeScript compiler) and one database: SQL Server (Express is
enough) or PostgreSQL 18 or later.

**Get the code** with `git clone https://github.com/utkuberberoglu/arvord.git` (or Code → Download ZIP at the top of this
page). For a new version pull it again, then repeat steps 2 to 4: the API brings the database up to date itself.
The version is in [`release/version.txt`](../release/version.txt), what changed in [`release/notes`](../release/notes).

```powershell
# 1. Settings, in BackEnd\WebApp.API\appsettings.json:
#    Database:Engine (SqlServer or PostgreSql) and ConnectionStrings:Database.
#    With SQL Server Express on this computer there is nothing to change. The database may be empty, or not there
#    at all: the API makes it and keeps it up to date.

# 2. Build the web pages
cd FrontEnd; npm install; npm run build; cd ..

# 3. The meetings' media server (a pinned version, checked before it is used)
powershell -ExecutionPolicy Bypass -File release\download-livekit.ps1

# 4. Start: the API makes the database, then serves the web pages at https://localhost:7288/
dotnet run --project BackEnd\WebApp.API --launch-profile https
```

Then open the site: it asks for the first administrator - your name, e-mail and password - and signs you in. Whoever opens
it first becomes the administrator, so do it right away. Draw your first process in an afternoon. Addresses, meeting ports,
sample data and upgrades: [the developers' notes](../README.md#quick-start).

**The phone app** comes with it, as source: your company builds it under its own name with your server's address and
publishes it privately for its people. Write the address in `Mobile/assets/settings.json` (`serverUrl`), the name, colours
and icons in `Mobile/company/` (the setup package brings it; from the source, copy `Mobile/company.example/`), then run `release\build-mobile.ps1` (Android: an APK to install and an App Bundle for
Google Play) or `release/build-mobile.sh` on a Mac (iPhone). Every step: [the phone app's notes](../Mobile/README.md).

**Working with Claude Code or another AI tool:** the `CLAUDE.md` files describe the product for it - the root one first,
then `BackEnd/`, `FrontEnd/` and `Mobile/`; for your own processes `BackEnd/App.Processes/AGENTS.md` and
[the process guide](../docs/processes/README.md).

## Pricing

**One price for the whole company. Never per user.** Small companies use Arvord free: under 50 people and under $5M a
year in revenue. Bigger ones pay one yearly price whatever their size, $2,400 a year with the first 4 months free, and
everyone in the company can use it. Nothing locked. Support ($100 a month), and an Arvord developer for your team (part
time $1,950, full time $3,900 a month), only if you want them. The price is for the software: Arvord runs on servers
your company owns or rents, so the servers, their running costs and the backups are yours.
[See the prices](https://arvord.com/#pricing)

## License

**Use it, change it, keep it inside.**

- **Use:** install it on your own servers for everyone in your company. No per-user fees, no locked features.
- **Change:** your developers get every line, so they can adapt screens, processes and reports to the way you work.
- **Keep it inside:** Arvord is for your own company. Selling it, or running it for other companies, is not allowed.

The license text is [LICENSE](../LICENSE).

<p align="center"><sub>
  © 2026 arvord.com · Free for small companies. Not for resale. · <a href="mailto:utkuberberoglu91@gmail.com">utkuberberoglu91@gmail.com</a><br>
  Photos on Unsplash: ThisisEngineering, Tim van der Kuip, Paolo Resteghini, Vitaly Gariev, Paymo, Adrian Sulyok.
</sub></p>
