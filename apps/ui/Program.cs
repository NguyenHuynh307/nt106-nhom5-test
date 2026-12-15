// =========================================================================
// [FILE 5/5 - UI] apps/ui/Program.cs — DIEM KHOI CHAY GIAO DIEN CHI NHANH
// LUONG CHINH: Khi ghep nhom (Giai doan 3), thay UiPreviewClientService bang
//              service TCP that cua Nhat Minh trong apps/client/.
// =========================================================================
using System;
using System.Windows.Forms;
using Warehouse.DesktopUI.Forms;
using Warehouse.DesktopUI.Services;
using Warehouse.Shared;

namespace Warehouse.DesktopUI
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            ApplicationConfiguration.Initialize();

            // Diem doi nhanh khi rap code: thay UiPreviewClientService bang TcpWarehouseClientService cua Nhat Minh.
            IWarehouseClientService service = new UiPreviewClientService();

            Application.Run(new FrmMain(service));
        }
    }
}
