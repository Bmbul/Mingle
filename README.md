# Mingle

A question-and-conversation game for friends and couples, in Armenian, Russian and English.
Play on one phone (pass-and-play, works offline as a PWA) or online, where everyone joins a room from their own phone.

## Run it

### Everything in Docker (easiest way to test)

```bash
docker compose up --build
```

This starts PostgreSQL and the app. Open http://localhost:8080. To play online with your own phone,
connect it to the same Wi-Fi and open `http://<this computer's IP>:8080` (on a Mac:
`ipconfig getifaddr en0`). Create a room on one device and join it from another.
Stop with `docker compose down` (add `-v` to also delete the database).

### For development

Start only PostgreSQL in Docker, then run the API (which also serves the app) with `dotnet run`:

```bash
docker compose up -d db
dotnet run --project src/Mingle.API --launch-profile http
```

Open http://localhost:5243. On start the API runs the migrations: the schema ones and the
content ones (`ContentMigration` in `src/Mingle.DAL/Migrations`), which add the topics, stories
and starter decks. Content rows have stable ids and the SQL is an upsert, so a later content
migration that lists a card again updates it. Built-in decks are now added and fixed in the admin
panel (below); a content migration is still the way to ship content with the code. Never edit one
that has been deployed, and note that a content migration listing a card again overwrites what the
admin panel changed in it.

Tests (the database tests start their own PostgreSQL container, so Docker must be running):

```bash
dotnet test
```

The SDK is pinned to .NET 10 in `global.json`. EF Core migrations:
`dotnet ef migrations add <Name> --project src/Mingle.DAL --startup-project src/Mingle.API --output-dir Migrations`.

## Layout

| Path | What it is |
| --- | --- |
| `src/Mingle.Engine` | Pure game rules: cards and card kinds, `Game.Apply` reducer, per-player views, card selector, plural rules, deck JSON reader. No I/O. |
| `src/Mingle.Client` | Blazor WebAssembly PWA: Home, New game, Play screens; UI strings in `Resources/Strings*.resx`. Loads decks from `/api/decks` and keeps the last copy for offline play. |
| `src/Mingle.Contracts` | Messages shared by the API and the client for online rooms (`IGameHub`, `IGameClient`, `RoomView`). |
| `src/Mingle.API` | ASP.NET Core host: serves the client, `Controllers/` (decks API), the SignalR game hub (`/hubs/game`), `Rooms/` (in-memory rooms) and `Ai/` (card writing). |
| `src/Mingle.DAL` | Data access: EF Core + PostgreSQL. `Entities/` and `Configurations/` hold one file per table (card_kinds, topics, decks, cards, card_options, card_topics, deck_cards); texts are stored as one column per language (`text_hy`, `text_ru`, `text_en`). `Migrations/` holds the schema migrations and the content migrations (built-in topics, stories and decks; `Content/` has their base class and SQL). |
| `tests/Mingle.Engine.Tests` | xUnit tests for the engine and for the seed decks. |
| `tests/Mingle.API.Tests` | Room rules, plus end-to-end hub tests with two real SignalR clients (no database needed). |
| `tests/Mingle.DAL.Tests` | Content checks (without a database), plus migration, content-update and constraint tests against a real PostgreSQL container (Testcontainers). |

## How the game works

- `Game.Start(players, settings, decks, seed)` builds the card pool (selected kinds, depth range, languages every player reads) and deals the first card.
- `Game.Apply(state, action)` handles `SubmitAnswer`, `PassCard`, `NextCard`, `ReactToCard` and `EndGame`, and throws `GameRuleException` for anything against the rules.
- Card kinds are data: a response type (free, choice, player vote, scale) and an audience (follows turn style, everyone, about the turn player). Talk mode turns free answers into spoken ones.
- `GameViews.ForPlayer` / `ForTable` never expose other players' answers before the reveal.
- Answers are not kept after a card; only the card, who passed, and likes are recorded.

## Writing cards

