using Terraria;
using TerrariaApi.Server;
using TShockAPI;

namespace TerraStore;

[ApiVersion(2, 1)]
public class TerraStore : TerrariaPlugin
{
    public override string Name => "TerraStore";
    public override string Author => "Neoslyke";
    public override string Description => "A shop plugin for TShock";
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

        HandlePriceCheck(args);
    }

    private void HandlePriceCheck(CommandArgs args)
    {
        string itemQuery = string.Join(" ", args.Parameters);
        var storeItem = FindStoreItem(itemQuery);

        if (storeItem == null)
        {
            args.Player.SendErrorMessage("This item is not available in the store.");
            return;
        }

        var item = GetItemFromQuery(storeItem.Item);
        if (item == null)
        {
            args.Player.SendErrorMessage("This item is not available in the store.");
            return;
        }

        var price = ParsePrice(storeItem.Price);
        string priceDisplay = FormatPriceDisplay(price);

        args.Player.SendInfoMessage($"[i:{item.type}] {item.Name} = {priceDisplay}");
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

        var storeItem = FindStoreItem(itemQuery);
        if (storeItem == null)
        {
            args.Player.SendErrorMessage("This item is not available in the store.");
            return;
        }

        var item = GetItemFromQuery(storeItem.Item);
        if (item == null)
        {
            args.Player.SendErrorMessage("This item is not available in the store.");
            return;
        }

        var unitPrice = ParsePrice(storeItem.Price);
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
            int giveAmount = Math.Min(remaining, item.maxStack);
            args.Player.GiveItem(item.type, giveAmount);
            remaining -= giveAmount;
        }

        string totalPriceDisplay = FormatPriceDisplay(totalPrice);
        args.Player.SendSuccessMessage($"Purchased {amount}x [i:{item.type}] {item.Name} for {totalPriceDisplay}");
    }

    private StoreItem? FindStoreItem(string query)
    {
        foreach (var storeItem in _config.Items)
        {
            if (int.TryParse(query, out int queryId) && int.TryParse(storeItem.Item, out int itemId))
            {
                if (queryId == itemId)
                    return storeItem;
            }

            if (storeItem.Item.Equals(query, StringComparison.OrdinalIgnoreCase))
                return storeItem;

            var item = GetItemFromQuery(storeItem.Item);
            if (item != null && item.Name.Equals(query, StringComparison.OrdinalIgnoreCase))
                return storeItem;
        }
        return null;
    }

    private Item? GetItemFromQuery(string query)
    {
        Item item = new();

        if (int.TryParse(query, out int itemId))
        {
            if (itemId > 0 && itemId < Terraria.ID.ItemID.Count)
            {
                item.SetDefaults(itemId);
                return item;
            }
        }

        var items = TShock.Utils.GetItemByName(query);
        if (items.Count > 0)
        {
            item.SetDefaults(items[0].type);
            return item;
        }

        return null;
    }

    private CurrencyPrice ParsePrice(string priceStr)
    {
        var price = new CurrencyPrice();
        string current = "";

        foreach (char c in priceStr.ToLower())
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
        List<string> parts = new();

        if (price.Platinum > 0)
            parts.Add($"{price.Platinum}[i:74]");
        if (price.Gold > 0)
            parts.Add($"{price.Gold}[i:73]");
        if (price.Silver > 0)
            parts.Add($"{price.Silver}[i:72]");
        if (price.Copper > 0)
            parts.Add($"{price.Copper}[i:71]");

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

        for (int i = 0; i < 59; i++)
        {
            var item = player.TPlayer.inventory[i];
            if (item.type == 71) total += item.stack;
            else if (item.type == 72) total += item.stack * 100L;
            else if (item.type == 73) total += item.stack * 10000L;
            else if (item.type == 74) total += item.stack * 1000000L;
        }

        return total;
    }

    private void RemoveMoney(TSPlayer player, CurrencyPrice price)
    {
        long toRemove = price.Platinum * 1000000L + price.Gold * 10000L + price.Silver * 100L + price.Copper;

        int[] coinTypes = { 74, 73, 72, 71 };
        long[] coinValues = { 1000000L, 10000L, 100L, 1L };

        for (int c = 0; c < 4 && toRemove > 0; c++)
        {
            for (int i = 0; i < 59 && toRemove > 0; i++)
            {
                var item = player.TPlayer.inventory[i];
                if (item.type == coinTypes[c])
                {
                    long itemValue = item.stack * coinValues[c];
                    if (itemValue <= toRemove)
                    {
                        toRemove -= itemValue;
                        item.stack = 0;
                        item.type = 0;
                    }
                    else
                    {
                        int coinsNeeded = (int)(toRemove / coinValues[c]);
                        if (coinsNeeded > 0)
                        {
                            item.stack -= coinsNeeded;
                            toRemove -= coinsNeeded * coinValues[c];
                        }
                        if (toRemove > 0 && item.stack > 0)
                        {
                            item.stack--;
                            long change = coinValues[c] - toRemove;
                            toRemove = 0;
                            GiveChange(player, change);
                        }
                    }
                    NetMessage.SendData((int)PacketTypes.PlayerSlot, -1, -1, null, player.Index, i);
                }
            }
        }
    }

    private void GiveChange(TSPlayer player, long change)
    {
        int platinum = (int)(change / 1000000);
        change %= 1000000;
        int gold = (int)(change / 10000);
        change %= 10000;
        int silver = (int)(change / 100);
        int copper = (int)(change % 100);

        if (platinum > 0) player.GiveItem(74, platinum);
        if (gold > 0) player.GiveItem(73, gold);
        if (silver > 0) player.GiveItem(72, silver);
        if (copper > 0) player.GiveItem(71, copper);
    }
}

public class CurrencyPrice
{
    public int Platinum { get; set; }
    public int Gold { get; set; }
    public int Silver { get; set; }
    public int Copper { get; set; }
}