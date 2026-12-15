using System.Text.Json;
using TH6.Models;

namespace TH6.Storage;

// [FILE 2/5] Storage/LocalStorageService.cs - Lưu bền vững outbox.json và products.json trên đĩa
// LUỒNG: UI / SyncClient -> lock + ghi .tmp rồi Move ghi đè -> giữ hàng chờ khi tắt nóng (D7)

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
            return LoadJsonList<OutboxOperation>(_outboxPath);
        }
    }

    public void EnqueueOutbox(OutboxOperation op)
    {
        lock (_fileLock)
        {
            var list = LoadJsonList<OutboxOperation>(_outboxPath);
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
            var list = LoadJsonList<OutboxOperation>(_outboxPath);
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
            var list = LoadJsonList<OutboxOperation>(_outboxPath);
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
            return LoadJsonList<ProductItem>(_productsPath);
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
            var list = LoadJsonList<ProductItem>(_productsPath);
            var idx = list.FindIndex(p => p.Sku.Equals(item.Sku, StringComparison.OrdinalIgnoreCase));
            if (idx >= 0)
                list[idx] = item;
            else
                list.Add(item);

            AtomicWrite(_productsPath, JsonSerializer.Serialize(list, JsonOpts));
        }
    }

    private static List<T> LoadJsonList<T>(string path)
    {
        var tmpPath = path + ".tmp";
        var sourcePath = File.Exists(path) ? path : (File.Exists(tmpPath) ? tmpPath : null);
        if (sourcePath == null) return [];

        try
        {
            var json = File.ReadAllText(sourcePath);
            return JsonSerializer.Deserialize<List<T>>(json, JsonOpts) ?? [];
        }
        catch
        {
            return [];
        }
    }

    // [HÀM AtomicWrite: ghi file tạm rồi đổi tên đè] Chết giữa chừng vẫn giữ bản cũ nguyên vẹn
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