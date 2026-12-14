using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mingle.DAL.Entities;

namespace Mingle.DAL.Configurations;

internal sealed class PrizePairConfiguration : IEntityTypeConfiguration<PrizePair>
{
    public void Configure(EntityTypeBuilder<PrizePair> pair)
    {
        pair.ToTable("prize_pairs");
        pair.HasIndex(p => p.StartsOn).IsUnique();
        // A deck that is a prize stays.
        pair.HasOne<Deck>().WithMany().HasForeignKey(p => p.FirstDeckId).OnDelete(DeleteBehavior.Restrict);
        pair.HasOne<Deck>().WithMany().HasForeignKey(p => p.SecondDeckId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class PrizeChoiceConfiguration : IEntityTypeConfiguration<PrizeChoice>
{
    public void Configure(EntityTypeBuilder<PrizeChoice> choice)
    {
        choice.ToTable("prize_choices");
        choice.HasKey(c => new { c.PairId, c.AccountId });
        choice.HasOne<PrizePair>().WithMany().HasForeignKey(c => c.PairId).OnDelete(DeleteBehavior.Restrict);
        choice.HasOne<Deck>().WithMany().HasForeignKey(c => c.DeckId).OnDelete(DeleteBehavior.Restrict);
        choice.HasOne<Account>().WithMany().HasForeignKey(c => c.AccountId).OnDelete(DeleteBehavior.Cascade);
    }
}
