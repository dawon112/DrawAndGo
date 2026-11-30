using System;
using System.Collections;
using System.Threading.Tasks;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class RoomSessionUI : MonoBehaviour
{
    [Header("Panels")]
    [SerializeField] private GameObject roomSelectPanel;
    [SerializeField] private GameObject hostRoomPanel;
    [SerializeField] private GameObject joinRoomPanel;
    [SerializeField] private GameObject rolePanel;

    [Header("Buttons")]
    [SerializeField] private Button createRoomButton;
    [SerializeField] private Button openJoinButton;
    [SerializeField] private Button confirmJoinButton;
    [SerializeField] private Button hostCloseButton;
    [SerializeField] private Button joinCloseButton;
    [SerializeField] private Button quitButton;

    [Header("Room")]
    [SerializeField] private TMP_Text roomCodeText;
    [SerializeField] private TMP_Text hostGuideText;
    [SerializeField] private TMP_InputField roomCodeInput;
    [SerializeField] private TMP_Text joinGuideText;

    [Header("Roles")]
    [SerializeField] private TMP_Text friendNameText;
    [SerializeField] private TMP_Text myNameText;
    [SerializeField] private TMP_Text connectionText;
    [SerializeField] private Image friendIcon;
    [SerializeField] private Image myIcon;
    [SerializeField] private Sprite haruIcon;
    [SerializeField] private Sprite duduIcon;

    private IRoom session;
    // How long an online room may take to sign in before the game settles for a LAN room.
    private const int OnlineSignInTimeoutMs = 6000;
    private bool operationInFlight;
    private int requestVersion;
    private float nextPlayerCheck;
    private Coroutine mapCountdown;

    private void Awake()
    {
        createRoomButton.onClick.AddListener(OnCreateRoom);
        openJoinButton.onClick.AddListener(OnOpenJoin);
        confirmJoinButton.onClick.AddListener(OnConfirmJoin);
        hostCloseButton.onClick.AddListener(OnCloseRoom);
        joinCloseButton.onClick.AddListener(OnCloseRoom);
        quitButton.onClick.AddListener(OnQuit);
    }

    private void OnDestroy()
    {
        if (createRoomButton != null) createRoomButton.onClick.RemoveListener(OnCreateRoom);
        if (openJoinButton != null) openJoinButton.onClick.RemoveListener(OnOpenJoin);
        if (confirmJoinButton != null) confirmJoinButton.onClick.RemoveListener(OnConfirmJoin);
        if (hostCloseButton != null) hostCloseButton.onClick.RemoveListener(OnCloseRoom);
        if (joinCloseButton != null) joinCloseButton.onClick.RemoveListener(OnCloseRoom);
        if (quitButton != null) quitButton.onClick.RemoveListener(OnQuit);
        requestVersion++;
        if (session == null) return;
        IRoom closingSession = session;
        DetachSession();
        _ = CloseSessionAsync(closingSession);
    }

    private void OnQuit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void Update()
    {
        if (session == null || Time.unscaledTime < nextPlayerCheck) return;
        nextPlayerCheck = Time.unscaledTime + 1f;
        RefreshPlayerCount();
    }

    private void OnCreateRoom()
    {
        roomCodeText.text = "······";
        if (operationInFlight)
        {
            hostGuideText.text = "이전 요청 처리 중이에요. 잠시 후 다시 시도해 주세요.";
            return;
        }
        hostGuideText.text = "방을 만드는 중이에요...";
        _ = CreateRoomAsync(++requestVersion);
    }

    private async Task CreateRoomAsync(int version)
    {
        operationInFlight = true;
        try
        {
            NetworkBootstrap.Ensure();
            IRoom created = null;
            if (!LanRoom.Forced)
            {
                try
                {
                    await OnlineRoom.SignInAsync(OnlineSignInTimeoutMs);
                    if (version != requestVersion) return;
                    created = await OnlineRoom.CreateAsync();
                }
                catch (Exception e)
                {
                    // No internet (an exhibition PC on a LAN cable): a room on the local network.
                    Debug.LogWarning("Online room failed, making a LAN room instead: " + e.Message);
                }
            }
            if (version != requestVersion)
            {
                if (created != null) await CloseSessionAsync(created);
                return;
            }
            if (created == null) created = LanRoom.Host();
            AttachSession(created);
            roomCodeText.text = created.Code;
            hostGuideText.text = created.IsLan
                ? "같은 네트워크(LAN)의 친구에게 코드를 알려주세요!"
                : "친구에게 코드를 알려주세요!";
            RefreshPlayerCount();
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            if (version == requestVersion)
                hostGuideText.text = "방을 만들지 못했어요. 네트워크 연결을 확인해 주세요.";
        }
        finally
        {
            operationInFlight = false;
        }
    }

    private void OnOpenJoin()
    {
        roomCodeInput.SetTextWithoutNotify(string.Empty);
        joinGuideText.text = "코드를 입력하세요!";
        confirmJoinButton.interactable = true;
    }

    private void OnConfirmJoin()
    {
        if (operationInFlight || session != null) return;
        string code = roomCodeInput.text.Trim().ToUpperInvariant();
        if (string.IsNullOrEmpty(code))
        {
            joinGuideText.text = "방 코드를 입력해 주세요.";
            return;
        }
        roomCodeInput.SetTextWithoutNotify(code);
        joinGuideText.text = "방에 참가하는 중이에요...";
        confirmJoinButton.interactable = false;
        _ = JoinRoomAsync(code, ++requestVersion);
    }

    private async Task JoinRoomAsync(string code, int version)
    {
        operationInFlight = true;
        try
        {
            NetworkBootstrap.Ensure();
            IRoom joined;
            if (LanRoom.IsLanCode(code))
                joined = await LanRoom.JoinAsync(code);
            else if (LanRoom.Forced)
                throw new LanJoinException("방 코드는 숫자 4자리예요.");
            else
            {
                await OnlineRoom.SignInAsync(OnlineSignInTimeoutMs);
                if (version != requestVersion) return;
                joined = await OnlineRoom.JoinAsync(code);
            }
            if (version != requestVersion)
            {
                await CloseSessionAsync(joined);
                return;
            }
            AttachSession(joined);
            joinGuideText.text = "방장과 연결 중이에요...";
            RefreshPlayerCount();
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            if (version == requestVersion)
            {
                joinGuideText.text = e is LanJoinException
                    ? e.Message
                    : "참가하지 못했어요. 코드와 인터넷 연결을 확인해 주세요.";
                confirmJoinButton.interactable = true;
            }
        }
        finally
        {
            operationInFlight = false;
        }
    }

    private void AttachSession(IRoom joined)
    {
        session = joined;
        session.Changed += RefreshPlayerCount;
        session.Ended += OnSessionEnded;
    }

    private void DetachSession()
    {
        if (session == null) return;
        session.Changed -= RefreshPlayerCount;
        session.Ended -= OnSessionEnded;
        session = null;
    }

    private void RefreshPlayerCount()
    {
        if (session == null) return;
        if (session.PlayerCount >= 2)
        {
            bool isHost = session.IsHost;
            friendNameText.text = isHost ? "두두" : "하루";
            myNameText.text = isHost ? "하루" : "두두";
            friendIcon.sprite = isHost ? duduIcon : haruIcon;
            myIcon.sprite = isHost ? haruIcon : duduIcon;
            friendIcon.gameObject.SetActive(true);
            myIcon.gameObject.SetActive(true);
            if (!rolePanel.activeSelf) rolePanel.SetActive(true);
            hostRoomPanel.SetActive(false);
            joinRoomPanel.SetActive(false);
            if (!Application.CanStreamedLevelBeLoaded(GameSession.FirstSceneName))
                connectionText.text = "맵 씬이 빌드 목록에 없어요";
            else if (!NetworkReady())
                connectionText.text = "게임 연결 중이에요...";
            else if (mapCountdown == null)
                mapCountdown = StartCoroutine(EnterMapAfterCountdown());
        }
        else
        {
            StopMapCountdown();
            if (!rolePanel.activeSelf) return;
            rolePanel.SetActive(false);
            if (session.IsHost)
            {
                hostRoomPanel.SetActive(true);
                hostGuideText.text = "친구를 기다리는 중이에요...";
            }
            else
            {
                joinRoomPanel.SetActive(true);
                joinGuideText.text = "방장과 연결 중이에요...";
            }
        }
    }

    private bool NetworkReady()
    {
        NetworkManager manager = NetworkManager.Singleton;
        return manager != null && manager.IsConnectedClient &&
            (!session.IsHost || manager.ConnectedClientsIds.Count >= 2);
    }

    private IEnumerator EnterMapAfterCountdown()
    {
        for (int remaining = 5; remaining > 0; remaining--)
        {
            connectionText.text = $"{remaining}초 후에 시작합니다.";
            yield return new WaitForSecondsRealtime(1f);
            if (session == null || session.PlayerCount < 2 || !NetworkReady())
            {
                mapCountdown = null;
                yield break;
            }
        }

        IRoom activeSession = session;
        DetachSession();
        GameSession.Keep(activeSession);
        SceneManager.LoadSceneAsync(GameSession.FirstSceneName);
    }

    private void StopMapCountdown()
    {
        if (mapCountdown == null) return;
        StopCoroutine(mapCountdown);
        mapCountdown = null;
    }

    private void OnSessionEnded()
    {
        StopMapCountdown();
        DetachSession();
        requestVersion++;
        confirmJoinButton.interactable = true;
        rolePanel.SetActive(false);
        hostRoomPanel.SetActive(false);
        joinRoomPanel.SetActive(true);
        roomSelectPanel.SetActive(false);
        joinGuideText.text = "방이 종료됐어요. 다시 참가해 주세요.";
    }

    private void OnCloseRoom()
    {
        StopMapCountdown();
        requestVersion++;
        confirmJoinButton.interactable = true;
        if (session == null) return;
        IRoom closingSession = session;
        DetachSession();
        _ = CloseSessionAsync(closingSession);
    }

    private static async Task CloseSessionAsync(IRoom closingSession)
    {
        try
        {
            await closingSession.CloseAsync();
        }
        catch (Exception e)
        {
            Debug.LogException(e);
        }
    }
}
