using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mingle.DAL.Entities;

namespace Mingle.DAL.Configurations;

internal sealed class UnlockConfiguration : IEntityTypeConfiguration<Unlock>
{
    public void Configure(EntityTypeBuilder<Unlock> unlock)
    {
        unlock.ToTable("unlocks");
        unlock.HasKey(u => new { u.AccountId, u.Item });
        unlock.Property(u => u.Item).HasMaxLength(64);
        unlock.HasOne<Account>().WithMany().HasForeignKey(u => u.AccountId).OnDelete(DeleteBehavior.Cascade);
    }
}
