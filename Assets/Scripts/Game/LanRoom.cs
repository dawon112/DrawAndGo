using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

// A room on the local network, for the exhibition PCs that are joined by a LAN cable and have
// no internet. Haru's PC hosts the game itself and keeps calling out its 4-digit code on the
// network; Dudu's PC listens for that code, finds the host's address from it and connects
// straight there. Nothing leaves the local network.
//
// Used when the room code is 4 digits, when the internet is not there to make an online room,
// or always when the game is started with -lan or a "lan.txt" file sits next to the .exe.
public sealed class LanRoom : IRoom
{
    public const ushort GamePort = 7787;
    public const ushort DiscoveryPort = 47787;
    private const string BeaconTag = "FollowMyLine-LAN/1";
    private const float BeaconInterval = 0.4f;
    private const float FindTimeout = 5f;
    private const float ConnectTimeout = 8f;

    private readonly NetworkManager manager;
    private UdpClient beacon;
    private bool closed;
    private bool ended;

    public string Code { get; }
    public bool IsHost { get; }
    public bool IsLan => true;
    public event Action Changed;
    public event Action Ended;

    public int PlayerCount
    {
        get
        {
            if (closed || manager == null || !manager.IsListening) return 1;
            if (IsHost) return manager.ConnectedClientsIds.Count;
            return manager.IsConnectedClient ? 2 : 1;
        }
    }

    // Set up the exhibition PCs to skip the internet entirely.
    public static bool Forced
    {
        get
        {
            foreach (string arg in Environment.GetCommandLineArgs())
                if (string.Equals(arg, "-lan", StringComparison.OrdinalIgnoreCase)) return true;
            try
            {
                string folder = Path.GetDirectoryName(Application.dataPath);
                return folder != null && File.Exists(Path.Combine(folder, "lan.txt"));
            }
            catch (Exception)
            {
                return false;
            }
        }
    }

    // Online codes are 6 letters and digits; a LAN room's is 4 digits.
    public static bool IsLanCode(string code)
    {
        if (code == null || code.Length != 4) return false;
        foreach (char c in code) if (c < '0' || c > '9') return false;
        return true;
    }

    private LanRoom(NetworkManager manager, string code, bool isHost)
    {
        this.manager = manager;
        Code = code;
        IsHost = isHost;
    }

    // ---- Haru's PC ------------------------------------------------------------------------------

    public static LanRoom Host()
    {
        NetworkManager manager = NetworkBootstrap.Ensure();
        UnityTransport transport = (UnityTransport)manager.NetworkConfig.NetworkTransport;
        // Listens on every network card: whichever one the LAN cable is in.
        transport.SetConnectionData(true, "127.0.0.1", GamePort, "0.0.0.0");
        string code = UnityEngine.Random.Range(1000, 10000).ToString();
        LanRoom room = new LanRoom(manager, code, true);
        manager.NetworkConfig.ConnectionApproval = true;
        manager.NetworkConfig.ConnectionData = Encoding.UTF8.GetBytes(code);
        manager.ConnectionApprovalCallback = room.Approve;
        room.Hook();
        if (!manager.StartHost())
        {
            room.Unhook();
            Reset(manager);
            throw new InvalidOperationException($"LAN host could not start (is port {GamePort} in use?).");
        }
        room.StartBeacon();
        Debug.Log($"LAN room {code} hosted on port {GamePort}.");
        return room;
    }

