using Mingle.DAL.Entities;

namespace Mingle.DAL.Tests;

[Collection(PostgresCollection.Name)]
public class ProfileStoreTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Answers_are_saved_cleaned_and_described_without_names()
    {
        await using var db = await postgres.NewDatabaseAsync();
        var store = new ProfileStore(db);
        var ani = new Account { UserName = "Ani", NormalizedUserName = "ANI", Email = "ani@example.com" };
        var arman = new Account { UserName = "Arman", NormalizedUserName = "ARMAN", Email = "arman@example.com" };
        db.Users.AddRange(ani, arman);
        await db.SaveChangesAsync();

        Assert.Empty(await store.GetAsync(ani.Id)); // a new account has no answers yet
        await store.SaveAsync(ani.Id, new Dictionary<string, List<string>> { ["city"] = ["yerevan"], ["bogus"] = ["x"] });
        Assert.Equal(["yerevan"], (await store.GetAsync(ani.Id))["city"]);

        var lines = await store.DescribeAsync([ani.Id, arman.Id]);
        Assert.Equal("city yerevan", Assert.Single(lines)); // Arman answered nothing
        Assert.DoesNotContain("Ani", lines[0]);
    }
}
