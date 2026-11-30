using System;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;

// The room two players share, however they met: through Unity's online sessions (a code
// from the internet, the game over Relay) or on a local network with no internet (LanRoom).
// The title screen and GameSession only ever see this.
public interface IRoom
{
    string Code { get; }
    bool IsHost { get; }
    int PlayerCount { get; }
    bool IsLan { get; }
    // Someone came or went.
    event Action Changed;
    // The room is gone (its host closed it, or this player was dropped).
    event Action Ended;
    // Leaves the room (the host closes it for both). The caller unhooks its handlers first.
    Task CloseAsync();
}

// A Unity Multiplayer session over Relay: needs the internet.
public sealed class OnlineRoom : IRoom
{
    private readonly ISession session;

    public string Code => session.Code;
    public bool IsHost => session.IsHost;
    public int PlayerCount => session.PlayerCount;
    public bool IsLan => false;
    public event Action Changed;
    public event Action Ended;

    private OnlineRoom(ISession session)
    {
        this.session = session;
        session.Changed += OnChanged;
        session.PlayerJoined += OnPlayer;
        session.PlayerHasLeft += OnPlayer;
        session.Deleted += OnEnded;
        session.RemovedFromSession += OnEnded;
    }

    // Signing in is the step that never finishes without the internet: it is given this long.
    public static async Task SignInAsync(int timeoutMilliseconds)
    {
        Task signIn = SignInAsync();
        if (await Task.WhenAny(signIn, Task.Delay(timeoutMilliseconds)) != signIn)
            throw new TimeoutException("Unity Services sign-in timed out (no internet?).");
        await signIn;
    }

    private static async Task SignInAsync()
    {
        await UnityServices.InitializeAsync();
        if (!AuthenticationService.Instance.IsSignedIn)
            await AuthenticationService.Instance.SignInAnonymouslyAsync();
    }

    public static async Task<OnlineRoom> CreateAsync()
    {
        PrepareNetwork();
        ISession created = await MultiplayerService.Instance.CreateSessionAsync(
            new SessionOptions { MaxPlayers = 2, IsPrivate = true }.WithRelayNetwork());
        return new OnlineRoom(created);
    }

    public static async Task<OnlineRoom> JoinAsync(string code)
    {
        PrepareNetwork();
        ISession joined = await MultiplayerService.Instance.JoinSessionByCodeAsync(code);
        return new OnlineRoom(joined);
    }

    // A LAN game earlier may have left its own settings on the shared NetworkManager.
    private static void PrepareNetwork()
    {
        NetworkManager manager = NetworkBootstrap.Ensure();
        manager.NetworkConfig.ConnectionApproval = false;
        manager.ConnectionApprovalCallback = null;
        manager.NetworkConfig.ConnectionData = Array.Empty<byte>();
    }

    public async Task CloseAsync()
    {
        session.Changed -= OnChanged;
        session.PlayerJoined -= OnPlayer;
        session.PlayerHasLeft -= OnPlayer;
        session.Deleted -= OnEnded;
        session.RemovedFromSession -= OnEnded;
        if (session.IsHost)
            await session.AsHost().DeleteAsync();
        else
            await session.LeaveAsync();
    }

    private void OnChanged() => Changed?.Invoke();
    private void OnPlayer(string _) => Changed?.Invoke();
    private void OnEnded() => Ended?.Invoke();
}
