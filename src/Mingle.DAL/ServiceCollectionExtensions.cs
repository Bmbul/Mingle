using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.DependencyInjection;

namespace Mingle.DAL;

public static class ServiceCollectionExtensions
{
    /// <summary>Registers the PostgreSQL-backed <see cref="MingleDbContext"/> and the content sources.</summary>
    public static IServiceCollection AddMingleDal(this IServiceCollection services, string connectionString)
    {
        services.AddDbContext<MingleDbContext>(options => UsePostgres(options, connectionString));
        // In this server's memory for now. For Redis (more than one server): add services.AddStackExchangeRedisCache(...)
        // and HybridCache keeps memory in front of it by itself; then lower LocalCacheExpiration, since clearing an
        // entry on one server does not reach the memory of the others.
        services.AddHybridCache(options =>
        {
            options.MaximumPayloadBytes = 32 * 1024 * 1024; // the starter decks are about 2 MB, over the 1 MB default
            options.DefaultEntryOptions = new() { Expiration = TimeSpan.FromHours(1), LocalCacheExpiration = TimeSpan.FromHours(1) };
        }).AddSerializer<StarterDeckSet, StarterDeckSetSerializer>();
        services.AddScoped<IDeckSource, DbDeckSource>();
        services.AddScoped<ITopicSource, DbTopicSource>();
        services.AddScoped<IStorySource, DbStorySource>();
        services.AddScoped<UserDeckStore>();
        services.AddScoped<SharedDeckStore>();
        services.AddScoped<StarterDeckStore>();
        services.AddScoped<FriendStore>();
        services.AddScoped<CardPlayStore>();
        services.AddScoped<IXpStore, XpStore>();
        services.AddScoped<ProfileStore>();
        services.AddScoped<DailyStore>();
        services.AddScoped<PrizeStore>();
        services.AddScoped<CoinStore>();
        services.AddScoped<ProgressStore>();
        return services;
    }

    /// <summary>The one place the database provider and naming conventions are chosen (also used by tests).</summary>
    public static DbContextOptionsBuilder UsePostgres(DbContextOptionsBuilder options, string connectionString) =>
        options.UseNpgsql(connectionString).UseSnakeCaseNamingConvention();
}
