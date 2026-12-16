using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using Mingle.Engine;

namespace Mingle.API;

/// <summary>The starter decks as sent to the app: about 2 MB of text, so written and compressed once, not for each visitor.</summary>
public sealed class StarterDeckFiles
{
    /// <param name="Brotli">The JSON, compressed to about a quarter.</param>
    /// <param name="ETag">Changes with the content: a phone that has this version gets "not changed" instead of the file.</param>
    public sealed record DeckFile(ImmutableArray<Deck> Decks, byte[] Brotli, string ETag);

    // One per set of decks: players who won different weekly prizes get different files.
    private readonly ConcurrentDictionary<string, DeckFile> files = [];
    private const int MaxFiles = 32;

    public DeckFile For(ImmutableArray<Deck> decks)
    {
        var key = string.Join(',', decks.Select(d => d.Id));
        // The deck cache hands out the same objects until something changes, so other objects mean newer content.
        if (files.TryGetValue(key, out var file) && file.Decks.AsEnumerable().SequenceEqual(decks, ReferenceEqualityComparer.Instance)) return file;

        var json = Encoding.UTF8.GetBytes(DeckJson.WriteMany(decks));
        var packed = new byte[BrotliEncoder.GetMaxCompressedLength(json.Length)];
        if (!BrotliEncoder.TryCompress(json, packed, out var length, quality: 5, window: 22)) throw new InvalidOperationException("Could not compress the decks.");
        if (files.Count >= MaxFiles) files.Clear();
        return files[key] = new(decks, packed[..length], $"\"{Convert.ToHexStringLower(SHA256.HashData(json))[..32]}\"");
    }
}
