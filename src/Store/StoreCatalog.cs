namespace NoBoneDeal.Store;

public sealed record StoreItem(string DisplayName, string Barcode, int Price);

public static class StoreCatalog
{
    public static readonly StoreItem[] Items = //everything is free for now
    {
        new("Snub",    "minecart.NoBigDealPack.Spawnable.Snub", 0),
        new("Hardball", "minecart.NoBigDealPack.Spawnable.Hardball", 0),
        new("PK Pitch", "minecart.NoBigDealPack.Spawnable.PKPitch", 0),
        new("Coffie", "minecart.NoBigDealPack.Spawnable.Coffee", 0),
        new("Greanade","minecart.NoBigDealPack.Spawnable.Grenade", 0),
    };
}