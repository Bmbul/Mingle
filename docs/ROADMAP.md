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

## Friends and invites

- **Invite link: already there.** The lobby's Share button sends `/join/<code>` through the phone's
  share menu, and the link opens the room at once.
- **Friends (with accounts).** Add friends by link, by username, or from people you played with.
- **Invite friends to a party.** Pick friends in the lobby; they get a notification and join with one
  tap. Push notifications for a web app work on iPhone only once Mingle is on the home screen, so the
  invite link stays as the fallback.
- **Who is around.** See which friends are online or in a game now.
- Needs a short privacy policy and account deletion, since a friends list is personal data.
