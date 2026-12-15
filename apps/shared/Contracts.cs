// =========================================================================
// [FILE 1/2 - SHARED] apps/shared/Contracts.cs — HOP DONG DU LIEU & GIAO TIEP
// LUONG CHINH: Dinh nghia cac kieu ban ghi dung chung giua UI, ClientCore va Server.
// =========================================================================
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Warehouse.Shared
{
    public enum ConnectionStateKind
    {
        Offline,
        Connecting,
        Online,
        Syncing
    }

    public enum OperationKind
    {
        AdjustStock,
        RenameItem
    }

    public enum ConflictResolutionChoice
    {
        KeepServer,
        KeepLocal,
        CustomName
    }

    public record ActionResult(bool Success, string Message);

    public record InventoryItem(
        string Sku,
        string Name,
        int Quantity,
        int Version,
        string UpdatedAt
    );

    // Dung OpId (GUID) de chong nhan trung phieu va Delta (+/-) de cong don dung khi nhieu chi nhanh cung ban.
    public record StockOperation(
        string OpId,
        string BranchId,
        string Sku,
        OperationKind Kind,
        int Delta,
        string? NewName,
        int BaseVersion,
        string CreatedAt
    );

    public record ConflictInfo(
        string OpId,
        string Sku,
        string LocalName,
        int LocalVersion,
        string ServerName,
        int ServerVersion,
        string DetectedAt
    );

    public record ConflictResolutionRequest(
        string OpId,
        string BranchId,
        string Sku,
        ConflictResolutionChoice Choice,
        string FinalName,
        int ExpectedServerVersion
    );

    // Nhat Minh cai dat interface nay trong apps/client/ (nhanh feat/client).
    public interface IWarehouseClientService
    {
        ConnectionStateKind ConnectionState { get; }
        string BranchId { get; }
        int PendingQueueCount { get; }
        bool IsPreviewMode { get; }

        event Action<ConnectionStateKind, string>? OnConnectionStateChanged;
        event Action<IReadOnlyList<InventoryItem>>? OnInventorySnapshot;
        event Action<InventoryItem>? OnItemUpdated;
        event Action<int>? OnPendingCountChanged;
        event Action<ConflictInfo>? OnConflictDetected;
        event Action<string>? OnLog;

        Task<ActionResult> ConnectAsync(string host, int port, string branchId);
        Task DisconnectAsync();
        Task<ActionResult> RequestFullSyncAsync();
        Task<ActionResult> SubmitAdjustStockAsync(string sku, int delta);
        Task<ActionResult> SubmitRenameAsync(string sku, string newName, int baseVersion);
        Task<ActionResult> ResolveConflictAsync(ConflictInfo conflict, ConflictResolutionChoice choice, string? customName = null);
        Task LoadLocalStateOnStartupAsync(string branchId);
    }

    // Hoang Anh co the dung interface nay cho controller trong apps/server/ (nhanh feat/server).
    public interface IWarehouseServerController
    {
        bool IsRunning { get; }
        string ListenEndpoint { get; }
        event Action<string>? OnLog;

        Task StartAsync(int port);
        Task StopAsync();
    }
}
