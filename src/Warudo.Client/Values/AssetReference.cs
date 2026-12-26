namespace Warudo.Client.Values;

/// <summary>The asset a data input refers to. The default value refers to none.</summary>
/// <param name="Id">The asset's id, or an empty one for none.</param>
/// <param name="Name">The asset's name, which Warudo tells and does not need.</param>
public readonly record struct AssetReference(Guid Id, string? Name = null)
{
    /// <summary>Gets a value indicating whether it refers to no asset.</summary>
    public bool IsNone => Id == Guid.Empty;

    /// <summary>Refers to an asset.</summary>
    /// <param name="asset">The asset, or null for none.</param>
    public static implicit operator AssetReference(WarudoAsset? asset) => FromWarudoAsset(asset);

    /// <summary>Refers to an asset.</summary>
    /// <param name="asset">The asset, or null for none.</param>
    /// <returns>The reference.</returns>
    public static AssetReference FromWarudoAsset(WarudoAsset? asset) =>
        new(asset?.Id ?? Guid.Empty);
}
