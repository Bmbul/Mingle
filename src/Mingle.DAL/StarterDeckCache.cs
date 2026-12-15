using System.Buffers;
using System.Collections.Immutable;
using System.ComponentModel;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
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

    /// <summary>From the cache, or the database when it has none (or there is no cache, in tests).</summary>
    public static async ValueTask<StarterDeckSet> GetAsync(MingleDbContext db, HybridCache? cache, CancellationToken ct) =>
        cache is null ? await LoadAsync(db, ct) : await cache.GetOrCreateAsync(Key, db, LoadAsync, cancellationToken: ct);

    private static async ValueTask<StarterDeckSet> LoadAsync(MingleDbContext db, CancellationToken ct)
    {
        var decks = await db.Decks
            .AsNoTracking()
            .Where(d => d.EditKeyHash == null) // starter decks; user decks are shared by link only
            .Include(d => d.Cards).ThenInclude(c => c.Card).ThenInclude(c => c.Options)
            .Include(d => d.Cards).ThenInclude(c => c.Card).ThenInclude(c => c.Topics).ThenInclude(t => t.Topic)
            .OrderBy(d => d.CreatedAt).ThenBy(d => d.Id)
            .AsSplitQuery()
            .ToListAsync(ct);
        var prizes = await db.PrizePairs.AsNoTracking().Select(p => new[] { p.FirstDeckId, p.SecondDeckId }).ToListAsync(ct);
        return new([.. decks.Select(DeckMapping.ToGame)], [.. prizes.SelectMany(p => p).Select(id => id.ToString())]);
    }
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
