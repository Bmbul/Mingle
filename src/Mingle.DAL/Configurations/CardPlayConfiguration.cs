using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mingle.DAL.Entities;

namespace Mingle.DAL.Configurations;

internal sealed class CardPlayConfiguration : IEntityTypeConfiguration<CardPlay>
{
    public void Configure(EntityTypeBuilder<CardPlay> play)
    {
        play.ToTable("card_plays");
        play.HasKey(p => new { p.AccountId, p.CardId });
        play.Property(p => p.CardId).HasMaxLength(64);
        play.HasOne<Account>().WithMany().HasForeignKey(p => p.AccountId).OnDelete(DeleteBehavior.Cascade);
    }
}
