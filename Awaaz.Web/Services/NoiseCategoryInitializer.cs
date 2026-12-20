using Awaaz.Web.Data;
using Awaaz.Web.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace Awaaz.Web.Services;

public sealed class NoiseCategoryInitializer(DbContextOptions<ApplicationDbContext> options)
{
    private static readonly (string Name, string Description)[] Defaults =
    [
        ("Vehicle Honking", "Repeated or excessive use of vehicle horns."),
        ("Loudspeaker", "Amplified music, announcements or other loudspeaker noise."),
        ("Construction", "Drilling, demolition and construction machinery."),
        ("Generator", "Noise from generators or backup power equipment."),
        ("Other", "Other sources of noise pollution.")
    ];

    public async Task EnsureAsync(CancellationToken cancellationToken = default)
    {
        await using var db = new ApplicationDbContext(options);
        await db.Database.CreateExecutionStrategy().ExecuteAsync(async token =>
        {
            // A retried transaction must re-read the committed state, including a possible prior commit.
            db.ChangeTracker.Clear();
            await using var transaction = db.Database.IsRelational()
                ? await db.Database.BeginTransactionAsync(token) : null;
            // There is no unique name index. Serialize the read/insert across App Service instances.
            var query = db.Database.IsSqlServer()
                ? db.NoiseCategories.FromSqlRaw("SELECT * FROM [NoiseCategories] WITH (UPDLOCK, HOLDLOCK)")
                : db.NoiseCategories.AsQueryable();
            var categories = await query.OrderByDescending(c => c.IsActive).ThenBy(c => c.Id).ToListAsync(token);
            foreach (var (name, description) in Defaults)
            {
                var match = categories.FirstOrDefault(c => string.Equals(c.Name.Trim(), name, StringComparison.OrdinalIgnoreCase));
                if (match is null)
                    db.NoiseCategories.Add(new NoiseCategory { Id = Guid.NewGuid(), Name = name, Description = description });
                else if (!match.IsActive)
                    match.IsActive = true;
            }
            await db.SaveChangesAsync(token);
            if (transaction is not null) await transaction.CommitAsync(token);
        }, cancellationToken);
    }
}
