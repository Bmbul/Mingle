using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mingle.DAL.Entities;

namespace Mingle.DAL.Configurations;

internal sealed class GameFinishConfiguration : IEntityTypeConfiguration<GameFinish>
{
    public void Configure(EntityTypeBuilder<GameFinish> finish)
    {
        finish.ToTable("game_finishes");
        finish.Property(f => f.Game).HasMaxLength(32);
        finish.HasIndex(f => new { f.AccountId, f.At });
        finish.HasOne<Account>().WithMany().HasForeignKey(f => f.AccountId).OnDelete(DeleteBehavior.Cascade);
    }
}
