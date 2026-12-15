using System.Text.Json;
using TH6.Models;

namespace TH6.Storage;

public class LocalStorageService
{
    private readonly string _dataDir;
    private readonly string _outboxPath;
    private readonly string _productsPath;
    private readonly object _fileLock = new();

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public LocalStorageService(string clientId)
    {
        _dataDir = Path.Combine(AppContext.BaseDirectory, "LocalData", SanitizeFileName(clientId));
        Directory.CreateDirectory(_dataDir);

        _outboxPath = Path.Combine(_dataDir, "outbox.json");
        _productsPath = Path.Combine(_dataDir, "products.json");
    }

    public List<OutboxOperation> LoadOutbox()
    {
        lock (_fileLock)
        {
            if (!File.Exists(_outboxPath)) return [];
            try
            {
                var json = File.ReadAllText(_outboxPath);
                return JsonSerializer.Deserialize<List<OutboxOperation>>(json, JsonOpts) ?? [];
            }
            catch
            {
                return [];
            }
        }
    }

    public void EnqueueOutbox(OutboxOperation op)
    {
        lock (_fileLock)
        {
            var list = LoadOutbox();
            if (list.All(x => x.OpId != op.OpId))
            {
                list.Add(op);
                AtomicWrite(_outboxPath, JsonSerializer.Serialize(list, JsonOpts));
            }
        }
    }

    public void RemoveFromOutbox(string opId)
    {
        lock (_fileLock)
        {
            var list = LoadOutbox();
            var removed = list.RemoveAll(x => x.OpId == opId);
            if (removed > 0)
            {
                AtomicWrite(_outboxPath, JsonSerializer.Serialize(list, JsonOpts));
            }
        }
    }

    public void UpdateOutboxOperation(OutboxOperation updatedOp)
    {
        lock (_fileLock)
        {
            var list = LoadOutbox();
            var idx = list.FindIndex(x => x.OpId == updatedOp.OpId);
            if (idx >= 0)
            {
                list[idx] = updatedOp;
                AtomicWrite(_outboxPath, JsonSerializer.Serialize(list, JsonOpts));
            }
        }
    }

    public List<ProductItem> LoadProducts()
    {
        lock (_fileLock)
        {
            if (!File.Exists(_productsPath)) return [];
            try
            {
                var json = File.ReadAllText(_productsPath);
                return JsonSerializer.Deserialize<List<ProductItem>>(json, JsonOpts) ?? [];
            }
            catch
            {
                return [];
            }
        }
    }

    public void SaveProducts(List<ProductItem> products)
    {
        lock (_fileLock)
        {
            AtomicWrite(_productsPath, JsonSerializer.Serialize(products, JsonOpts));
        }
    }

    public void UpsertProduct(ProductItem item)
    {
        lock (_fileLock)
        {
            var list = LoadProducts();
            var idx = list.FindIndex(p => p.Sku.Equals(item.Sku, StringComparison.OrdinalIgnoreCase));
            if (idx >= 0)
                list[idx] = item;
            else
                list.Add(item);

            AtomicWrite(_productsPath, JsonSerializer.Serialize(list, JsonOpts));
        }
    }

    private static void AtomicWrite(string targetPath, string content)
    {
        var tempPath = targetPath + ".tmp";
        File.WriteAllText(tempPath, content);
        File.Move(tempPath, targetPath, overwrite: true);
    }

    private static string SanitizeFileName(string name)
    {
        foreach (var c in Path.GetInvalidFileNameChars())
            name = name.Replace(c, '_');
        return string.IsNullOrWhiteSpace(name) ? "default_client" : name;
    }
}