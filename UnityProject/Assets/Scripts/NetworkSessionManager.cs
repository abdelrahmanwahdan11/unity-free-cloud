using System;
using System.Globalization;
using System.Runtime.InteropServices;
using UnityEngine;

namespace BridgeStunt
{
    public enum NetRole
    {
        Offline = 0,
        Host = 1,
        Client = 2,
    }

    public enum NetConnectionState
    {
        Disconnected = 0,
        HostingWaiting = 1,
        Connecting = 2,
        Connected = 3,
        Error = 4,
    }

    public struct RemoteVehicleState
    {
        public double packetTime;
        public Vector3 position;
        public Quaternion rotation;
        public Vector3 velocity;
        public Vector3 angularVelocity;
        public float steerAngle;
        public float wheelSpin;
        public TireType tireType;
        public bool isNitro;
        public bool headlightsOn;
        public bool isBraking;
        public float progress;
        public string playerName;
    }

    public struct HostWorldState
    {
        public int level;
        public WeatherType weather;
        public float windX;
        public bool hostFinished;
        public float hostFinishTime;
    }

    /// <summary>
    /// Zero-cost WebRTC P2P session manager powered by PeerJS DataChannels in WebGL
    /// (with local loopback simulation mode inside the Unity Editor / non-WebGL builds).
    /// Handles room creation (e.g. MZAJ-42), ?room=XXXX auto-join, RTT ping, and compact packet dispatch.
    /// </summary>
    public class NetworkSessionManager : MonoBehaviour
    {
        public static NetworkSessionManager Instance { get; private set; }

        public const float VehicleTickInterval = 0.04f; // 25 Hz (within 20-30 Hz target)
        private const float PingInterval = 1.0f;
        private const float UiPushInterval = 0.30f;

        public NetRole Role { get; private set; } = NetRole.Offline;
        public NetConnectionState State { get; private set; } = NetConnectionState.Disconnected;
        public string RoomCode { get; private set; } = "";
        public string LocalPlayerName { get; private set; } = "Player 1";
        public string RemotePlayerName { get; private set; } = "Player 2";
        public string StatusMessage { get; private set; } = "";
        public string LastError { get; private set; } = "";
        public int PingMs { get; private set; } = -1;
        public bool IsOnline => State == NetConnectionState.Connected;
        public bool IsHost => Role == NetRole.Host;
        public bool IsClient => Role == NetRole.Client;
        public bool IsInRoom => Role != NetRole.Offline && State != NetConnectionState.Disconnected && State != NetConnectionState.Error;
        public bool IsLocalSimulation { get; private set; }

        // Events wired by MultiplayerSyncController (Phase 2)
        public event Action OnPeerConnected;
        public event Action<string> OnPeerDisconnected;
        public event Action<RemoteVehicleState> OnRemoteVehiclePacket;
        public event Action<HostWorldState> OnHostWorldState;
        public event Action<string[]> OnBridgeSyncPacket;
        public event Action<string[]> OnBarrelSyncPacket;
        public event Action<int> OnBarrelExplodePacket;
        public event Action<Vector3, Vector3> OnCollisionImpulsePacket;
        public event Action<int> OnRaceRestartPacket;
        public event Action<float, int> OnRemoteFinishedPacket;

        public int RacePlace { get; set; } = 1; // 1 or 2
        public float GapMeters { get; set; }
        public int CurrentLevelSnapshot { get; set; } = 1;
        public WeatherType CurrentWeatherSnapshot { get; set; } = WeatherType.ClearDay;

        private float _pingTimer;
        private float _uiPushTimer;
        private bool _autoJoinChecked;

        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void MP_Init(string gameObjectName);
        [DllImport("__Internal")] private static extern void MP_CreateRoom(string roomCode);
        [DllImport("__Internal")] private static extern void MP_JoinRoom(string roomCode);
        [DllImport("__Internal")] private static extern void MP_SendPacket(string msg);
        [DllImport("__Internal")] private static extern void MP_Disconnect();
        [DllImport("__Internal")] private static extern string MP_GetUrlRoomCode();
        [DllImport("__Internal")] private static extern double MP_GetNowMs();
        [DllImport("__Internal")] private static extern void MP_NotifyUIState(string json);
        [DllImport("__Internal")] private static extern int MP_CopyText(string text);
        [DllImport("__Internal")] private static extern int MP_ShareRoomLink(string roomCode);
#endif

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            gameObject.name = "NetworkSessionManager";

