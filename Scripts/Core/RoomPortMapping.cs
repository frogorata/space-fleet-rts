using Godot;
using System;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace SpaceFleet;

internal sealed class RoomPortMapping
{
    private static readonly SemaphoreSlim Router = new(1,1);
    private readonly CancellationTokenSource _closed = new();
    private readonly TaskCompletionSource<(string Endpoint,string Status)> _result = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public Task<(string Endpoint,string Status)> Result => _result.Task;

    public RoomPortMapping(int port)
    {
        _ = Task.Run(() => Map(port));
    }

    public void Close() => _closed.Cancel();

    private async Task Map(int port)
    {
        string localOnly = L.T("Роутер не открыл порт автоматически. Локальное приглашение доступно.");
        bool acquired = false;
        try
        {
            await Router.WaitAsync(_closed.Token).ConfigureAwait(false);
            acquired = true;
            using var upnp = new Upnp();
            if (upnp.Discover(1600) != (int)Upnp.UpnpResult.Success || _closed.IsCancellationRequested)
            { _result.TrySetResult(("",localOnly)); return; }
            string address = upnp.QueryExternalAddress();
            if (!IsPublicIPv4(address))
            { _result.TrySetResult(("",L.T("Роутер не сообщает публичный IPv4. Локальное приглашение доступно."))); return; }
            const int lease = 3600;
            if (upnp.AddPortMapping(port,port,"SpaceFleetRoom","UDP",lease) != (int)Upnp.UpnpResult.Success)
            { _result.TrySetResult(("",localOnly)); return; }

            _result.TrySetResult(($"{address}:{port}",L.T("Роутер принял проброс UDP. Доступность проверится при входе друга.")));
            // Retire this mapping before another room in this process can open it.
            try { await Task.Delay(TimeSpan.FromSeconds(lease),_closed.Token).ConfigureAwait(false); }
            catch (OperationCanceledException) { upnp.DeletePortMapping(port,"UDP"); }
        }
        catch (OperationCanceledException) { _result.TrySetResult(("",localOnly)); }
        catch (Exception error)
        {
            GD.PushWarning($"Room port mapping: {error.Message}");
            _result.TrySetResult(("",localOnly));
        }
        finally { if (acquired) Router.Release(); }
    }

    public static bool IsPublicIPv4(string address)
    {
        if (!IPAddress.TryParse(address,out var ip) || ip.AddressFamily != AddressFamily.InterNetwork) return false;
        var b = ip.GetAddressBytes();
        return b[0] is > 0 and < 224 and not (10 or 127) &&
            !(b[0] == 100 && b[1] is >= 64 and <= 127) &&
            !(b[0] == 169 && b[1] == 254) &&
            !(b[0] == 172 && b[1] is >= 16 and <= 31) &&
            !(b[0] == 192 && b[1] == 168) &&
            !(b[0] == 198 && b[1] is 18 or 19);
    }

    public static string LanAddress()
    {
        try
        {
            return NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                .Select(n => n.GetIPProperties())
                .OrderByDescending(p => p.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any)))
                .SelectMany(p => p.UnicastAddresses)
                .Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a.Address))
                .Select(a => a.Address.ToString())
                .FirstOrDefault() ?? "127.0.0.1";
        }
        catch (NetworkInformationException) { return "127.0.0.1"; }
    }
}
