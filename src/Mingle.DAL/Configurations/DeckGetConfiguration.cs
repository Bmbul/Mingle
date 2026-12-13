using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mingle.DAL.Entities;

namespace Mingle.DAL.Configurations;

internal sealed class DeckGetConfiguration : IEntityTypeConfiguration<DeckGet>
{
    public void Configure(EntityTypeBuilder<DeckGet> get)
    {
        get.ToTable("deck_gets");
        get.HasKey(g => new { g.DeckId, g.AccountId });
        get.HasOne<Deck>().WithMany().HasForeignKey(g => g.DeckId).OnDelete(DeleteBehavior.Cascade);
        get.HasOne<Account>().WithMany().HasForeignKey(g => g.AccountId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class DeckLikeConfiguration : IEntityTypeConfiguration<DeckLike>
{
    public void Configure(EntityTypeBuilder<DeckLike> like)
    {
        like.ToTable("deck_likes");
        like.HasKey(l => new { l.DeckId, l.AccountId });
        like.HasOne<Deck>().WithMany().HasForeignKey(l => l.DeckId).OnDelete(DeleteBehavior.Cascade);
        like.HasOne<Account>().WithMany().HasForeignKey(l => l.AccountId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class DeckReportConfiguration : IEntityTypeConfiguration<DeckReport>
{
    public void Configure(EntityTypeBuilder<DeckReport> report)
    {
        report.ToTable("deck_reports");
        report.HasKey(r => new { r.DeckId, r.AccountId });
        report.HasOne<Deck>().WithMany().HasForeignKey(r => r.DeckId).OnDelete(DeleteBehavior.Cascade);
        report.HasOne<Account>().WithMany().HasForeignKey(r => r.AccountId).OnDelete(DeleteBehavior.Cascade);
    }
}