            LocalPlayerName = PlayerPrefs.GetString("sb_mp_name", "");
            if (string.IsNullOrEmpty(LocalPlayerName)) LocalPlayerName = "Player 1";

#if UNITY_WEBGL && !UNITY_EDITOR
            MP_Init(gameObject.name);
#endif
        }

        private void Start()
        {
            if (!_autoJoinChecked)
            {
                _autoJoinChecked = true;
                string urlRoom = GetUrlRoomCode();
                if (!string.IsNullOrEmpty(urlRoom))
                {
                    Debug.Log($"[NetworkSessionManager] Auto-joining URL room: {urlRoom}");
                    JoinRoom(urlRoom);
                }
            }
            PushUiState();
        }

        private void Update()
        {
            if (IsOnline && !IsLocalSimulation)
            {
                _pingTimer += Time.unscaledDeltaTime;
                if (_pingTimer >= PingInterval)
                {
                    _pingTimer = 0f;
                    double nowMs = GetNowMs();
                    SendRaw($"G|{nowMs.ToString("F1", Inv)}");
                }
            }

            _uiPushTimer += Time.unscaledDeltaTime;
            if (_uiPushTimer >= UiPushInterval)
            {
                _uiPushTimer = 0f;
                PushUiState();
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                LeaveRoom();
                Instance = null;
            }
        }

        public static string GenerateRoomCode()
        {
            const string letters = "ABCDEFGHJKLMNPQRSTUVWXYZ";
            const string digits = "23456789";
            var rng = new System.Random(Environment.TickCount ^ Guid.NewGuid().GetHashCode());
            char[] c = new char[7];
            for (int i = 0; i < 4; i++) c[i] = letters[rng.Next(letters.Length)];
            c[4] = '-';
            c[5] = digits[rng.Next(digits.Length)];
            c[6] = digits[rng.Next(digits.Length)];
            return new string(c);
        }

        public static string NormalizeCode(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            var chars = new System.Text.StringBuilder(8);
            for (int i = 0; i < raw.Length; i++)
            {
                char ch = char.ToUpperInvariant(raw[i]);
                if ((ch >= 'A' && ch <= 'Z') || (ch >= '0' && ch <= '9'))
                {
                    chars.Append(ch);
                }
            }
            string s = chars.ToString();
            if (s.Length == 6) return $"{s.Substring(0, 4)}-{s.Substring(4, 2)}";
            return s;
        }

        public void CreateRoom()
        {
            RoomCode = GenerateRoomCode();
            Role = NetRole.Host;
            State = NetConnectionState.HostingWaiting;
            LastError = "";
            PingMs = -1;
            LocalPlayerName = "Player 1";
            RemotePlayerName = "Player 2";
            StatusMessage = "Waiting for Player 2...";
#if UNITY_WEBGL && !UNITY_EDITOR
            IsLocalSimulation = false;
            MP_CreateRoom(RoomCode);
#else
            IsLocalSimulation = true;
            State = NetConnectionState.Connected;
            PingMs = 12;
            StatusMessage = "Local Simulation (Editor)";
            OnPeerConnected?.Invoke();
#endif
            PushUiState();
        }

        public void JoinRoom(string rawCode)
        {
            string formatted = NormalizeCode(rawCode);
            if (formatted.Replace("-", "").Length < 4)
            {
                State = NetConnectionState.Error;
                LastError = "كود الغرفة غير صحيح";
                StatusMessage = LastError;
                PushUiState();
                return;
            }
            RoomCode = formatted;
            Role = NetRole.Client;
            State = NetConnectionState.Connecting;
            LastError = "";
            PingMs = -1;
            LocalPlayerName = "Player 2";
            RemotePlayerName = "Player 1";
            StatusMessage = "Connecting to Host...";
#if UNITY_WEBGL && !UNITY_EDITOR
            IsLocalSimulation = false;
            MP_JoinRoom(RoomCode);
#else
            IsLocalSimulation = true;
            State = NetConnectionState.Connected;
            PingMs = 14;
            StatusMessage = "Local Simulation (Editor)";
            OnPeerConnected?.Invoke();
#endif
            PushUiState();
        }

