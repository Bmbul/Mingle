using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Mingle.DAL.Entities;

namespace Mingle.DAL;

/// <summary>The game's content, players' decks, accounts (.NET Identity, no roles) and the keys that protect sign-in cookies.</summary>
public sealed class MingleDbContext(DbContextOptions<MingleDbContext> options)
    : IdentityUserContext<Account, Guid>(options), IDataProtectionKeyContext
{
    public DbSet<CardKind> CardKinds => Set<CardKind>();
    public DbSet<Topic> Topics => Set<Topic>();
    public DbSet<Deck> Decks => Set<Deck>();
    public DbSet<Card> Cards => Set<Card>();
    public DbSet<CardOption> CardOptions => Set<CardOption>();
    public DbSet<CardTopic> CardTopics => Set<CardTopic>();
    public DbSet<DeckCard> DeckCards => Set<DeckCard>();
    public DbSet<LibraryStory> Stories => Set<LibraryStory>();
    public DbSet<AppSetting> Settings => Set<AppSetting>();
    public DbSet<Friendship> Friendships => Set<Friendship>();
    public DbSet<RoomInvite> RoomInvites => Set<RoomInvite>();
    public DbSet<CardPlay> CardPlays => Set<CardPlay>();
    public DbSet<GameFinish> GameFinishes => Set<GameFinish>();
    public DbSet<DailyQuestion> DailyQuestions => Set<DailyQuestion>();
    public DbSet<DailyDay> DailyDays => Set<DailyDay>();
    public DbSet<DailyAnswer> DailyAnswers => Set<DailyAnswer>();
    public DbSet<DailyReaction> DailyReactions => Set<DailyReaction>();
    public DbSet<PrizePair> PrizePairs => Set<PrizePair>();
    public DbSet<PrizeChoice> PrizeChoices => Set<PrizeChoice>();
    public DbSet<ShopItem> ShopItems => Set<ShopItem>();
    public DbSet<Purchase> Purchases => Set<Purchase>();
    public DbSet<WeekCoins> WeekCoins => Set<WeekCoins>();
    public DbSet<BadgeCoins> BadgeCoins => Set<BadgeCoins>();
    public DbSet<DeckGet> DeckGets => Set<DeckGet>();
    public DbSet<DeckLike> DeckLikes => Set<DeckLike>();
    public DbSet<DeckReport> DeckReports => Set<DeckReport>();
    /// <summary>The keys sign-in cookies are encrypted with, kept here so a deploy does not sign everyone out.</summary>
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    // Each table's mapping lives in Configurations/<Entity>Configuration.cs.
    protected override void OnModelCreating(ModelBuilder model)
    {
        base.OnModelCreating(model); // Identity's tables first; their names are set in AccountConfiguration.
        model.ApplyConfigurationsFromAssembly(typeof(MingleDbContext).Assembly);
    }
}
