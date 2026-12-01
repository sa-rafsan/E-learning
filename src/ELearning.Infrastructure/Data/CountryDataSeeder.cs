using System.Globalization;
using ELearning.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ELearning.Infrastructure.Data;

public static class CountryDataSeeder
{
    public static async Task SeedAsync(ApplicationDbContext dbContext, CancellationToken cancellationToken = default)
    {
        if (await dbContext.Countries.AnyAsync(cancellationToken))
        {
            return;
        }

        var countries = CultureInfo.GetCultures(CultureTypes.SpecificCultures)
            .Select(c =>
            {
                try
                {
                    return new RegionInfo(c.Name);
                }
                catch
                {
                    return null;
                }
            })
            .Where(r => r is not null && r.TwoLetterISORegionName.Length == 2)
            .GroupBy(r => r!.TwoLetterISORegionName.ToUpperInvariant())
            .Select(g =>
            {
                var region = g.First()!;
                return new Country
                {
                    Code = region.TwoLetterISORegionName.ToUpperInvariant(),
                    Name = region.EnglishName,
                    IsActive = true
                };
            })
            .GroupBy(c => c.Name)
            .Select(g => g.First())
            .OrderBy(c => c.Name)
            .ToList();

        await dbContext.Countries.AddRangeAsync(countries, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