        public void LeaveRoom()
        {
            bool wasConnected = IsOnline;
            Role = NetRole.Offline;
            State = NetConnectionState.Disconnected;
            RoomCode = "";
            PingMs = -1;
            LastError = "";
            StatusMessage = "";
            IsLocalSimulation = false;
#if UNITY_WEBGL && !UNITY_EDITOR
            MP_Disconnect();
#endif
            if (wasConnected) OnPeerDisconnected?.Invoke("local");
            PushUiState();
        }

        public void SendRaw(string packet)
        {
            if (string.IsNullOrEmpty(packet) || !IsOnline) return;
#if UNITY_WEBGL && !UNITY_EDITOR
            MP_SendPacket(packet);
#endif
        }

        public void SendVehicleState(in RemoteVehicleState s)
        {
            if (!IsOnline || IsLocalSimulation) return;
            string flags = $"{(s.isNitro ? 1 : 0)}|{(s.headlightsOn ? 1 : 0)}|{(s.isBraking ? 1 : 0)}";
            string msg = string.Format(
                Inv,
                "P|{0:F3}|{1:F2}|{2:F2}|{3:F2}|{4:F3}|{5:F3}|{6:F3}|{7:F3}|{8:F2}|{9:F2}|{10:F2}|{11:F2}|{12:F2}|{13:F2}|{14:F1}|{15:F2}|{16}|{17}|{18:F3}",
                GetNowMs() * 0.001,
                s.position.x, s.position.y, s.position.z,
                s.rotation.x, s.rotation.y, s.rotation.z, s.rotation.w,
                s.velocity.x, s.velocity.y, s.velocity.z,
                s.angularVelocity.x, s.angularVelocity.y, s.angularVelocity.z,
                s.steerAngle, s.wheelSpin, (int)s.tireType, flags, s.progress
            );
            SendRaw(msg);
        }

        public void SendHostWorldState(int level, WeatherType weather, float windX, bool hostFinished, float hostFinishTime)
        {
            if (!IsOnline || !IsHost || IsLocalSimulation) return;
            string msg = string.Format(Inv, "W|{0}|{1}|{2:F0}|{3}|{4:F2}", level, (int)weather, windX, hostFinished ? 1 : 0, hostFinishTime);
            SendRaw(msg);
        }

        public void SendCollisionImpulse(Vector3 impulse, Vector3 worldPoint)
        {
            if (!IsOnline || IsLocalSimulation) return;
            string msg = string.Format(Inv, "C|{0:F1}|{1:F1}|{2:F1}|{3:F2}|{4:F2}|{5:F2}", impulse.x, impulse.y, impulse.z, worldPoint.x, worldPoint.y, worldPoint.z);
            SendRaw(msg);
        }

        public void SendBarrelExplode(int barrelIndex)
        {
            if (!IsOnline || IsLocalSimulation) return;
            SendRaw($"E|{barrelIndex}");
        }

        public void SendRaceRestart(int level)
        {
            if (!IsOnline || !IsHost || IsLocalSimulation) return;
            SendRaw($"S|{level}");
        }

        public void SendRaceFinished(float elapsedTime, int stars)
        {
            if (!IsOnline || IsLocalSimulation) return;
            SendRaw(string.Format(Inv, "F|{0:F2}|{1}", elapsedTime, stars));
        }

