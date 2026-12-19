# Zonar Hub

**The tournament builder for any competition with rules.**

Zonar Hub is a Builder Zone for tournaments. It gives organizers one place to set up a competition, sign up the people who play in it, build the draw and share it with everyone involved. No spreadsheets, group chats or hand-drawn brackets.

**Try it:** https://incoders-tools.github.io/zonar-hub/

Today we focus on racket sports and team sports such as **padel, tennis and football**. A tournament is just a set of rules, though, so the same tools work for a **poker night, a card game league, a chess open or an esports cup**. If you can describe the rules, Zonar Hub can build the tournament.

---

## Who it is for

- **Organizers and clubs** who run tournaments every week and want less admin work.
- **Venues and sports complexes** that manage several courts, fields or tables.
- **Players and teams** who want to sign up quickly and follow their tournament from their phone.

## What you can do

- **Create a tournament in minutes.** Choose the sport or game, the format (groups, knockout or both), the categories and the dates.
- **Define the rules.** Who can enter, how many players per team, how the groups are balanced and how seeds are placed.
- **Open registrations.** Share a public link. Players sign up on their own, confirm with a code sent by email and see who else is in.
- **Build the draw.** Zonar Hub groups the entries into zones and brackets following your rules. You can review and adjust everything before publishing.
- **Manage your venue.** Keep track of complexes, courts and other playing spaces.
- **Share it publicly.** Every tournament gets a public page with its details, registered players and draw.
- **Work as a team.** Several organizations, roles and permissions, so each club manages its own tournaments.
- **Use it in your language.** The app is built to support several languages and visual themes.

## How it works

1. **Set up** your organization, your venue and the sports or games you run.
2. **Create** a tournament and pick its rules.
3. **Publish** the registration link and let participants sign up.
4. **Generate** the draw, review it and share it.
5. **Play.** Everyone follows the tournament from its public page.

## Where we are heading

- Match scheduling that respects each player's availability.
- Online payments for registration fees.
- Notifications and confirmations through messaging apps such as WhatsApp.
- Rankings across tournaments and seasons.

---

## For the team

This repository holds the whole product: the web app and the server behind it.

| Folder | What lives there |
| --- | --- |
| [`web/`](web/README.md) | The web app that organizers and players use (Angular). |
| [`api/`](api/README.md) | The server that stores the data and applies the rules (.NET). |
| [`supabase/`](supabase/README-migration-delivery.md) | The database structure and how its changes reach production. |
| `odd/` | Work notes for changes that span the whole product. |

To run the whole product on your computer, start the server first and then the web app:

```bash
# Terminal 1: the server, on http://localhost:5336
cd api
dotnet run --project ZonarHub.ApiService --launch-profile http

# Terminal 2: the web app, on http://localhost:4200
cd web
npm install
cp .env.example .env
npm start
```

The server needs a few local settings first; [`api/README.md`](api/README.md) explains them.

### How changes are delivered

- Work happens on a branch and reaches `dev` through a pull request.
- Every pull request runs the checks for both the web app and the server. The `ci-gate` check turns green only when all of them pass.
- `dev` is promoted to `main` through a pull request. Database changes reach production automatically after that promotion; see [`supabase/README-migration-delivery.md`](supabase/README-migration-delivery.md).

### Where it runs

Railway deploys the product from `main`: a PostgreSQL database, the server and the web app, in a single `production` environment. Before each server deploy, Railway applies pending database migrations. Always share the stable link https://incoders-tools.github.io/zonar-hub/. It redirects to the current Railway address, so the link keeps working when that address changes. [`api/docs/deployment/railway.md`](api/docs/deployment/railway.md) explains the services, their settings and how to point the link elsewhere.

## License

[MIT](LICENSE)
