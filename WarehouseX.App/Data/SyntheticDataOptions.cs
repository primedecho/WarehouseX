namespace WarehouseX.App.Data;

public sealed class SyntheticDataOptions
{
    public const int BaselineProductCount = 20_000;
    public const int BaselineOrderCount = 200_000;
    public const int BaselineSeed = 20261227;

    public int ProductCount { get; init; } = BaselineProductCount;

    public int OrderCount { get; init; } = BaselineOrderCount;

    public int Seed { get; init; } = BaselineSeed;

    public static SyntheticDataOptions Baseline { get; } = new();
}