Deck files are validated by `DeckJson` and by `StarterContentTests`: every card needs all three languages,
`wyr` cards need exactly two options per language, and starter cards avoid `{player}` placeholders because
Armenian and Russian change names by grammatical case.

## Online rooms

- The host creates a room (New online room), gets a 4-letter code and an invite link (`/join/<code>`).
- The server keeps each room and its game in memory and runs the same engine; after every change each
  player receives only their own `RoomView`, so answers stay hidden until the reveal.
- Every call is tied to the caller's seat on the server, so nobody can act for another player.
- A seat survives disconnects: the browser keeps a seat token and rejoins after a reload or a dropped
  connection. Rooms nobody is connected to are removed after two hours of inactivity.
- Rooms live in one server's memory; running several instances would need a shared store such as Redis.

## Game types (online)

The host picks where the cards come from when creating a room:

- **Our topics** (default): each player gets 10 random topics, picks up to 3 (nobody sees who picked
  what), and Claude writes 20 cards about all picks in every language at the table. Without an API key,
  on an error or past the daily limit, library cards on the picked topics are used instead.
- **Everyone's decks**: each player picks a deck in the lobby; 10 random cards from each are shuffled together.
- **Decks I pick**: the host chooses the decks.

AI settings live in the `Ai` configuration section (`Ai__Model`, `Ai__Effort`; defaults: `claude-haiku-5-5`,
`low`). The key comes from `ANTHROPIC_API_KEY` (or `Ai__ApiKey`). The daily AI limits, like game sizes, are in the
admin panel's **Game settings** (stored in the `app_settings` table; defaults until first saved).

## Deck editor

Anyone can make a deck (My decks → New deck) without an account. The server returns an edit key once;
only its SHA-256 hash is stored, and the browser keeps the key (`DeviceDeckStore`), so only that device
can change or delete the deck. A deck's id is its share link (`/d/<id>`). The link opens only while the
owner shares the deck with everyone; a private deck opens for its owner, and for players who got it while
it was shared.

- `GET /api/decks`: starter decks. `GET /api/decks/{id}`: a starter or shared deck, or one of your own.
- `POST /api/decks` (deck file JSON) returns `{ id, editKey }`; `PUT` and `DELETE /api/decks/{id}`
  need the `X-Edit-Key` header. Writes are rate-limited per visitor.
- Editing a starter card inside your deck saves your own copy (`forked_from_id`); the starter card stays.
- Clearing the browser's data loses the edit key; accounts can claim decks later.

## Admin panel

`/admin` is where built-in (starter) decks come in from Excel, get checked, and go into the game, with
no deploy. It is English only and needs the admin password (setting `Admin:Password`, env
`Admin__Password`); without one set, the admin API answers 404. Locally, keep the password in .NET
user secrets, outside the repository:
`dotnet user-secrets set "Admin:Password" "<password>" --project src/Mingle.API`. The `mingle-admin`
entry in `.claude/launch.json` runs the app on http://localhost:5250.

1. **Excel.** One sheet per deck: the deck's id and names on top, then a header row
   (`id, kind, depth, topics, text_hy, text_ru, text_en, options_hy, options_ru, options_en, status, note`) and a row
   per card. Options go in one cell separated by ` | `. *Download template* gives a guide sheet (every
   kind, with an example, and every topic) and an example deck. *Export* writes existing decks in the
   same format with their ids, so fixing a card in the file and importing it again updates that card in
   every deck that holds it, players' decks included.
2. **Checks** (`Admin/DeckChecks.cs`). Errors block publishing: unknown kind or topic, wrong depth,
   no text, wrong number of options, `{@}` where it does not belong (or missing on guess and rank cards),
   the same card twice in a deck, a deck mixing games, an id that is not in the game. Warnings are for
   you to judge: a missing language, a card already in the same game (or very close to one), a long
   card, missing Armenian «՞» or a Latin "?" in Armenian.
