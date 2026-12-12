using System.IO;
using Cardex.Models;
using Cardex.Services;
using Microsoft.EntityFrameworkCore;

namespace Cardex.Data;

public class AppDbContext : DbContext
{
    public DbSet<OwnedCard> OwnedCards { get; set; }
    public DbSet<OwnedCardLanguage> OwnedCardLanguages { get; set; }
    public DbSet<WantedCard> WantedCards { get; set; }
    public DbSet<FavoriteSet> FavoriteSets { get; set; }
    public DbSet<IgnoredSet> IgnoredSets { get; set; }
    public DbSet<CachedSet> CachedSets { get; set; }
    public DbSet<CachedCard> CachedCards { get; set; }
    public DbSet<CachedJpSet> CachedJpSets { get; set; }
    public DbSet<CachedJpCard> CachedJpCards { get; set; }
    public DbSet<ExcludedCard> ExcludedCards { get; set; }
    public DbSet<OwnedJpCard> OwnedJpCards { get; set; }
    public DbSet<WantedJpCard> WantedJpCards { get; set; }
    public DbSet<ExcludedJpCard> ExcludedJpCards { get; set; }
    public DbSet<Tag> Tags { get; set; }
    public DbSet<CardTag> CardTags { get; set; }
    public DbSet<CardJpTag> CardJpTags { get; set; }
    public DbSet<UnlockedAchievement> UnlockedAchievements { get; set; }
    public DbSet<Deck> Decks { get; set; }
    public DbSet<DeckCard> DeckCards { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<DeckCard>().HasKey(dc => new { dc.DeckId, dc.CardId });
        modelBuilder.Entity<OwnedCardLanguage>().HasKey(l => new { l.CardId, l.Language });
    }

    protected override void OnConfiguring(DbContextOptionsBuilder options)
    {
        var folder = AppPaths.DataFolder;
        Directory.CreateDirectory(folder);
        options.UseSqlite($"Data Source={Path.Combine(folder, "collection.db")}");
    }
}
