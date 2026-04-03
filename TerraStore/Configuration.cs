using Newtonsoft.Json;

namespace TerraStore;

public class Configuration
{
    public string PriceFormatHelp { get; set; } = "Price format: 1p = 1 platinum, 1g = 1 gold, 1s = 1 silver, 1c = 1 copper. Example: 1p1g1s1c = 1 platinum 1 gold 1 silver 1 copper";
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
                new StoreItem { Item = "Copper Sword", Price = "1s" },
                new StoreItem { Item = "Iron Sword", Price = "5s" },
                new StoreItem { Item = "Gold Sword", Price = "1g" },
                new StoreItem { Item = "Dirt Block", Price = "1c" },
                new StoreItem { Item = "3", Price = "2g50s" }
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
    public string Item { get; set; } = "";
    public string Price { get; set; } = "1c";
}