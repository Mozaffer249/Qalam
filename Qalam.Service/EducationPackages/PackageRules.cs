using Qalam.Data.DTOs.Packages;

namespace Qalam.Service.Packages;

public static class PackageRules
{
    public static PackagePriceDto Price(decimal original, decimal percentage)
    {
        var final = Math.Round(original * (1m - percentage / 100m), 2, MidpointRounding.AwayFromZero);
        return new(original, percentage, original - final, final);
    }

    public static IReadOnlyDictionary<int, decimal> Allocate(decimal total, IReadOnlyDictionary<int, decimal> weights)
    {
        var sum = weights.Values.Sum();
        var cents = total * 100m;
        var shares = weights.Select(x =>
        {
            var exact = cents * (sum > 0 ? x.Value / sum : 1m / weights.Count);
            return (Id: x.Key, Whole: decimal.Floor(exact), Fraction: exact - decimal.Floor(exact));
        }).OrderByDescending(x => x.Fraction).ThenBy(x => x.Id).ToList();
        var remaining = (int)(cents - shares.Sum(x => x.Whole));
        return shares.Select((x, i) => (x.Id, Amount: (x.Whole + (i < remaining ? 1 : 0)) / 100m))
            .ToDictionary(x => x.Id, x => x.Amount);
    }
}

public sealed class PackageException(string code) : Exception(code)
{
    public string Code { get; } = code;
}