    // Only someone who knows the code, and only one of them.
    private void Approve(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
    {
        response.CreatePlayerObject = false;
        if (request.ClientNetworkId == NetworkManager.ServerClientId)
        {
            response.Approved = true;
            return;
        }
        string code = request.Payload != null ? Encoding.UTF8.GetString(request.Payload) : string.Empty;
        if (code != Code)
        {
            response.Approved = false;
            response.Reason = "방 코드가 맞지 않아요.";
        }
        else if (manager.ConnectedClientsIds.Count >= 2)
        {
            response.Approved = false;
            response.Reason = "방이 가득 찼어요.";
        }
        else response.Approved = true;
    }

    private async void StartBeacon()
    {
        try
        {
            beacon = new UdpClient { EnableBroadcast = true };
            byte[] message = Encoding.UTF8.GetBytes($"{BeaconTag}|{Code}|{GamePort}");
            while (!closed)
            {
                foreach (IPAddress address in BroadcastAddresses())
                {
                    try { beacon.Send(message, message.Length, new IPEndPoint(address, DiscoveryPort)); }
                    catch (Exception) { }
                }
                await Task.Delay(TimeSpan.FromSeconds(BeaconInterval));
            }
        }
        catch (Exception e)
        {
            if (!closed) Debug.LogException(e);
        }
    }

    // Every network card's own broadcast address (a LAN cable without a router may be the
    // only one, or one of several), the general one, and this PC itself (two copies on one PC).
    private static List<IPAddress> BroadcastAddresses()
    {
        var addresses = new List<IPAddress> { IPAddress.Broadcast, IPAddress.Loopback };
        try
        {
            foreach (NetworkInterface card in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (card.OperationalStatus != OperationalStatus.Up ||
                    card.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                foreach (UnicastIPAddressInformation unicast in card.GetIPProperties().UnicastAddresses)
                {
                    if (unicast.Address.AddressFamily != AddressFamily.InterNetwork || unicast.IPv4Mask == null) continue;
                    byte[] address = unicast.Address.GetAddressBytes();
                    byte[] mask = unicast.IPv4Mask.GetAddressBytes();
                    if (mask.Length != 4) continue;
                    for (int i = 0; i < 4; i++) address[i] = (byte)(address[i] | ~mask[i]);
                    IPAddress broadcast = new IPAddress(address);
                    if (!addresses.Contains(broadcast)) addresses.Add(broadcast);
                }
            }
        }
        catch (Exception)
        {
            // Without the card list the general broadcast still reaches a single LAN.
        }
        return addresses;
    }

    // ---- Dudu's PC ------------------------------------------------------------------------------

    public static async Task<LanRoom> JoinAsync(string code)
    {
        IPAddress host = await FindHostAsync(code);
        if (host == null)
            throw new LanJoinException("같은 네트워크에서 방을 찾지 못했어요.\n코드와 LAN 연결을 확인해 주세요.");

        NetworkManager manager = NetworkBootstrap.Ensure();
        UnityTransport transport = (UnityTransport)manager.NetworkConfig.NetworkTransport;
        transport.SetConnectionData(true, host.ToString(), GamePort);
        manager.NetworkConfig.ConnectionApproval = true;
        manager.NetworkConfig.ConnectionData = Encoding.UTF8.GetBytes(code);
        manager.ConnectionApprovalCallback = null;
        LanRoom room = new LanRoom(manager, code, false);
        if (!manager.StartClient())
        {
            Reset(manager);
            throw new LanJoinException("연결을 시작하지 못했어요.");
        }
        Debug.Log($"LAN room {code}: connecting to {host}:{GamePort}.");

        float deadline = Time.realtimeSinceStartup + ConnectTimeout;
        while (!manager.IsConnectedClient)
        {
            bool failed = !manager.IsListening && !manager.ShutdownInProgress;
            if (failed || Time.realtimeSinceStartup > deadline)
            {
                string reason = manager.DisconnectReason;
                if (manager.IsListening) manager.Shutdown();
                Reset(manager);
                throw new LanJoinException(!string.IsNullOrEmpty(reason) ? reason
                    : "방장 컴퓨터와 연결하지 못했어요.\n방화벽에서 게임을 허용했는지 확인해 주세요.");
            }
            await Task.Delay(100);
        }
        room.Hook();
        return room;
    }

    // Listens for the host calling out this code; its address is where the call came from.
    private static async Task<IPAddress> FindHostAsync(string code)
    {
        UdpClient listener = null;
        try
        {
            listener = new UdpClient { ExclusiveAddressUse = false };
            listener.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            listener.Client.Bind(new IPEndPoint(IPAddress.Any, DiscoveryPort));
            float deadline = Time.realtimeSinceStartup + FindTimeout;
            while (true)
            {
                float left = deadline - Time.realtimeSinceStartup;
                if (left <= 0f) return null;
                Task<UdpReceiveResult> receive = listener.ReceiveAsync();
                if (await Task.WhenAny(receive, Task.Delay(TimeSpan.FromSeconds(left))) != receive)
                {
                    // Closing the socket ends the wait; its error is expected and dropped.
                    _ = receive.ContinueWith(t => _ = t.Exception, TaskContinuationOptions.OnlyOnFaulted);
                    return null;
                }
                UdpReceiveResult result = await receive;
                string[] parts = Encoding.UTF8.GetString(result.Buffer).Split('|');
                if (parts.Length >= 2 && parts[0] == BeaconTag && parts[1] == code)
                    return result.RemoteEndPoint.Address;
            }
        }
        finally
        {
            listener?.Close();
        }
    }

    // ---- Both -----------------------------------------------------------------------------------

    private void Hook()
    {
        manager.OnClientConnectedCallback += OnConnected;
        manager.OnClientDisconnectCallback += OnDisconnected;
        manager.OnTransportFailure += OnTransportFailure;
    }

    private void Unhook()
    {
        manager.OnClientConnectedCallback -= OnConnected;
        manager.OnClientDisconnectCallback -= OnDisconnected;
        manager.OnTransportFailure -= OnTransportFailure;
    }

    private void OnConnected(ulong _) => Changed?.Invoke();

    private void OnDisconnected(ulong clientId)
    {
        // The host sees its friend go; the friend sees the room go.
        if (IsHost && clientId != NetworkManager.ServerClientId) Changed?.Invoke();
        else End();
    }

    private void OnTransportFailure() => End();

    private void End()
    {
        if (closed || ended) return;
        ended = true;
        Ended?.Invoke();
    }

    public Task CloseAsync()
    {
        if (closed) return Task.CompletedTask;
        closed = true;
        Unhook();
        beacon?.Close();
        beacon = null;
        if (manager != null && manager.IsListening) manager.Shutdown();
        Reset(manager);
        return Task.CompletedTask;
    }

    // An online room later must not inherit the LAN's approval check.
    private static void Reset(NetworkManager manager)
    {
        if (manager == null) return;
        manager.ConnectionApprovalCallback = null;
        manager.NetworkConfig.ConnectionApproval = false;
        manager.NetworkConfig.ConnectionData = Array.Empty<byte>();
    }
}

// A LAN join that failed for a reason the player can act on; its message is shown as it is.
public sealed class LanJoinException : Exception
{
    public LanJoinException(string message) : base(message) { }
}
