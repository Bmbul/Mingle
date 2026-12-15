# Roadmap

## Now: admin import and question checks

Good questions are what make the game fun, so new decks go through the admin panel (`/admin`, see the
README): import from Excel, rule checks, an AI editor's review with translations, then publish.

## Later: accounts and a community around decks

Ideas to work on after the admin import:

- **Accounts.** Sign up with email, or sign in with Google or Facebook. Today a deck belongs to the
  device that made it (its edit key lives in the browser); with accounts a deck belongs to a player,
  and their decks follow them to any phone. Decks made before accounts can be claimed by the device
  that holds their edit key.
- **Sharing decks: there.** An owner shares a deck with everyone from the deck's page; `/shared` lists them by game,
  and getting one adds it, view-only, to your decks. Players report bad decks; the admin hides them (Shared tab).
- **Coins.** Players earn coins, points or a level and spend them on shared decks; a deck's owner earns coins when
  others get it, and coins also buy profile icons and colours. Until then every deck is free. Who got which deck and
  when is kept from the start (`deck_gets`), so owners can be paid for decks taken before coins exist. To decide
  then: what happens to a bought deck its owner deletes (today it goes for everyone).
- **Likes: there.** An account likes a shared deck once, on the deck's page or on the end screen of a game played with it; `/shared` lists the newest or the most
  liked first.
- **Community.** Players share good game nights and favourite decks with each other.

## Rewards

Reasons to come back every day, built in this order:

1. **There.** A daily question, the same for everyone (a card on the main page), with friends' answers and emoji; a day streak kept by
   answering or finishing a game, with one missed day a week forgiven; XP for answering that grows over seven days; a friend's profile with level, streak, badges and
   shared decks.
2. **Weekly prize: there.** Play on 3 days of a week (at least one finished game) and choose 1 of 2 new decks. A new pair
   about every two weeks, planned in the admin panel (Prizes); the first is the New Year pair from 14 December 2026.
3. **Coins and the shop: there.** Coins for every finished game that gives XP, more for the daily question, and for the
   first places on last week's board of games (paid on Monday). The shop sells looks: an icon in your circle, its colour,
   a frame and a profile background, shown in rooms, friends, the leaderboard and profiles. The prize deck a player did
   not choose, and both decks of a past week, are there too. The admin sets the amounts and edits the items (Shop).
   Later: name styles, emojis, a few special games. Players' decks stay free for now.

Every locked thing has one clear way to open it, and one person who has it opens it for the whole room.

## Friends and invites

- **Invite link: already there.** The lobby's Share button sends `/join/<code>` through the phone's
  share menu, and the link opens the room at once.
- **Friends (with accounts).** Add friends by link, by username, or from people you played with.
- **Invite friends to a party.** Pick friends in the lobby; they get a notification and join with one
  tap. Push notifications for a web app work on iPhone only once Mingle is on the home screen, so the
  invite link stays as the fallback.
- **Who is around.** See which friends are online or in a game now.
- Needs a short privacy policy and account deletion, since a friends list is personal data.

## Leaderboards

- **Done: most XP and games this week.** On the profile, of everyone or of friends, the top 100 and my own place
  (admin switch: Leaderboards). The week starts fresh every Monday, Armenian time.
- **Later:** more weekly lists (most cards played, longest run of days).
- Each list gets its own switch in the admin panel; a player can keep their name off the lists.

## Playing against other people

- **Find a game.** Besides rooms with friends, an online game can be joined with players one does not know: tap
  "Find players", wait a moment, and the room fills with others who want the same game. Good first for games with
  teams or points (Alias, Quiz, «Ասա մի բան…»).
- Needs an account, a way to report and block someone, and short waits (bots fill in when too few are around).
- Later it can feed the leaderboards: wins against other people.

## Speed

- **Cache: the starter decks are there.** They are kept in the server's memory (HybridCache) and cleared when the
  admin changes a deck, a card's tag or the prize pairs. Next, after measuring: players' decks, the daily question,
  profiles and badges.
- **Redis, with more than one server.** Add `AddStackExchangeRedisCache` and HybridCache puts Redis behind its memory
  by itself; then lower `LocalCacheExpiration`, since clearing on one server does not reach the others' memory.
  Redis also keeps rooms and rate limits shared between servers.
