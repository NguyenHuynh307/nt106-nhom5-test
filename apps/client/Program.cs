// =========================================================================
// [FILE 4/4 - CLIENT] apps/client/Program.cs — DIEM KHOI CHAY CHINH CLIENT
// LUONG CHINH: Khoi tao giao dien WinForms va noi thang TcpWarehouseClientService.
// =========================================================================
using System;
using System.Windows.Forms;
using Warehouse.Client.Forms;
using Warehouse.Client.Services;
using Warehouse.Shared;

namespace Warehouse.Client
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            ApplicationConfiguration.Initialize();

            IWarehouseClientService service = new TcpWarehouseClientService();
            Application.Run(new FrmMain(service));
        }
    }
}