3. **AI review** (`Admin/DeckReviewer.cs`). Claude reads every card like an editor: *good*, *improve*
   or *drop*, a short note, a better version where it can be better, and translations for missing
   languages. You take a suggestion, take them all, edit a card by hand, or drop it. It uses
   `Ai:ReviewModel` (Claude Opus 5.5 by default, medium effort, refusal fallbacks on) and the same
   `ANTHROPIC_API_KEY` as card writing; a deck costs a few cents.
4. **Publish** checks once more and saves the deck as a starter deck. *Remove* takes a deck out of the
   game; its cards stay, since players' decks may hold them.
5. **Tagging every card.** *Review* on a deck lists all its cards with filters (not reviewed, good,
   needs improvement, language issue, removed). Each card gets a tag and an optional note, saved at
   once. *Remove* takes the card out of every game straight away (starter decks and players' decks);
   it stays in the database and comes back when the tag changes. Tags also travel through Excel in the
   `status` and `note` columns; a file without them leaves existing tags alone. Tags live on the card
   (`cards.review`, `review_note`, `reviewed_at`), so a card in two decks has one tag.

6. **Daily questions** (the Daily tab). Everyone gets the same approved question each day (days start at midnight in
   Armenia), the longest unused first, so the list repeats once all were asked. *Write 10 with AI* (`Admin/DailyPrompt.cs`,
   the review model) adds questions that wait for your approval. One that was already asked can be edited but not deleted.

API (all under `/api/admin`, header `X-Admin-Key`, rate-limited per visitor): `GET ping`, `GET decks`,
`GET decks/{id}`, `GET template`, `GET export[?id=]`, `POST import` (form file), `POST check`,
`POST review`, `POST publish`, `DELETE decks/{id}`, `PUT cards/{id}/tag`, `GET/PUT daily`, `POST daily/write`,
`DELETE daily/{id}`, `GET/POST prizes`, `DELETE prizes/{id}`. Of a deck, nothing but a tag is saved before `publish`.

## Daily question, streak and badges

Answers and friends' emoji are in `daily_answers` and `daily_reactions`; nobody sees others' answers before giving their own,
and only friends see who answered what. The streak and the badges are not stored: `PlayerProgress` works them out from
finished games, daily answers and shared decks, so games finished before they existed count too. Answering gives more XP on each
of seven days in a row, then starts again (`PlayerProgress.Week`; the numbers are in the admin settings). Badge steps are in
`PlayerProgress.Badges`; a new badge also needs its `Badge_{id}` texts and its drawing in `BadgeGrid.razor`.

## Weekly prize

A pair of new starter decks (`prize_pairs`) can be won from its Monday until the next pair starts: finish a game on enough
days of one week (Monday to Sunday, Armenian time; `GameConfig.PrizeDays`) and choose one (`prize_choices`). A prize that was
earned waits. While a deck is in a pair the server gives it only to accounts that won it, and to rooms with one of them.
Plan pairs in the admin panel (Prizes): import two decks, then add them as a pair.

## Deploying

The live app is at **https://playmingle.app** (`www.playmingle.app` works too). It runs on **Azure Container Apps** (Germany West Central, consumption plan, one copy at
most because rooms live in memory, scales to zero when idle). Images go to **GitHub Container
Registry** (`ghcr.io/bmbul/mingle`) and the database is **Neon** Postgres (Frankfurt).

Every push to `main` that passes CI publishes the image and updates the app (the `deploy` job in
`.github/workflows/ci.yml`). GitHub signs in to Azure with OIDC, so no Azure password is stored anywhere.

One-time setup:

1. Push to `main` once so CI publishes `ghcr.io/bmbul/mingle:latest`, then make the package public
   (GitHub → your profile → Packages → `mingle` → Package settings → Change visibility → Public).
2. Create a free Neon project in **AWS Europe Central 1 (Frankfurt)** and copy its *direct*
   (not pooled) connection details.
3. Sign in and run the setup script:
   ```bash
   az login
   ./infra/azure-setup.sh
   ```
