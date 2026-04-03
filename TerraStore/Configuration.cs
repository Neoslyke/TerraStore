using Newtonsoft.Json;

namespace TerraStore;

public class Configuration
{
    public string PriceFormatHelp { get; set; } = "Price format: 1p = 1 platinum, 1g = 1 gold, 1s = 1 silver, 1c = 1 copper. Example: 1p1g1s1c = 1 platinum 1 gold 1 silver 1 copper";
    public string ItemFormatHelp { get; set; } = "Item format: ItemId = Terraria item ID number, ItemName = name for display and searching (case-insensitive)";
    public List<StoreItem> Items { get; set; } = new();

    public static Configuration Load(string path)
    {
        if (File.Exists(path))
        {
            string json = File.ReadAllText(path);
            return JsonConvert.DeserializeObject<Configuration>(json) ?? CreateDefault(path);
        }
        return CreateDefault(path);
    }

    private static Configuration CreateDefault(string path)
    {
        var config = new Configuration
        {
            Items = new List<StoreItem>
            {
                new StoreItem { ItemId = 3508, ItemName = "Copper Broadsword", Price = "1s" },
                new StoreItem { ItemId = 4, ItemName = "Iron Broadsword", Price = "5s" },
                new StoreItem { ItemId = 3520, ItemName = "Gold Broadsword", Price = "1g" },
                new StoreItem { ItemId = 2, ItemName = "Dirt Block", Price = "1c" },
                new StoreItem { ItemId = 29, ItemName = "Life Crystal", Price = "1p" }
            }
        };

        string json = JsonConvert.SerializeObject(config, Formatting.Indented);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, json);
        return config;
    }
}

public class StoreItem
{
    public int ItemId { get; set; }
    public string ItemName { get; set; } = "";
    public string Price { get; set; } = "1c";
}