        // --- JS callbacks (SendMessage target) ---
        public void OnJsPeerEvent(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return;
            int sep = raw.IndexOf('|');
            string ev = sep >= 0 ? raw.Substring(0, sep) : raw;
            string rest = sep >= 0 ? raw.Substring(sep + 1) : "";

            switch (ev)
            {
                case "HOST_READY":
                    State = NetConnectionState.HostingWaiting;
                    StatusMessage = "Room ready - share code";
                    PushUiState();
                    break;

                case "CONNECTING":
                    State = NetConnectionState.Connecting;
                    StatusMessage = "Connecting...";
                    PushUiState();
                    break;

                case "CONNECTED":
                    State = NetConnectionState.Connected;
                    LastError = "";
                    PingMs = -1;
                    _pingTimer = PingInterval; // Trigger immediate first ping
                    StatusMessage = "Connected!";
                    OnPeerConnected?.Invoke();
                    PushUiState();
                    break;

                case "DISCONNECTED":
                    if (Role != NetRole.Offline)
                    {
                        bool hadConn = (State == NetConnectionState.Connected);
                        State = NetConnectionState.Disconnected;
                        Role = NetRole.Offline;
                        PingMs = -1;
                        StatusMessage = rest == "local" ? "" : "Peer disconnected";
                        if (hadConn || rest != "local") OnPeerDisconnected?.Invoke(rest);
                    }
                    PushUiState();
                    break;

                case "ERROR":
                    int sep2 = rest.IndexOf('|');
                    string errType = sep2 >= 0 ? rest.Substring(0, sep2) : rest;
                    string errMsg = sep2 >= 0 ? rest.Substring(sep2 + 1) : "";
                    State = NetConnectionState.Error;
                    LastError = errType == "peer-unavailable"
                        ? "الغرفة غير موجودة أو المضيف غادر"
                        : errType == "unavailable-id"
                            ? "الكود مستخدم، حاول إنشاء غرفة جديدة"
                            : errType == "cdn"
                                ? "تعذر تحميل مكتبة PeerJS"
                                : $"خطأ اتصال: {errType}";
                    StatusMessage = LastError;
                    Debug.LogWarning($"[NetworkSessionManager] Error ({errType}): {errMsg}");
                    PushUiState();
                    break;

                case "DATA":
                    HandlePacket(rest);
                    break;
            }
        }

        private void HandlePacket(string data)
        {
            if (string.IsNullOrEmpty(data) || data.Length < 2) return;
            char kind = data[0];
            if (data[1] != '|') return;
            string[] parts = data.Split('|');

            switch (kind)
            {
                case 'G': // Ping -> Pong
                    if (parts.Length >= 2) SendRaw($"A|{parts[1]}");
                    break;

                case 'A': // Pong -> compute RTT
                    if (parts.Length >= 2 && double.TryParse(parts[1], NumberStyles.Float, Inv, out double sentMs))
                    {
                        double rtt = GetNowMs() - sentMs;
                        if (rtt >= 0 && rtt < 15000) PingMs = Mathf.RoundToInt((float)rtt);
                    }
                    break;

                case 'P': // Vehicle pose packet (20 fields)
                    if (parts.Length >= 20)
                    {
                        var st = new RemoteVehicleState
                        {
                            packetTime = ParseF(parts[1]),
                            position = new Vector3(ParseF(parts[2]), ParseF(parts[3]), ParseF(parts[4])),
                            rotation = new Quaternion(ParseF(parts[5]), ParseF(parts[6]), ParseF(parts[7]), ParseF(parts[8])),
                            velocity = new Vector3(ParseF(parts[9]), ParseF(parts[10]), ParseF(parts[11])),
                            angularVelocity = new Vector3(ParseF(parts[12]), ParseF(parts[13]), ParseF(parts[14])),
                            steerAngle = ParseF(parts[15]),
                            wheelSpin = ParseF(parts[16]),
                            tireType = (TireType)Mathf.Clamp(ParseI(parts[17]), 0, 3),
                            isNitro = parts[18] == "1",
                            headlightsOn = parts[19] == "1",
                            isBraking = parts.Length >= 21 && parts[20] == "1",
                            progress = parts.Length >= 22 ? ParseF(parts[21]) : 0f,
                            playerName = RemotePlayerName,
                        };
                        OnRemoteVehiclePacket?.Invoke(st);
                    }
                    break;

                case 'W': // Host world state
                    if (parts.Length >= 6)
                    {
                        var ws = new HostWorldState
                        {
                            level = Mathf.Clamp(ParseI(parts[1]), 1, SaveSystem.TotalLevels),
                            weather = (WeatherType)Mathf.Clamp(ParseI(parts[2]), 0, 3),
                            windX = ParseF(parts[3]),
                            hostFinished = parts[4] == "1",
                            hostFinishTime = ParseF(parts[5]),
                        };
                        OnHostWorldState?.Invoke(ws);
                    }
                    break;

                case 'B': // Swinging bridge plank poses
                    OnBridgeSyncPacket?.Invoke(parts);
                    break;

                case 'D': // Active barrel poses
                    OnBarrelSyncPacket?.Invoke(parts);
                    break;

                case 'E': // Barrel explosion
                    if (parts.Length >= 2) OnBarrelExplodePacket?.Invoke(ParseI(parts[1]));
                    break;

                case 'C': // Mutual vehicle collision impulse
                    if (parts.Length >= 7)
                    {
                        Vector3 imp = new Vector3(ParseF(parts[1]), ParseF(parts[2]), ParseF(parts[3]));
                        Vector3 pt = new Vector3(ParseF(parts[4]), ParseF(parts[5]), ParseF(parts[6]));
                        OnCollisionImpulsePacket?.Invoke(imp, pt);
                    }
                    break;

                case 'S': // Shared race restart / level load
                    if (parts.Length >= 2) OnRaceRestartPacket?.Invoke(ParseI(parts[1]));
                    break;

                case 'F': // Remote finished
                    if (parts.Length >= 3) OnRemoteFinishedPacket?.Invoke(ParseF(parts[1]), ParseI(parts[2]));
                    break;
            }
        }