4. Store the database connection string as a secret in the app yourself (it never needs to be
   shown to anyone else), then restart it:
   ```bash
   az containerapp secret set --name mingle-app --resource-group mingle-rg \
     --secrets "db-connection=Host=<neon host>;Database=<db>;Username=<user>;Password=<password>;SSL Mode=Require"
   az containerapp update --name mingle-app --resource-group mingle-rg --set-env-vars "SECRET_ROTATED=$(date +%s)"
   ```
   On first start the app creates the tables and imports the starter decks.
5. Optional, for AI-written cards in "Our topics": store the Anthropic API key the same way and point
   the app at it:
   ```bash
   az containerapp secret set --name mingle-app --resource-group mingle-rg --secrets "anthropic-key=<your key>"
   az containerapp update --name mingle-app --resource-group mingle-rg \
     --set-env-vars "ANTHROPIC_API_KEY=secretref:anthropic-key"
   ```
6. The domain `playmingle.app` is registered at **Porkbun**, which also serves its DNS. Its records:

   | Type | Host | Value |
   |---|---|---|
   | A | `playmingle.app` | the environment's static IP: `az containerapp env show -n mingle-env -g mingle-rg --query properties.staticIp -o tsv` |
   | CNAME | `www` | the app's own address: `az containerapp show -n mingle-app -g mingle-rg --query properties.configuration.ingress.fqdn -o tsv` |
   | TXT | `asuid` and `asuid.www` | `az containerapp show -n mingle-app -g mingle-rg --query properties.customDomainVerificationId -o tsv` |

   With those in place, `./infra/azure-setup.sh` adds both names to the app with free certificates
   that Azure renews by itself (set `DOMAIN=` to skip that step). `.app` sites only load over HTTPS.
7. Turn on the admin panel with a long random password, stored as a secret like the others:
   ```bash
   az containerapp secret set --name mingle-app --resource-group mingle-rg --secrets "admin-password=$(openssl rand -base64 24)"
   az containerapp update --name mingle-app --resource-group mingle-rg --set-env-vars "Admin__Password=secretref:admin-password"
   az containerapp secret show --name mingle-app --resource-group mingle-rg --secret-name admin-password --query value -o tsv
   ```
   The last command prints the password once, to keep in your password manager.
8. Turn on "Continue with Google". In Google Cloud Console → Google Auth Platform, publish the app (External, only the
   basic name and email scopes) and create a **Web application** client with these redirect addresses:
   `https://playmingle.app/signin-google`, `https://www.playmingle.app/signin-google`, `http://localhost:8080/signin-google`.
   ```bash
   az containerapp secret set --name mingle-app --resource-group mingle-rg --secrets "google-secret=<client secret>"
   az containerapp update --name mingle-app --resource-group mingle-rg \
     --set-env-vars "Google__ClientId=<client id>" "Google__ClientSecret=secretref:google-secret"
   ```
   Locally: `dotnet user-secrets set "Google:ClientId" …` and `"Google:ClientSecret" …`, or `GOOGLE_CLIENT_ID` and
   `GOOGLE_CLIENT_SECRET` for Docker. Without the keys the button does not show.
9. Turn on "Forgot your password?", which emails a link. Any SMTP provider works; we use **Resend** (free: 3,000 emails a
   month, 100 a day). Create an account, add the domain `playmingle.app` (region Ireland), copy the DNS records it
   shows to Porkbun, and once it says *Verified* make an API key with *Sending access* only. Then:
   ```bash
   az containerapp secret set --name mingle-app --resource-group mingle-rg --secrets "email-password=<Resend API key>"
   az containerapp update --name mingle-app --resource-group mingle-rg \
     --set-env-vars "Email__Host=smtp.resend.com" "Email__User=resend" "Email__Password=secretref:email-password"
   ```
   The sender is `noreply@playmingle.app` (`Email__From` changes it) and links point to `Site` in `appsettings.json`.
   Without these settings the button does not show. Under Docker locally nothing is sent: the email is written to the
   app's log (`docker compose logs app`).
