using System.Buffers;
using System.Collections.Immutable;
using System.ComponentModel;
using System.Text.Json;
using Microsoft.Extensions.Caching.Hybrid;
using GameDeck = Mingle.Engine.Deck;

namespace Mingle.DAL;

/// <summary>
/// Every starter deck with its cards, and which of them are weekly prizes: what each deck list and room start reads,
/// so it is kept in the cache rather than read from the database each time. Never changed once made, so the cache
/// hands out the same copy.
/// </summary>
[ImmutableObject(true)]
public sealed record StarterDeckSet(ImmutableArray<GameDeck> Decks, ImmutableHashSet<string> Prizes)
{
    /// <summary>The cache key; whatever changes starter decks, their cards or the prize pairs removes it.</summary>
    public const string Key = "starter-decks";
}

/// <summary>Writes the set in the deck file format, for a cache that keeps bytes (Redis); memory alone does not need it.</summary>
public sealed class StarterDeckSetSerializer : IHybridCacheSerializer<StarterDeckSet>
{
    public StarterDeckSet Deserialize(ReadOnlySequence<byte> source)
    {
        var reader = new Utf8JsonReader(source);
        using var doc = JsonDocument.ParseValue(ref reader);
        var root = doc.RootElement;
        return new([.. Engine.DeckJson.ParseMany(root.GetProperty("decks").GetRawText())],
            [.. root.GetProperty("prizes").EnumerateArray().Select(p => p.GetString()!)]);
    }

    public void Serialize(StarterDeckSet value, IBufferWriter<byte> target)
    {
        using var writer = new Utf8JsonWriter(target);
        writer.WriteStartObject();
        writer.WritePropertyName("decks");
        writer.WriteRawValue(Engine.DeckJson.WriteMany(value.Decks));
        writer.WriteStartArray("prizes");
        foreach (var id in value.Prizes) writer.WriteStringValue(id);
        writer.WriteEndArray();
        writer.WriteEndObject();
    }
}
