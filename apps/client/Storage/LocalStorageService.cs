// =========================================================================
// [FILE 1/4 - CLIENT CORE] apps/client/Storage/LocalStorageService.cs
// VAI TRO: Quan ly thu muc Data\<BranchId>\ gom outbox.json, products.json va client.log.
// LUONG CHINH: lock (_fileLock) -> ghi .tmp -> File.Move ghi de nguyen tu (D7);
//              AppendLog ghi nhat ky lich su dong bo vao Data\<BranchId>\client.log.
// QUY UOC: products.json CHI luu nguyen ban ton tu Server (khong cong outbox vao day).
// =========================================================================
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Warehouse.Shared;

namespace Warehouse.Client.Storage
{
    public class LocalStorageService
    {
        private readonly string _dataDir;
        private readonly string _outboxPath;
        private readonly string _productsPath;
        private readonly string _logPath;
        private readonly object _fileLock = new();
        private readonly object _logLock = new();

        private static readonly Encoding Utf8NoBom = new UTF8Encoding(false);

        private static readonly JsonSerializerOptions JsonOpts = new()
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true
        };

        public LocalStorageService(string clientId, string? baseDirectory = null)
        {
            string root = string.IsNullOrWhiteSpace(baseDirectory)
                ? Path.Combine(AppContext.BaseDirectory, "Data")
                : baseDirectory;

            _dataDir = Path.Combine(root, SanitizeFileName(clientId));
            Directory.CreateDirectory(_dataDir);

            _outboxPath = Path.Combine(_dataDir, "outbox.json");
            _productsPath = Path.Combine(_dataDir, "products.json");
            _logPath = Path.Combine(_dataDir, "client.log");
        }

        public string DataDirectory => _dataDir;
        public string LogFilePath => _logPath;

        public void AppendLog(string message)
        {
            if (string.IsNullOrWhiteSpace(message)) return;
            lock (_logLock)
            {
                try
                {
                    Directory.CreateDirectory(_dataDir);
                    string line = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}{Environment.NewLine}";
                    using var fs = new FileStream(_logPath, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
                    using var sw = new StreamWriter(fs, Utf8NoBom);
                    sw.Write(line);
                }
                catch
                {
                    // Khong de loi ghi file log anh huong luong giao dien hay mang.
                }
            }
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
                int removed = list.RemoveAll(x => x.OpId == opId);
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
                int idx = list.FindIndex(x => x.OpId == updatedOp.OpId);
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

        // Chi luu nguyen ban danh sach server tra ve (SNAPSHOT) de tranh cong/tru 2 lan voi outbox.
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
                int idx = list.FindIndex(p => p.Sku.Equals(item.Sku, StringComparison.OrdinalIgnoreCase));
                if (idx >= 0)
                    list[idx] = item;
                else
                    list.Add(item);

                AtomicWrite(_productsPath, JsonSerializer.Serialize(list, JsonOpts));
            }
        }

        private static List<T> LoadJsonList<T>(string path)
        {
            string tmpPath = path + ".tmp";
            string? sourcePath = File.Exists(path) ? path : (File.Exists(tmpPath) ? tmpPath : null);
            if (sourcePath == null) return new List<T>();

            try
            {
                string json = File.ReadAllText(sourcePath, Utf8NoBom);
                return JsonSerializer.Deserialize<List<T>>(json, JsonOpts) ?? new List<T>();
            }
            catch
            {
                return new List<T>();
            }
        }

        // [HAM AtomicWrite: ghi file tam roi doi ten de] Neu tat app dot ngot giua chung thi ban cu van nguyen ven (D7).
        private static void AtomicWrite(string targetPath, string content)
        {
            string tempPath = targetPath + ".tmp";
            File.WriteAllText(tempPath, content, Utf8NoBom);
            File.Move(tempPath, targetPath, overwrite: true);
        }

        private static string SanitizeFileName(string name)
        {
            foreach (char c in Path.GetInvalidFileNameChars())
                name = name.Replace(c, '_');
            return string.IsNullOrWhiteSpace(name) ? "default_client" : name;
        }
    }
}
