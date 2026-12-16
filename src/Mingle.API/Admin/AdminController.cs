using System.ComponentModel.DataAnnotations;
using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.RateLimiting;
using Mingle.API.Ai;
using Mingle.Contracts;
using Mingle.DAL;
using Mingle.Engine;

namespace Mingle.API.Admin;

/// <summary>
/// The admin panel's API: starter decks in and out as Excel, checks, AI review, publishing and tagging cards. Every call needs the
/// admin password (setting <c>Admin:Password</c>, env <c>Admin__Password</c>) in the <c>X-Admin-Key</c> header;
/// without a password set, the admin API does not exist (404).
/// </summary>
[ApiController]
[Route("api/admin")]
[AdminKey]
[EnableRateLimiting(Policy)]
public sealed class AdminController(StarterDeckStore store, IDeckReviewer reviewer, ILogger<AdminController> log) : ControllerBase
{
    public const string Policy = "admin";
    public const string KeyHeader = "X-Admin-Key";
    private const long MaxUploadBytes = 5 * 1024 * 1024;

    /// <summary>Generous for one person working, far too little for guessing the password.</summary>
    public static void AddLimit(Microsoft.AspNetCore.RateLimiting.RateLimiterOptions options) =>
        options.AddPolicy(Policy, http => RateLimitPartition.GetFixedWindowLimiter(
            http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = 300, Window = TimeSpan.FromMinutes(10) }));

    /// <summary>Answers 204 when the password is right; the panel uses it to sign in.</summary>
    [HttpGet("ping")]
    public IActionResult Ping() => NoContent();

    /// <summary>The game settings as they are now (defaults until first saved).</summary>
    [HttpGet("config")]
    public GameConfig GetConfig([FromServices] GameConfigStore config) => config.Current;

    /// <summary>Saves new game settings; new rooms and AI requests use them at once.</summary>
    [HttpPut("config")]
    public async Task<IActionResult> SaveConfig(GameConfig body, [FromServices] GameConfigStore config, CancellationToken ct)
    {
        try
        {
            await config.SaveAsync(body, ct);
            log.LogInformation("Game settings changed.");
            return Ok(config.Current);
        }
        catch (GameConfigException ex)
        {
            return BadRequest(new { error = string.Join(" ", ex.Problems) });
        }
    }

    /// <summary>Every starter deck, with how many of its cards carry each tag.</summary>
    [HttpGet("decks")]
    public async Task<IActionResult> List(CancellationToken ct)
    {
        var decks = await store.GetAllAsync(ct);
        var tags = await store.GetTagsAsync(decks.SelectMany(d => d.Cards).Select(c => Guid.Parse(c.Id)), ct);
        return Ok(decks.Select(d =>
        {
            var named = d.Cards.Select(c => tags.TryGetValue(Guid.Parse(c.Id), out var t) ? DeckChecks.TagName(t.Review) : null).ToList();
            return new AdminDeckSummary(
                d.Id, d.Names.ToDictionary(n => n.Key.Code(), n => n.Value), d.Cards.Length,
                d.Cards.IsEmpty ? "" : KindGuide.For(d.Cards[0].KindId).Game,
                Untagged: named.Count(t => t is null),
                Good: named.Count(t => t == AdminTags.Good),
                Improve: named.Count(t => t == AdminTags.Improve),
                Language: named.Count(t => t == AdminTags.Language),
                Remove: named.Count(t => t == AdminTags.Remove));
        }).ToList());
    }

    /// <summary>One starter deck with every card (removed ones too), its tags and the checks' findings.</summary>
    [HttpGet("decks/{id:guid}")]
    public async Task<IActionResult> GetDeck(Guid id, CancellationToken ct)
    {
        var deck = (await store.GetAllAsync(ct)).FirstOrDefault(d => d.Id == id.ToString());
        if (deck is null) return NotFound();
        var admin = DeckChecks.FromGame(deck, await store.GetTagsAsync(deck.Cards.Select(c => Guid.Parse(c.Id)), ct));
        admin.Sheet = deck.NameFor(Lang.En);
        DeckChecks.Run(admin, await ContextAsync([admin], ct));
        return Ok(admin);
    }

    /// <summary>Tags one card. "remove" takes it out of every game at once; another tag (or none) brings it back.</summary>
    [HttpPut("cards/{id:guid}/tag")]
    public async Task<IActionResult> Tag(Guid id, AdminCardTag body, CancellationToken ct)
    {
        if (!AdminTags.TryParse(body.Tag, out var tag)) return BadRequest(new { error = $"Unknown tag \"{body.Tag}\"." });
        if (body.Note is { Length: > 500 }) return BadRequest(new { error = "A note can be up to 500 characters." });
        if (!await store.SetTagAsync(id, new CardTag(DeckChecks.TagValue(tag), body.Note), ct)) return NotFound();
        return NoContent();
    }

    /// <summary>How often each game was finished in the last <paramref name="days"/> days, or ever with 0.</summary>
    [HttpGet("games")]
    public async Task<List<AdminGameCount>> Games([FromQuery, Range(0, 3650)] int days, [FromServices] IXpStore xp, [FromServices] TimeProvider clock, CancellationToken ct) =>
        [.. (await xp.CountsAsync(days == 0 ? DateTimeOffset.UnixEpoch : clock.GetUtcNow().AddDays(-days), ct))
            .Select(g => new AdminGameCount(g.Game, g.Online, g.Phone, g.Players, g.Last))];

    /// <summary>The decks players shared, reported ones first.</summary>
    [HttpGet("shared")]
    public async Task<List<AdminSharedDeck>> Shared([FromServices] SharedDeckStore shared, CancellationToken ct) =>
        [.. (await shared.AdminListAsync(ct)).Select(d => new AdminSharedDeck(d.Id.ToString(), Controllers.SharedDecksController.Names(d.Name),
            Controllers.SharedDecksController.StyleOf(d.KindId), d.Cards, d.Owner, d.Gets, d.Reports, d.Hidden))];

    /// <summary>Hides a shared deck from everyone, or says it is fine; its reports are cleared either way.</summary>
    [HttpPut("shared/{id:guid}/hidden")]
    public async Task<IActionResult> Hide(Guid id, [FromQuery] bool value, [FromServices] SharedDeckStore shared, CancellationToken ct) =>
        await shared.SetHiddenAsync(id, value, ct) ? NoContent() : NotFound();

    /// <summary>The weekly prizes: pairs of decks, the newest first.</summary>
    [HttpGet("prizes")]
    public async Task<List<AdminPrize>> Prizes([FromServices] PrizeStore prizes, CancellationToken ct) =>
        [.. (await prizes.AllAsync(ct)).Select(r => new AdminPrize(r.Pair.Id.ToString(), r.Pair.StartsOn, r.Pair.FirstDeckId.ToString(), r.Pair.SecondDeckId.ToString(), r.First, r.Second))];

    /// <summary>Plans a pair from a Monday, this week's at the earliest. Its decks leave the games of everyone who has not won them.</summary>
    [HttpPost("prizes")]
    public async Task<IActionResult> AddPrize(AdminPrize body, [FromServices] PrizeStore prizes, [FromServices] TimeProvider clock, CancellationToken ct)
    {
        if (!Guid.TryParse(body.FirstId, out var first) || !Guid.TryParse(body.SecondId, out var second)) return BadRequest(new { error = "Pick two decks." });
        if (body.StartsOn.DayOfWeek != DayOfWeek.Monday || body.StartsOn < PrizeRules.Monday(MingleDay.Of(clock.GetUtcNow())))
            return BadRequest(new { error = "A pair starts on a Monday, this week's or a later one." });
        var problem = await prizes.AddAsync(new() { StartsOn = body.StartsOn, FirstDeckId = first, SecondDeckId = second }, ct);
        return problem is null ? NoContent() : BadRequest(new { error = problem });
    }

    [HttpDelete("prizes/{id:guid}")]
    public async Task<IActionResult> DeletePrize(Guid id, [FromServices] PrizeStore prizes, [FromServices] TimeProvider clock, CancellationToken ct) =>
        await prizes.DeleteAsync(id, MingleDay.Of(clock.GetUtcNow()), ct) ? NoContent() : BadRequest(new { error = "A pair that has started stays." });

    /// <summary>Everything in the shop, hidden items too, by kind and order.</summary>
    [HttpGet("shop")]
    public async Task<List<AdminShopItem>> Shop([FromServices] CoinStore coins, CancellationToken ct) =>
        [.. (await coins.AllAsync(ct)).Select(r => new AdminShopItem(r.Item.Id.ToString(), r.Item.Kind, r.Item.Value, r.Item.Price, r.Item.Order, r.Item.Hidden, r.Bought, r.Item.Rarity, r.Item.Soon))];

    /// <summary>Adds a shop item, or saves one with an id.</summary>
    [HttpPost("shop")]
    public async Task<IActionResult> SaveShopItem(AdminShopItem body, [FromServices] CoinStore coins, CancellationToken ct)
    {
        if (!ShopRules.Kinds.Contains(body.Kind)) return BadRequest(new { error = "Pick a kind." });
        if (!ShopRules.Valid(body.Kind, body.Value))
            return BadRequest(new { error = body.Kind switch
            {
                ShopRules.Icon => $"An icon is one of ours ({string.Join(", ", ShopArt.Icons.Keys.Order())}) or one emoji.",
                ShopRules.Color => "A colour looks like #FF6B6B.",
                ShopRules.Frame => $"A frame is one of: {string.Join(", ", ShopRules.Frames)}.",
                _ => "A background is two colours: #FF7E5F #FEB47B.",
            } });
        if (body.Price is < 0 or > 1_000_000) return BadRequest(new { error = "A price is from 0 to 1000000." });
        if (body.Rarity < 0 || body.Rarity >= ShopRules.Rarities.Length) return BadRequest(new { error = "Pick a rarity." });
        var item = new DAL.Entities.ShopItem { Kind = body.Kind, Value = body.Value, Price = body.Price, Rarity = body.Rarity, Order = body.Order, Hidden = body.Hidden, Soon = body.Soon };
        if (body.Id is null)
        {
            await coins.AddAsync(item, ct);
            return NoContent();
        }
        if (!Guid.TryParse(body.Id, out var id)) return NotFound();
        item.Id = id;
        return await coins.SaveAsync(item, ct) ? NoContent() : NotFound();
    }

    [HttpDelete("shop/{id:guid}")]
    public async Task<IActionResult> DeleteShopItem(Guid id, [FromServices] CoinStore coins, CancellationToken ct) =>
        await coins.DeleteAsync(id, ct) ? NoContent() : BadRequest(new { error = "Someone bought this one; hide it instead." });

    /// <summary>The daily questions: the ones to approve first, then in the order they come up.</summary>
    [HttpGet("daily")]
    public async Task<List<AdminDailyQuestion>> Daily([FromServices] DailyStore daily, CancellationToken ct) =>
        [.. (await daily.AllAsync(ct)).Select(DailyPrompt.ToAdmin)];

    /// <summary>Saves a daily question: a new one, or changed texts or approval of an old one.</summary>
    [HttpPut("daily")]
    public async Task<IActionResult> SaveDaily(AdminDailyQuestion body, [FromServices] DailyStore daily, CancellationToken ct)
    {
        if (DailyPrompt.Problem(body) is { } problem) return BadRequest(new { error = problem });
        var question = DailyPrompt.ToEntity(body);
        if (body.Id is null) await daily.AddAsync([question], ct);
        else if (!await daily.SaveAsync(question, ct))
            return BadRequest(new { error = "This question is gone, or it was already asked and its number of answers cannot change." });
        return NoContent();
    }

    [HttpDelete("daily/{id:guid}")]
    public async Task<IActionResult> DeleteDaily(Guid id, [FromServices] DailyStore daily, CancellationToken ct) =>
        await daily.DeleteAsync(id, ct) ? NoContent() : BadRequest(new { error = "A question that was already asked stays." });

    /// <summary>Has the AI write new daily questions; they wait for approval.</summary>
    [HttpPost("daily/write")]
    public async Task<IActionResult> WriteDaily([FromServices] DailyStore daily, CancellationToken ct)
    {
        if (!reviewer.IsAvailable) return StatusCode(StatusCodes.Status503ServiceUnavailable, new { error = "The AI is off: the server has no Anthropic API key." });
        try
        {
            var used = (await daily.AllAsync(ct)).Select(q => q.Question.Text.En ?? "");
            var questions = DailyPrompt.Parse(await reviewer.AskAsync(DailyPrompt.System, DailyPrompt.User(used), DailyPrompt.Schema(), "daily questions", ct));
            await daily.AddAsync(questions, ct);
            return NoContent();
        }
        catch (Exception ex) when (ex is CardWriterException or System.Text.Json.JsonException or KeyNotFoundException)
        {
            return StatusCode(StatusCodes.Status502BadGateway, new { error = ex is CardWriterException ? ex.Message : "The AI's answer could not be read. Try again." });
        }
    }

    /// <summary>Puts bots into a room that waits for players, to test games without gathering people.</summary>
    [HttpPost("rooms/{code}/bots")]
    public async Task<IActionResult> AddBots(string code, [FromQuery] int count, [FromServices] Rooms.RoomRegistry rooms, [FromServices] Rooms.RoomBroadcaster broadcaster, [FromQuery] BotLevel level = BotLevel.Medium)
    {
        if (rooms.Find(code) is not { } room) return NotFound(new { error = "No open room has this code." });
        try
        {
            room.AddBots(count, level);
        }
        catch (Rooms.RoomException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        await broadcaster.SendAsync(room);
        return NoContent();
    }

    [HttpGet("template")]
    public async Task<IActionResult> Template(CancellationToken ct) =>
        File(DeckExcel.Template(await store.GetTopicCodesAsync(ct)), DeckExcel.ContentType, "mingle-deck-template.xlsx");

    /// <summary>One starter deck, or all of them, as a workbook that imports back.</summary>
    [HttpGet("export")]
    public async Task<IActionResult> Export([FromQuery] Guid? id, CancellationToken ct)
    {
        var decks = await store.GetAllAsync(ct);
        if (id is { } one)
        {
            decks = [.. decks.Where(d => d.Id == one.ToString())];
            if (decks.IsEmpty) return NotFound();
        }
        var name = decks.Length == 1 ? Slug(decks[0].NameFor(Lang.En)) : "mingle-decks";
        var tags = (await store.GetTagsAsync(decks.SelectMany(d => d.Cards).Select(c => Guid.Parse(c.Id)), ct))
            .ToDictionary(t => t.Key.ToString(), t => (DeckChecks.TagName(t.Value.Review), t.Value.Note));
        return File(DeckExcel.Write(decks, await store.GetTopicCodesAsync(ct), tags), DeckExcel.ContentType, $"{name}.xlsx");
    }

    /// <summary>Reads an uploaded workbook and checks every deck in it. Nothing is saved.</summary>
    [HttpPost("import")]
    [RequestSizeLimit(MaxUploadBytes)]
    public async Task<IActionResult> Import(IFormFile? file, CancellationToken ct)
    {
        if (file is null || file.Length == 0) return BadRequest(new { error = "Choose an Excel file." });
        await using var stream = file.OpenReadStream();
        using var copy = new MemoryStream();
        await stream.CopyToAsync(copy, ct);
        copy.Position = 0;

        var result = DeckExcel.Read(copy);
        var context = await ContextAsync(result.Decks, ct);
        foreach (var deck in result.Decks) DeckChecks.Run(deck, context);
        log.LogInformation("Imported {File}: {Decks} decks, {Cards} cards", file.FileName, result.Decks.Count, result.Decks.Sum(d => d.Cards.Count));
        return Ok(result);
    }

    /// <summary>Checks a deck again after it was edited in the panel.</summary>
    [HttpPost("check")]
    public async Task<IActionResult> Check(AdminDeck deck, CancellationToken ct)
    {
        DeckChecks.Run(deck, await ContextAsync([deck], ct));
        return Ok(deck);
    }

    /// <summary>Has the AI review every card of a deck. Nothing is saved.</summary>
    [HttpPost("review")]
    public async Task<IActionResult> Review(AdminDeck deck, CancellationToken ct)
    {
        if (!reviewer.IsAvailable) return StatusCode(StatusCodes.Status503ServiceUnavailable, new { error = "AI review is off: the server has no Anthropic API key." });
        if (deck.Cards.Count == 0) return BadRequest(new { error = "The deck has no cards." });
        if (deck.Cards.Count > StarterDeckStore.MaxCards) return BadRequest(new { error = $"A deck can hold up to {StarterDeckStore.MaxCards} cards." });
        try
        {
            return Ok(await reviewer.ReviewAsync(deck, ct));
        }
        catch (CardWriterException ex)
        {
            return StatusCode(StatusCodes.Status502BadGateway, new { error = ex.Message });
        }
    }

    /// <summary>Puts a deck into the game, after checking it once more. A deck with errors comes back with them.</summary>
    [HttpPost("publish")]
    public async Task<IActionResult> Publish(AdminDeck deck, CancellationToken ct)
    {
        DeckChecks.Run(deck, await ContextAsync([deck], ct));
        if (!deck.CanPublish) return UnprocessableEntity(deck);

        var game = DeckChecks.ToGame(deck);
        var id = await store.PublishAsync(deck.Id is { } existing ? Guid.Parse(existing) : null, game, DeckChecks.Tags(deck), ct);
        log.LogInformation("Published deck {Id} '{Name}' with {Cards} cards", id, game.NameFor(Lang.En), game.Cards.Length);
        return Ok(new AdminPublished(id.ToString()));
    }

    [HttpDelete("decks/{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, [FromServices] PrizeStore prizes, CancellationToken ct)
    {
        if (await prizes.IsPrizeAsync(id, ct)) return BadRequest(new { error = "This deck is a weekly prize; it stays." });
        if (!await store.DeleteAsync(id, ct)) return NotFound();
        log.LogInformation("Removed starter deck {Id}", id);
        return NoContent();
    }

    private async Task<CheckContext> ContextAsync(IEnumerable<AdminDeck> decks, CancellationToken ct)
    {
        var cardIds = decks.SelectMany(d => d.Cards).Select(c => Guid.TryParse(c.Id, out var g) ? g : Guid.Empty).Where(g => g != Guid.Empty);
        var starters = await store.GetAllAsync(ct);
        return new CheckContext(
            await store.GetTopicCodesAsync(ct),
            [.. starters.SelectMany(d => d.Cards.Select(c => new KnownCard(
                Guid.Parse(c.Id), Guid.Parse(d.Id), d.NameFor(Lang.En), c.KindId,
                c.Texts.ToImmutableDictionary(t => t.Key, t => DeckChecks.Signature(t.Value.Text, t.Value.Options)))))],
            [.. starters.Select(d => Guid.Parse(d.Id))],
            await store.ExistingCardIdsAsync(cardIds, ct));
    }

    private static string Slug(string name)
    {
        var slug = new string([.. name.ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '-')]).Trim('-');
        while (slug.Contains("--")) slug = slug.Replace("--", "-");
        return slug.Length == 0 ? "deck" : slug;
    }
}

/// <summary>Lets a request through only with the admin password in <see cref="AdminController.KeyHeader"/>.</summary>
public sealed class AdminKeyAttribute : Attribute, IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var config = context.HttpContext.RequestServices.GetRequiredService<IConfiguration>();
        var password = config["Admin:Password"];
        if (string.IsNullOrWhiteSpace(password))
        {
            context.Result = new NotFoundResult();
            return;
        }
        var given = context.HttpContext.Request.Headers[AdminController.KeyHeader].ToString();
        if (!Matches(given, password))
        {
            await Task.Delay(Random.Shared.Next(200, 400)); // slows guessing a little more
            context.Result = new UnauthorizedObjectResult(new { error = "Wrong admin password." });
            return;
        }
        await next();
    }

    private static bool Matches(string given, string password) =>
        CryptographicOperations.FixedTimeEquals(
            SHA256.HashData(Encoding.UTF8.GetBytes(given)),
            SHA256.HashData(Encoding.UTF8.GetBytes(password)));
}
