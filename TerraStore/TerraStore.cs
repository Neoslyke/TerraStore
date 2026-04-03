using Terraria;
using Terraria.ID;
using TerrariaApi.Server;
using TShockAPI;

namespace TerraStore;

[ApiVersion(2, 1)]
public class TerraStore : TerrariaPlugin
{
    public override string Name => "TerraStore";
    public override string Author => "Neoslyke";
    public override string Description => "A shop plugin for TShock using vanilla coin";
    public override Version Version => new(2, 1, 0);

    private Configuration _config = null!;
    private readonly string _configPath = Path.Combine(TShock.SavePath, "TerraStore.json");

    public TerraStore(Main game) : base(game)
    {
    }

    public override void Initialize()
    {
        _config = Configuration.Load(_configPath);
        Commands.ChatCommands.Add(new Command("terrastore.use", StoreCommand, "ts"));
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Commands.ChatCommands.RemoveAll(c => c.CommandDelegate == StoreCommand);
        }
        base.Dispose(disposing);
    }

    private void StoreCommand(CommandArgs args)
    {
        if (args.Parameters.Count == 0)
        {
            args.Player.SendErrorMessage("Usage: /ts <itemname/itemid> or /ts buy <itemname/itemid> [amount]");
            return;
        }

        if (args.Parameters[0].Equals("buy", StringComparison.OrdinalIgnoreCase))
        {
            HandleBuy(args);
            return;
        }

        if (args.Parameters[0].Equals("reload", StringComparison.OrdinalIgnoreCase))
        {
            if (args.Player.HasPermission("terrastore.reload"))
            {
                _config = Configuration.Load(_configPath);
                args.Player.SendSuccessMessage("TerraStore configuration reloaded.");
            }
            else
            {
                args.Player.SendErrorMessage("You don't have permission to reload.");
            }
            return;
        }

        HandlePriceCheck(args);
    }

    private void HandlePriceCheck(CommandArgs args)
    {
        string itemQuery = string.Join(" ", args.Parameters);
        var results = FindStoreItems(itemQuery);

        if (results.Count == 0)
        {
            args.Player.SendErrorMessage("No items found matching your search.");
            return;
        }

        foreach (var result in results)
        {
            var price = ParsePrice(result.StoreItem.Price);
            string priceDisplay = FormatPriceDisplay(price);
            args.Player.SendInfoMessage($"[i:{result.ItemId}] {result.ItemId}, {result.ItemName} = {priceDisplay}");
        }

        if (results.Count > 1)
        {
            args.Player.SendInfoMessage($"Found {results.Count} items. Use /ts buy <itemid> to purchase.");
        }
    }

    private void HandleBuy(CommandArgs args)
    {
        if (args.Parameters.Count < 2)
        {
            args.Player.SendErrorMessage("Usage: /ts buy <itemname/itemid> [amount]");
            return;
        }

        int amount = 1;
        List<string> itemParts = new();

        for (int i = 1; i < args.Parameters.Count; i++)
        {
            if (i == args.Parameters.Count - 1 && int.TryParse(args.Parameters[i], out int parsedAmount) && parsedAmount > 0)
            {
                if (args.Parameters.Count > 2)
                {
                    amount = parsedAmount;
                    continue;
                }
            }
            itemParts.Add(args.Parameters[i]);
        }

        string itemQuery = string.Join(" ", itemParts);

        if (string.IsNullOrWhiteSpace(itemQuery))
        {
            args.Player.SendErrorMessage("Usage: /ts buy <itemname/itemid> [amount]");
            return;
        }

        var result = FindExactStoreItem(itemQuery);
        if (result == null)
        {
            var partialResults = FindStoreItems(itemQuery);
            if (partialResults.Count == 0)
            {
                args.Player.SendErrorMessage("This item is not available in the store.");
            }
            else if (partialResults.Count == 1)
            {
                result = partialResults[0];
            }
            else
            {
                args.Player.SendErrorMessage($"Multiple items found ({partialResults.Count}). Please use item ID:");
                foreach (var item in partialResults)
                {
                    var price = ParsePrice(item.StoreItem.Price);
                    string priceDisplay = FormatPriceDisplay(price);
                    args.Player.SendInfoMessage($"[i:{item.ItemId}] {item.ItemId}, {item.ItemName} = {priceDisplay}");
                }
                return;
            }
        }

        if (result == null)
            return;

        var unitPrice = ParsePrice(result.Value.StoreItem.Price);
        long totalCopper = (unitPrice.Platinum * 1000000L + unitPrice.Gold * 10000L + unitPrice.Silver * 100L + unitPrice.Copper) * amount;

        var totalPrice = new CurrencyPrice
        {
            Platinum = (int)(totalCopper / 1000000),
            Gold = (int)((totalCopper % 1000000) / 10000),
            Silver = (int)((totalCopper % 10000) / 100),
            Copper = (int)(totalCopper % 100)
        };

        if (!HasEnoughMoney(args.Player, totalPrice))
        {
            string priceDisplay = FormatPriceDisplay(totalPrice);
            args.Player.SendErrorMessage($"You don't have enough coins. Total cost: {priceDisplay}");
            return;
        }

        RemoveMoney(args.Player, totalPrice);

        int remaining = amount;
        while (remaining > 0)
        {
            int giveAmount = Math.Min(remaining, 9999);
            args.Player.GiveItem(result.Value.ItemId, giveAmount);
            remaining -= giveAmount;
        }

        string totalPriceDisplay = FormatPriceDisplay(totalPrice);
        args.Player.SendSuccessMessage($"Purchased {amount}x [i:{result.Value.ItemId}] {result.Value.ItemName} for {totalPriceDisplay}");
    }

    private StoreItemResult? FindExactStoreItem(string query)
    {
        string queryLower = query.ToLowerInvariant();

        foreach (var storeItem in _config.Items)
        {
            if (int.TryParse(query, out int queryId))
            {
                if (storeItem.ItemId == queryId)
                {
                    return new StoreItemResult(storeItem, storeItem.ItemId, storeItem.ItemName);
                }
            }

            if (storeItem.ItemName.ToLowerInvariant() == queryLower)
            {
                return new StoreItemResult(storeItem, storeItem.ItemId, storeItem.ItemName);
            }
        }

        return null;
    }

    private List<StoreItemResult> FindStoreItems(string query)
    {
        var results = new List<StoreItemResult>();
        string queryLower = query.ToLowerInvariant();

        foreach (var storeItem in _config.Items)
        {
            if (int.TryParse(query, out int queryId))
            {
                if (storeItem.ItemId == queryId)
                {
                    results.Add(new StoreItemResult(storeItem, storeItem.ItemId, storeItem.ItemName));
                    continue;
                }
            }

            if (storeItem.ItemName.ToLowerInvariant().Contains(queryLower))
            {
                results.Add(new StoreItemResult(storeItem, storeItem.ItemId, storeItem.ItemName));
            }
        }

        return results;
    }

    private CurrencyPrice ParsePrice(string priceStr)
    {
        var price = new CurrencyPrice();
        string current = "";

        foreach (char c in priceStr.ToLowerInvariant())
        {
            if (char.IsDigit(c))
            {
                current += c;
            }
            else if (c == 'p' && current.Length > 0)
            {
                price.Platinum = int.Parse(current);
                current = "";
            }
            else if (c == 'g' && current.Length > 0)
            {
                price.Gold = int.Parse(current);
                current = "";
            }
            else if (c == 's' && current.Length > 0)
            {
                price.Silver = int.Parse(current);
                current = "";
            }
            else if (c == 'c' && current.Length > 0)
            {
                price.Copper = int.Parse(current);
                current = "";
            }
        }

        return price;
    }

    private string FormatPriceDisplay(CurrencyPrice price)
    {
        var parts = new List<string>();

        if (price.Platinum > 0)
            parts.Add($"{price.Platinum}[i:{ItemID.PlatinumCoin}]");
        if (price.Gold > 0)
            parts.Add($"{price.Gold}[i:{ItemID.GoldCoin}]");
        if (price.Silver > 0)
            parts.Add($"{price.Silver}[i:{ItemID.SilverCoin}]");
        if (price.Copper > 0)
            parts.Add($"{price.Copper}[i:{ItemID.CopperCoin}]");

        return parts.Count > 0 ? string.Join(" ", parts) : "Free";
    }

    private bool HasEnoughMoney(TSPlayer player, CurrencyPrice price)
    {
        long required = price.Platinum * 1000000L + price.Gold * 10000L + price.Silver * 100L + price.Copper;
        long playerMoney = CountPlayerMoney(player);
        return playerMoney >= required;
    }

    private long CountPlayerMoney(TSPlayer player)
    {
        long total = 0;

        for (int i = 0; i < 54; i++)
        {
            var item = player.TPlayer.inventory[i];
            total += item.type switch
            {
                ItemID.CopperCoin => item.stack,
                ItemID.SilverCoin => item.stack * 100L,
                ItemID.GoldCoin => item.stack * 10000L,
                ItemID.PlatinumCoin => item.stack * 1000000L,
                _ => 0
            };
        }

        return total;
    }

    private void RemoveMoney(TSPlayer player, CurrencyPrice price)
    {
        int totalCopper = price.Platinum * 1000000 + price.Gold * 10000 + price.Silver * 100 + price.Copper;
        player.TPlayer.BuyItem(totalCopper);

        for (int i = 0; i < 54; i++)
        {
            NetMessage.SendData((int)PacketTypes.PlayerSlot, -1, -1, null, player.Index, i);
        }
    }
}

public readonly struct StoreItemResult
{
    public StoreItem StoreItem { get; }
    public int ItemId { get; }
    public string ItemName { get; }

    public StoreItemResult(StoreItem storeItem, int itemId, string itemName)
    {
        StoreItem = storeItem;
        ItemId = itemId;
        ItemName = itemName;
    }
}

public class CurrencyPrice
{
    public int Platinum { get; set; }
    public int Gold { get; set; }
    public int Silver { get; set; }
    public int Copper { get; set; }
}