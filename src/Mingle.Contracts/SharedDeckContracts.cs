using System.Text.Json;
using System.Text.Json.Serialization;

namespace Mingle.Contracts;

/// <param name="Names">The deck's name by language code.</param>
/// <param name="Style">The game it is for, an engine <c>DeckStyle</c> name.</param>
/// <param name="Cards">How many cards there are in the asked language.</param>
/// <param name="Owner">The name the owner shows; never their username, which they sign in with.</param>
/// <param name="Gets">How many players got it.</param>
public sealed record SharedDeckInfo(string Id, Dictionary<string, string> Names, string Style, int Cards, string Owner, int Gets, bool Mine, bool Got);

public sealed record SharedDeckPage(List<SharedDeckInfo> Decks, bool More);

/// <param name="Shared">Everyone can find it.</param>
/// <param name="Hidden">The admin took it off the list; only its owner is told.</param>
/// <param name="Owner">Only for a shared deck.</param>
public sealed record SharedDeckState(bool Shared, bool Hidden, bool Mine, bool Got, bool Reported, string? Owner, int Gets);

/// <summary>Compile-time JSON for the shared decks API; the published browser app is trimmed.</summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(SharedDeckPage))]
[JsonSerializable(typeof(SharedDeckState))]
[JsonSerializable(typeof(List<string>))]
public sealed partial class SharedDeckJsonContext : JsonSerializerContext;