        // --- Entry points called directly from HTML Arabic Lobby UI ---
        public void JsCreateRoom() => CreateRoom();
        public void JsJoinRoom(string code) => JoinRoom(code);
        public void JsLeaveRoom() => LeaveRoom();
        public void JsCopyRoomCode()
        {
            if (string.IsNullOrEmpty(RoomCode)) return;
#if UNITY_WEBGL && !UNITY_EDITOR
            MP_CopyText(RoomCode);
#else
            GUIUtility.systemCopyBuffer = RoomCode;
#endif
        }
        public void JsShareRoomLink()
        {
            if (string.IsNullOrEmpty(RoomCode)) return;
#if UNITY_WEBGL && !UNITY_EDITOR
            MP_ShareRoomLink(RoomCode);
#else
            GUIUtility.systemCopyBuffer = $"?room={RoomCode}";
#endif
        }
        public void JsSetPlayerName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return;
            LocalPlayerName = name.Trim();
            if (LocalPlayerName.Length > 14) LocalPlayerName = LocalPlayerName.Substring(0, 14);
            PlayerPrefs.SetString("sb_mp_name", LocalPlayerName);
            PlayerPrefs.Save();
            PushUiState();
        }
        public void JsRestartSharedRace()
        {
            var gm = FindFirstObjectByType<GameManager>();
            if (gm == null) return;
            if (IsOnline && IsHost)
            {
                SendRaceRestart(gm.CurrentLevel);
            }
            gm.RestartGame();
        }

        public void PushUiState()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            string safeStatus = EscapeJson(StatusMessage);
            string safeErr = EscapeJson(LastError);
            string safeName = EscapeJson(LocalPlayerName);
            string json = string.Format(
                Inv,
                "{{\"role\":{0},\"state\":{1},\"roomCode\":\"{2}\",\"pingMs\":{3},\"status\":\"{4}\",\"error\":\"{5}\",\"level\":{6},\"weather\":\"{7}\",\"place\":{8},\"gap\":{9:F1},\"playerName\":\"{10}\",\"sim\":{11}}}",
                (int)Role, (int)State, EscapeJson(RoomCode), PingMs, safeStatus, safeErr,
                CurrentLevelSnapshot, WorldMeta.GetWeatherShortName(CurrentWeatherSnapshot),
                RacePlace, GapMeters, safeName, IsLocalSimulation ? "true" : "false"
            );
            MP_NotifyUIState(json);
#endif
        }

        private string GetUrlRoomCode()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return MP_GetUrlRoomCode() ?? "";
#else
            return "";
#endif
        }

        private double GetNowMs()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return MP_GetNowMs();
#else
            return Time.realtimeSinceStartupAsDouble * 1000.0;
#endif
        }

        private static string EscapeJson(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", " ").Replace("\r", "");
        }

        private static float ParseF(string s)
        {
            return float.TryParse(s, NumberStyles.Float, Inv, out float v) ? v : 0f;
        }

        private static int ParseI(string s)
        {
            return int.TryParse(s, NumberStyles.Integer, Inv, out int v) ? v : 0;
        }
    }
}
