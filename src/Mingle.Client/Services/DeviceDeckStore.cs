using Microsoft.JSInterop;
using Mingle.Contracts;

namespace Mingle.Client.Services;

/// <summary>
/// A deck saved on this device: always its id, the edit key if this device made it, and <paramref name="Owned"/> when
/// it belongs to the account signed in here (then it can be edited without the key). <paramref name="Got"/>: a shared
/// deck of someone else's that the account got, made by <paramref name="Owner"/>.
/// </summary>
public sealed record DeviceDeck(string Id, string? EditKey, bool Owned = false, bool Got = false, string? Owner = null)
{
    public bool CanEdit => !string.IsNullOrEmpty(EditKey) || Owned;
}

/// <summary>
/// The decks this device made or added from a link, and the signed-in account's decks, kept in the browser. Without an
/// account the edit key here is the only way to change a deck: clearing the browser's data loses it.
/// </summary>
public sealed class DeviceDeckStore(IJSRuntime js)
{
    private const string StorageKey = "mingle.myDecks";
    private List<DeviceDeck>? decks;

    public async Task<IReadOnlyList<DeviceDeck>> ListAsync()
    {
        if (decks is null)
        {
            var saved = await js.InvokeAsync<string?>("mingle.get", StorageKey) ?? "";
            // One deck per line: "id|editKey|o|owner" (no key for decks added from a link; "o" when the account owns it, "g" when it got it from the owner named last).
            decks = [.. saved.Split('\n', StringSplitOptions.RemoveEmptyEntries)
                .Select(line => line.Split('|', 4))
                .Where(parts => parts[0].Length > 0)
                .Select(parts => new DeviceDeck(parts[0], parts.Length > 1 && parts[1].Length > 0 ? parts[1] : null, parts.Length > 2 && parts[2] == "o", parts.Length > 2 && parts[2] == "g", parts.Length > 3 && parts[3].Length > 0 ? parts[3] : null))
                .DistinctBy(d => d.Id)];
        }
        return decks;
    }

    public async Task<DeviceDeck?> FindAsync(string id) => (await ListAsync()).FirstOrDefault(d => d.Id == id);

    /// <summary>Who made a deck on this device's list, when it is another player's. Knows once the list has been read.</summary>
    public string? OwnerOf(string id) => decks?.FirstOrDefault(d => d.Id == id && !d.CanEdit)?.Owner;

    /// <summary>Adds a deck, or upgrades a view-only entry with its edit key.</summary>
    public async Task AddAsync(string id, string? editKey, bool owned = false, bool got = false, string? owner = null)
    {
        var list = (await ListAsync()).ToList();
        var existing = list.FindIndex(d => d.Id == id);
        if (existing >= 0) list[existing] = list[existing] with { EditKey = editKey ?? list[existing].EditKey, Owned = owned || list[existing].Owned, Got = got || list[existing].Got, Owner = owner ?? list[existing].Owner };
        else list.Insert(0, new DeviceDeck(id, editKey, owned, got, owner));
        await SaveAsync(list);
    }

    /// <summary>The account's decks are on this device too, and marked as the account's.</summary>
    public async Task SetOwnedAsync(IReadOnlyCollection<string> accountDeckIds)
    {
        var list = (await ListAsync()).Select(d => d with { Owned = accountDeckIds.Contains(d.Id) }).ToList();
        // Both lists run newest first.
        list.InsertRange(0, [.. accountDeckIds.Where(id => list.All(d => d.Id != id)).Select(id => new DeviceDeck(id, null, true))]);
        await SaveAsync(list);
    }

    /// <summary>After signing in: the shared decks the account got come to this device.</summary>
    public async Task SetGotAsync(IReadOnlyCollection<GotDeck> got)
    {
        var owners = got.ToDictionary(g => g.Id, g => g.Owner);
        var list = (await ListAsync()).Select(d => d with { Got = owners.ContainsKey(d.Id), Owner = owners.GetValueOrDefault(d.Id) ?? d.Owner }).ToList();
        foreach (var g in got.Where(g => list.All(d => d.Id != g.Id))) list.Add(new DeviceDeck(g.Id, null, Got: true, Owner: g.Owner));
        await SaveAsync(list);
    }

    /// <summary>
    /// After signing out: the account's decks leave this device, except ones this device made (it still holds their keys)
    /// or opened from a link before.
    /// </summary>
    /// <param name="deleted">The account was deleted, and its decks with it: none of them stays on this device.</param>
    public async Task ForgetOwnedAsync(bool deleted = false) =>
        await SaveAsync([.. (await ListAsync()).Where(d => !d.Got && (!d.Owned || (!deleted && d.EditKey is not null))).Select(d => d with { Owned = false })]);

    public async Task RemoveAsync(string id) => await SaveAsync([.. (await ListAsync()).Where(d => d.Id != id)]);

    private async Task SaveAsync(List<DeviceDeck> list)
    {
        decks = list;
        await js.InvokeVoidAsync("mingle.set", StorageKey, string.Join("\n", list.Select(d => $"{d.Id}|{d.EditKey}|{(d.Owned ? "o" : d.Got ? "g" : "")}|{d.Owner?.ReplaceLineEndings(" ")}")));
    }
}
