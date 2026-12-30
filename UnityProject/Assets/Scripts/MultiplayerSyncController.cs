using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace BridgeStunt
{
    /// <summary>
    /// Connects NetworkSessionManager to the live game:
    /// - 25 Hz vehicle pose/velocity/wheel/tire/nitro/headlight sync
    /// - Host-authoritative level, weather, wind, swinging bridge planks, and barrels
    /// - Mutual vehicle-to-vehicle collision impulse forwarding
    /// - Player 1 (Red/Orange) vs Player 2 (Metallic Blue) paint distinction & race standing (1st/2nd + gap)
    /// - Local loopback simulation when testing inside Unity Editor
    /// </summary>
    public class MultiplayerSyncController : MonoBehaviour
    {
        public NetworkSessionManager net;
        public GameManager gameManager;
        public OffRoadTruckController localTruck;
        public RemoteTruckController remoteTruck;
        public LevelBuilder levelBuilder;
        public WeatherSystem weatherSystem;
        public Material redPaintMat;
        public Material bluePaintMat;

        private float _vehicleSendTimer;
        private float _worldSendTimer;
        private float _physicsSendTimer;
        private float _lastCollisionSendTime;
        private float _simTimer;
        private bool _clientAuthorityApplied;
        private bool _remoteFinished;
        private float _remoteFinishTime;

        private readonly Dictionary<int, (Vector3 pos, Quaternion rot)> _plankTargets = new Dictionary<int, (Vector3, Quaternion)>();
        private readonly Dictionary<int, (Vector3 pos, Quaternion rot)> _barrelTargets = new Dictionary<int, (Vector3, Quaternion)>();
        private readonly StringBuilder _sb = new StringBuilder(512);
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        private void Start()
        {
            if (net == null) net = FindFirstObjectByType<NetworkSessionManager>();
            if (gameManager == null) gameManager = FindFirstObjectByType<GameManager>();
            if (localTruck == null) localTruck = FindFirstObjectByType<OffRoadTruckController>();
            if (levelBuilder == null) levelBuilder = FindFirstObjectByType<LevelBuilder>();
            if (weatherSystem == null) weatherSystem = FindFirstObjectByType<WeatherSystem>();

            if (remoteTruck != null) remoteTruck.gameObject.SetActive(false);

            if (net != null)
            {
                net.OnPeerConnected += HandlePeerConnected;
                net.OnPeerDisconnected += HandlePeerDisconnected;
                net.OnRemoteVehiclePacket += HandleRemoteVehicle;
                net.OnHostWorldState += HandleHostWorldState;
                net.OnBridgeSyncPacket += HandleBridgeSync;
                net.OnBarrelSyncPacket += HandleBarrelSync;
                net.OnBarrelExplodePacket += HandleBarrelExplode;
                net.OnCollisionImpulsePacket += HandleCollisionImpulse;
                net.OnRaceRestartPacket += HandleRaceRestart;
                net.OnRemoteFinishedPacket += HandleRemoteFinished;
            }
        }

        private void OnDestroy()
        {
            if (net != null)
            {
                net.OnPeerConnected -= HandlePeerConnected;
                net.OnPeerDisconnected -= HandlePeerDisconnected;
                net.OnRemoteVehiclePacket -= HandleRemoteVehicle;
                net.OnHostWorldState -= HandleHostWorldState;
                net.OnBridgeSyncPacket -= HandleBridgeSync;
                net.OnBarrelSyncPacket -= HandleBarrelSync;
                net.OnBarrelExplodePacket -= HandleBarrelExplode;
                net.OnCollisionImpulsePacket -= HandleCollisionImpulse;
                net.OnRaceRestartPacket -= HandleRaceRestart;
                net.OnRemoteFinishedPacket -= HandleRemoteFinished;
            }
        }

        public Vector3 GetSpawnOffset()
        {
            if (net == null || !net.IsOnline) return Vector3.zero;
            // Host (Player 1, Red) on left lane, Client (Player 2, Blue) on right lane
            return net.IsHost ? new Vector3(-2.2f, 0f, 0f) : new Vector3(2.2f, 0f, 0f);
        }

        public void OnLevelRebuilt()
        {
            _plankTargets.Clear();
            _barrelTargets.Clear();
            _clientAuthorityApplied = false;
            _remoteFinished = false;

            if (net != null && net.IsOnline)
            {
                ApplyDynamicAuthority();
                if (remoteTruck != null && levelBuilder != null)
                {
                    Vector3 remoteOffset = net.IsHost ? new Vector3(2.2f, 0f, 0f) : new Vector3(-2.2f, 0f, 0f);
                    remoteTruck.ResetToPose(levelBuilder.SpawnPosition + remoteOffset, Quaternion.identity);
                }
                if (net.IsHost)
                {
                    BroadcastWorldStateNow();
                }
            }
        }

        public void BroadcastWorldStateNow()
        {
            if (net == null || !net.IsOnline || !net.IsHost || gameManager == null) return;
            WeatherType wt = weatherSystem != null ? weatherSystem.CurrentWeather : WeatherType.ClearDay;
            float wx = weatherSystem != null ? weatherSystem.CurrentWindForceX : 0f;
            net.SendHostWorldState(gameManager.CurrentLevel, wt, wx, gameManager.IsFinished, gameManager.ElapsedTime);
        }

        public void NotifyLocalBarrelExploded(int barrelIndex)
        {
            if (net != null && net.IsOnline && barrelIndex >= 0)
            {
                net.SendBarrelExplode(barrelIndex);
            }
        }

        public void NotifyLocalTruckCollision(Collision collision)
        {
            if (net == null || !net.IsOnline || remoteTruck == null) return;
            if (collision.collider.GetComponentInParent<RemoteTruckController>() == null) return;
            if (Time.time - _lastCollisionSendTime < 0.14f) return;
            _lastCollisionSendTime = Time.time;

            Vector3 impulse = collision.impulse;
            if (impulse.sqrMagnitude < 50f)
            {
                Vector3 pushDir = (remoteTruck.transform.position - localTruck.transform.position);
                pushDir.y = 0.08f;
                impulse = pushDir.normalized * Mathf.Max(2200f, localTruck.CurrentSpeedKmh * 180f);
            }
            // Send opposite push impulse to opponent's local Rigidbody
            Vector3 cp = collision.contactCount > 0 ? collision.GetContact(0).point : remoteTruck.transform.position;
            net.SendCollisionImpulse(-impulse, cp);
        }

        public void NotifyLocalFinished(float elapsedTime, int stars)
        {
            if (net != null && net.IsOnline)
            {
                net.SendRaceFinished(elapsedTime, stars);
            }
        }

        private void HandlePeerConnected()
        {
            _remoteFinished = false;
            ApplyPlayerPaints();

            if (remoteTruck != null)
            {
                remoteTruck.gameObject.SetActive(true);
                Vector3 baseSpawn = levelBuilder != null ? levelBuilder.SpawnPosition : new Vector3(0f, 1.05f, 0f);
                Vector3 remoteOffset = net.IsHost ? new Vector3(2.2f, 0f, 0f) : new Vector3(-2.2f, 0f, 0f);
                remoteTruck.ResetToPose(baseSpawn + remoteOffset, Quaternion.identity);
            }

            if (gameManager != null)
            {
                gameManager.RestartGame();
                if (gameManager.hud != null)
                {
                    gameManager.hud.ShowToast(net.IsHost ? "P2 JOINED! RACE!" : "CONNECTED TO P1!", 2.4f);
                }
            }
            ApplyDynamicAuthority();
            if (net.IsHost) BroadcastWorldStateNow();
        }

        private void HandlePeerDisconnected(string reason)
        {
            if (remoteTruck != null) remoteTruck.gameObject.SetActive(false);
            if (localTruck != null && redPaintMat != null) localTruck.SetBodyPaintMaterial(redPaintMat);
            RestorePhysicsAuthority();
            _plankTargets.Clear();
            _barrelTargets.Clear();
            _remoteFinished = false;

            if (gameManager != null && gameManager.hud != null && reason != "local")
            {
                gameManager.hud.ShowToast("OPPONENT LEFT", 2.0f);
            }
        }

        private void ApplyPlayerPaints()
        {
            bool amHost = net != null && net.IsHost;
            if (localTruck != null)
            {
                Material localMat = amHost ? redPaintMat : bluePaintMat;
                if (localMat != null) localTruck.SetBodyPaintMaterial(localMat);
            }
            if (remoteTruck != null)
            {
                Material remoteMat = amHost ? bluePaintMat : redPaintMat;
                string remoteLabel = amHost ? "PLAYER 2" : "PLAYER 1";
                Color labelCol = amHost ? new Color(0.32f, 0.85f, 1.0f) : new Color(1.0f, 0.62f, 0.28f);
                remoteTruck.SetPlayerAppearance(remoteLabel, remoteMat, labelCol);
            }
        }

        private void ApplyDynamicAuthority()
        {
            if (levelBuilder == null || net == null || !net.IsOnline) return;
            bool isClient = net.IsClient;
            _clientAuthorityApplied = isClient;

            var planks = levelBuilder.SyncedBridgePlanks;
            for (int i = 0; i < planks.Count; i++)
            {
                if (planks[i] != null) planks[i].isKinematic = isClient;
            }
            var barrels = levelBuilder.SyncedBarrels;
            for (int i = 0; i < barrels.Count; i++)
            {
                if (barrels[i] != null) barrels[i].isKinematic = isClient;
            }
        }

        private void RestorePhysicsAuthority()
        {
            if (levelBuilder == null || !_clientAuthorityApplied) return;
            _clientAuthorityApplied = false;
            var planks = levelBuilder.SyncedBridgePlanks;
            for (int i = 0; i < planks.Count; i++)
            {
                if (planks[i] != null) planks[i].isKinematic = false;
            }
            var barrels = levelBuilder.SyncedBarrels;
            for (int i = 0; i < barrels.Count; i++)
            {
                if (barrels[i] != null) barrels[i].isKinematic = false;
            }
        }

        private void Update()
        {
            if (net == null) return;

            if (gameManager != null)
            {
                net.CurrentLevelSnapshot = gameManager.CurrentLevel;
                if (weatherSystem != null) net.CurrentWeatherSnapshot = weatherSystem.CurrentWeather;
            }

            if (!net.IsOnline) return;

            // Local Editor simulation moves the blue ghost truck gently for visual verification
            if (net.IsLocalSimulation && remoteTruck != null && remoteTruck.gameObject.activeSelf && levelBuilder != null)
            {
                _simTimer += Time.deltaTime;
                float z = Mathf.Repeat(_simTimer * 9f, Mathf.Max(40f, levelBuilder.FinishZ));
                var simState = new RemoteVehicleState
                {
                    position = new Vector3(2.2f, 1.05f, z),
                    rotation = Quaternion.identity,
                    velocity = new Vector3(0f, 0f, 9f),
                    tireType = TireType.OffRoad,
                    isNitro = (_simTimer % 6f) > 4.5f,
                    headlightsOn = weatherSystem != null && (weatherSystem.CurrentWeather == WeatherType.NeonNight || weatherSystem.CurrentWeather == WeatherType.SnowFog),
                    progress = Mathf.Clamp01(z / Mathf.Max(1f, levelBuilder.FinishZ)),
                };
                remoteTruck.ApplyNetworkState(simState);
            }

            // 25 Hz local vehicle state broadcast
            _vehicleSendTimer += Time.unscaledDeltaTime;
            if (_vehicleSendTimer >= NetworkSessionManager.VehicleTickInterval && localTruck != null)
            {
                _vehicleSendTimer = 0f;
                var rb = localTruck.GetComponent<Rigidbody>();
                var s = new RemoteVehicleState
                {
                    position = localTruck.transform.position,
                    rotation = localTruck.transform.rotation,
                    velocity = rb != null ? rb.linearVelocity : Vector3.zero,
                    angularVelocity = rb != null ? rb.angularVelocity : Vector3.zero,
                    steerAngle = localTruck.CurrentSteerAngle,
                    wheelSpin = localTruck.CurrentWheelSpinDeg,
                    tireType = localTruck.CurrentTire,
                    isNitro = localTruck.IsNitroActive,
                    headlightsOn = localTruck.IsHeadlightsOn,
                    isBraking = localTruck.IsBraking,
                    progress = gameManager != null ? gameManager.CourseProgress : 0f,
                };
                net.SendVehicleState(s);
            }

            if (net.IsHost)
            {
                // World state heartbeat (0.5s) guarantees Client always matches level/weather
                _worldSendTimer += Time.unscaledDeltaTime;
                if (_worldSendTimer >= 0.5f)
                {
                    _worldSendTimer = 0f;
                    BroadcastWorldStateNow();
                }

                // 10 Hz bridge planks + awake/displaced barrels sync
                _physicsSendTimer += Time.unscaledDeltaTime;
                if (_physicsSendTimer >= 0.10f)
                {
                    _physicsSendTimer = 0f;
                    SendBridgePlanksSnapshot();
                    SendBarrelsSnapshot();
                }
            }
            else if (net.IsClient)
            {
                SmoothSyncedBodies();
            }

            // Update 1st / 2nd standing and distance gap
            if (localTruck != null && remoteTruck != null && remoteTruck.gameObject.activeSelf)
            {
                float dz = localTruck.transform.position.z - remoteTruck.transform.position.z;
                bool ahead;
                if (gameManager != null && gameManager.IsFinished && _remoteFinished)
                    ahead = gameManager.ElapsedTime <= _remoteFinishTime;
                else if (gameManager != null && gameManager.IsFinished)
                    ahead = true;
                else if (_remoteFinished)
                    ahead = false;
                else
                    ahead = dz >= 0f;

                net.RacePlace = ahead ? 1 : 2;
                net.GapMeters = Mathf.Abs(dz);
            }
        }

        private void SendBridgePlanksSnapshot()
        {
            if (levelBuilder == null || localTruck == null) return;
            var planks = levelBuilder.SyncedBridgePlanks;
            if (planks.Count == 0) return;

            _sb.Clear();
            _sb.Append("B|");
            int sent = 0;
            float myZ = localTruck.transform.position.z;
            float oppZ = remoteTruck != null ? remoteTruck.transform.position.z : myZ;
            for (int i = 0; i < planks.Count && sent < 18; i++)
            {
                var rb = planks[i];
                if (rb == null) continue;
                float z = rb.position.z;
                if (Mathf.Abs(z - myZ) > 34f && Mathf.Abs(z - oppZ) > 34f) continue;
                if (sent > 0) _sb.Append(';');
                Vector3 p = rb.position;
                Quaternion q = rb.rotation;
                _sb.Append(i).Append(',')
                   .Append(p.x.ToString("F2", Inv)).Append(',')
                   .Append(p.y.ToString("F2", Inv)).Append(',')
                   .Append(p.z.ToString("F2", Inv)).Append(',')
                   .Append(q.x.ToString("F3", Inv)).Append(',')
                   .Append(q.y.ToString("F3", Inv)).Append(',')
                   .Append(q.z.ToString("F3", Inv)).Append(',')
                   .Append(q.w.ToString("F3", Inv));
                sent++;
            }
            if (sent > 0) net.SendRaw(_sb.ToString());
        }

        private void SendBarrelsSnapshot()
        {
            if (levelBuilder == null) return;
            var barrels = levelBuilder.SyncedBarrels;
            if (barrels.Count == 0) return;

            _sb.Clear();
            _sb.Append("D|");
            int sent = 0;
            for (int i = 0; i < barrels.Count && sent < 14; i++)
            {
                var rb = barrels[i];
                if (rb == null || rb.IsSleeping()) continue;
                if (sent > 0) _sb.Append(';');
                Vector3 p = rb.position;
                Quaternion q = rb.rotation;
                _sb.Append(i).Append(',')
                   .Append(p.x.ToString("F2", Inv)).Append(',')
                   .Append(p.y.ToString("F2", Inv)).Append(',')
                   .Append(p.z.ToString("F2", Inv)).Append(',')
                   .Append(q.x.ToString("F2", Inv)).Append(',')
                   .Append(q.y.ToString("F2", Inv)).Append(',')
                   .Append(q.z.ToString("F2", Inv)).Append(',')
                   .Append(q.w.ToString("F2", Inv));
                sent++;
            }
            if (sent > 0) net.SendRaw(_sb.ToString());
        }

        private void SmoothSyncedBodies()
        {
            if (levelBuilder == null) return;
            float k = Mathf.Clamp01(Time.deltaTime * 12f);

            var planks = levelBuilder.SyncedBridgePlanks;
            foreach (var kv in _plankTargets)
            {
                if (kv.Key < 0 || kv.Key >= planks.Count) continue;
                var rb = planks[kv.Key];
                if (rb == null) continue;
                rb.position = Vector3.Lerp(rb.position, kv.Value.pos, k);
                rb.rotation = Quaternion.Slerp(rb.rotation, kv.Value.rot, k);
            }

            var barrels = levelBuilder.SyncedBarrels;
            foreach (var kv in _barrelTargets)
            {
                if (kv.Key < 0 || kv.Key >= barrels.Count) continue;
                var rb = barrels[kv.Key];
                if (rb == null) continue;
                rb.position = Vector3.Lerp(rb.position, kv.Value.pos, k);
                rb.rotation = Quaternion.Slerp(rb.rotation, kv.Value.rot, k);
            }
        }

        private void HandleRemoteVehicle(RemoteVehicleState state)
        {
            if (remoteTruck == null) return;
            if (!remoteTruck.gameObject.activeSelf) remoteTruck.gameObject.SetActive(true);
            remoteTruck.ApplyNetworkState(state);
        }

        private void HandleHostWorldState(HostWorldState ws)
        {
            if (net == null || !net.IsClient || gameManager == null) return;
            if (gameManager.CurrentLevel != ws.level)
            {
                gameManager.LoadLevel(ws.level);
            }
            if (weatherSystem != null && weatherSystem.CurrentWeather != ws.weather)
            {
                weatherSystem.BaseWindStrength = ws.weather == WeatherType.HeavyRain ? 3400f : 0f;
                weatherSystem.ApplyWeather(ws.weather);
                if (gameManager.hud != null) gameManager.hud.RefreshMetaBadges();
            }
            if (ws.hostFinished && !_remoteFinished)
            {
                _remoteFinished = true;
                _remoteFinishTime = ws.hostFinishTime;
                if (gameManager.hud != null) gameManager.hud.ShowToast($"P1 FINISHED {ws.hostFinishTime:F1}s!", 2.2f);
            }
        }

        private void HandleBridgeSync(string[] parts)
        {
            if (net == null || !net.IsClient || parts.Length < 2) return;
            ParsePoseBatch(parts[1], _plankTargets);
        }

        private void HandleBarrelSync(string[] parts)
        {
            if (net == null || !net.IsClient || parts.Length < 2) return;
            ParsePoseBatch(parts[1], _barrelTargets);
        }

        private void HandleBarrelExplode(int barrelIdx)
        {
            if (levelBuilder == null || barrelIdx < 0 || barrelIdx >= levelBuilder.SyncedBarrels.Count) return;
            var rb = levelBuilder.SyncedBarrels[barrelIdx];
            if (rb == null) return;
            var eb = rb.GetComponent<ExplosiveBarrel>();
            if (eb != null) eb.DetonateFromNetwork();
        }

        private void HandleCollisionImpulse(Vector3 impulse, Vector3 worldPoint)
        {
            if (localTruck == null) return;
            var rb = localTruck.GetComponent<Rigidbody>();
            if (rb == null) return;
            Vector3 clamped = Vector3.ClampMagnitude(impulse, 26000f);
            rb.AddForceAtPosition(clamped, worldPoint, ForceMode.Impulse);
            var cam = FindFirstObjectByType<FollowCameraController>();
            if (cam != null) cam.AddShake(0.22f);
        }

        private void HandleRaceRestart(int level)
        {
            if (gameManager == null) return;
            gameManager.LoadLevel(level);
            if (gameManager.hud != null) gameManager.hud.ShowToast("RACE RESTARTED!", 1.8f);
        }

        private void HandleRemoteFinished(float elapsedTime, int stars)
        {
            _remoteFinished = true;
            _remoteFinishTime = elapsedTime;
            if (gameManager != null && gameManager.hud != null)
            {
                string who = (net != null && net.IsHost) ? "PLAYER 2" : "PLAYER 1";
                gameManager.hud.ShowToast($"{who} FINISHED {elapsedTime:F1}s!", 2.4f);
            }
        }

        private static void ParsePoseBatch(string batch, Dictionary<int, (Vector3, Quaternion)> dest)
        {
            string[] items = batch.Split(';');
            for (int i = 0; i < items.Length; i++)
            {
                string[] f = items[i].Split(',');
                if (f.Length < 8) continue;
                if (!int.TryParse(f[0], NumberStyles.Integer, Inv, out int idx)) continue;
                Vector3 p = new Vector3(PF(f[1]), PF(f[2]), PF(f[3]));
                Quaternion q = new Quaternion(PF(f[4]), PF(f[5]), PF(f[6]), PF(f[7]));
                dest[idx] = (p, q);
            }
        }

        private static float PF(string s)
        {
            return float.TryParse(s, NumberStyles.Float, Inv, out float v) ? v : 0f;
        }
    }
}
