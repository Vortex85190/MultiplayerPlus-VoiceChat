using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using MultiplayerPlusVoiceChat.Configuration;
using MultiplayerPlusVoiceChat.Networking;
using SiraUtil.Logging;
using UnityEngine;
using UnityEngine.XR;
using Zenject;
#if BS_1_47
using SessionMgr = IBeatSaberMultiplayerSessionManager;
using PlayerType = IBeatSaberConnectedPlayer;
#else
using SessionMgr = IMultiplayerSessionManager;
using PlayerType = IConnectedPlayer;
#endif

namespace MultiplayerPlusVoiceChat.Audio
{
    internal readonly struct RemotePlayerVoiceInfo
    {
        public readonly string UserId;
        public readonly string UserName;
        public readonly bool IsSpeaking;
        public readonly float Volume;
        public readonly bool Muted;

        public RemotePlayerVoiceInfo(string userId, string userName, bool isSpeaking, float volume, bool muted)
        {
            UserId = userId;
            UserName = userName;
            IsSpeaking = isSpeaking;
            Volume = volume;
            Muted = muted;
        }
    }

    internal sealed class VoiceManager : IInitializable, ITickable, IDisposable
    {
        private const int TargetSampleRate = 16000;
        private const int FrameSamples = 320;
        private const int MaxRemotePlayers = 32;

        private readonly SessionMgr _sessionManager;
        private readonly NativeVoiceSerializer _serializer;
        private readonly VoiceCrypto _crypto;
        private readonly SiraLog _log;

        private readonly Dictionary<string, VoicePlayer> _players = new(StringComparer.Ordinal);
        private readonly List<float> _resampleBuffer = new(2048);
        private readonly float[] _frameFloat = new float[FrameSamples];
        private readonly byte[] _frameEncoded = new byte[FrameSamples];
        private readonly byte[] _frameEncrypted = new byte[VoiceCrypto.MaxEnvelopeBytes];
        private readonly float[] _decodeBuffer = new float[VoicePacket.MaxFrameBytes];

        private GameObject? _rootObject;
        private AudioClip? _micClip;
        private string? _activeMicDevice;
        private int _micSampleRate = 48000;
        private int _lastMicPos;
        private float[] _micReadBuffer = new float[4800];
        private uint _sequence;
        private float _vadHangoverTimer;
        private float _resampleAccum;
        private bool _wasTransmitting;
        private bool _localMicTestActive;

        public float CurrentMicLevel { get; private set; }
        public bool IsTransmitting { get; private set; }
        public bool IsMicCapturing => _micClip != null;
        public bool IsInMultiplayerSession => _sessionManager.isConnected;
        public bool IsE2eeEnabled => _crypto.IsEnabled;
        public bool LocalMicTestActive => _localMicTestActive;

        public event Action? PlayersChanged;

        public VoiceManager(
            SessionMgr sessionManager,
            NativeVoiceSerializer serializer,
            VoiceCrypto crypto,
            SiraLog log)
        {
            _sessionManager = sessionManager;
            _serializer = serializer;
            _crypto = crypto;
            _log = log;
            _sequence = GenerateRandomSequence();
        }

        public void Initialize()
        {
            _rootObject = new GameObject("MultiplayerPlusVoiceChat_AudioRoot");
            UnityEngine.Object.DontDestroyOnLoad(_rootObject);

            _serializer.VoicePacketReceived += OnVoicePacketReceived;
            _sessionManager.playerConnectedEvent += OnPlayerConnected;
            _sessionManager.playerDisconnectedEvent += OnPlayerDisconnected;
            _sessionManager.disconnectedEvent += OnSessionDisconnected;

            // Privacy: NEVER start capturing the microphone outside a multiplayer session (unless user enables local test)
            SyncMicrophoneState();

            _log.Info("MultiplayerPlus-VoiceChat VoiceManager initialized.");
        }

        public void Dispose()
        {
            StopMicrophone();

            _serializer.VoicePacketReceived -= OnVoicePacketReceived;
            _sessionManager.playerConnectedEvent -= OnPlayerConnected;
            _sessionManager.playerDisconnectedEvent -= OnPlayerDisconnected;
            _sessionManager.disconnectedEvent -= OnSessionDisconnected;

            ClearAllPlayers();
            _serializer.ClearSenderStates();
            Array.Clear(_decodeBuffer, 0, _decodeBuffer.Length);

            if (_rootObject != null)
            {
                UnityEngine.Object.Destroy(_rootObject);
                _rootObject = null;
            }
        }

        public void SetRoomPassphrase(string? passphrase)
        {
            _crypto.SetPassphrase(passphrase);
            ClearCaptureBuffers();
            _serializer.ClearSenderStates();
            _sequence = GenerateRandomSequence();
        }

        public string GetRoomPassphraseForUi() => _crypto.GetPassphraseForUi();

        public void SetLocalMicTestActive(bool active)
        {
            _localMicTestActive = active;
            SyncMicrophoneState();
        }

        public static List<string> GetAvailableMicrophones()
        {
            var list = new List<string> { PluginConfig.DefaultMicOption };
            try
            {
                foreach (var dev in Microphone.devices)
                {
                    if (!string.IsNullOrWhiteSpace(dev) && !list.Contains(dev))
                        list.Add(dev);
                }
            }
            catch (Exception ex)
            {
                Plugin.Log.Warn($"Failed to enumerate microphones: {ex.Message}");
            }
            return list;
        }

        public void RestartMicrophone()
        {
            StopMicrophone();
            SyncMicrophoneState();
        }

        public void SyncMicrophoneState()
        {
            bool shouldCapture =
                PluginConfig.Instance.Enabled &&
                !PluginConfig.Instance.SelfMuted &&
                (_sessionManager.isConnected || _localMicTestActive);

            if (shouldCapture)
            {
                if (_micClip == null)
                    StartMicrophone();
            }
            else if (_micClip != null)
            {
                StopMicrophone();
            }
        }

        private void StartMicrophone()
        {
            try
            {
                var devices = Microphone.devices;
                if (devices == null || devices.Length == 0)
                    return;

                string configured = PluginConfig.Instance.MicrophoneDevice;
                string? targetDevice = null;
                if (!string.IsNullOrEmpty(configured) &&
                    !string.Equals(configured, PluginConfig.DefaultMicOption, StringComparison.OrdinalIgnoreCase) &&
                    devices.Contains(configured))
                {
                    targetDevice = configured;
                }

                Microphone.GetDeviceCaps(targetDevice, out int minFreq, out int maxFreq);
                int freq = 48000;
                if (minFreq > 0 && maxFreq > 0)
                {
                    freq = (TargetSampleRate >= minFreq && TargetSampleRate <= maxFreq)
                        ? TargetSampleRate
                        : Math.Clamp(48000, minFreq, maxFreq);
                }

                _micClip = Microphone.Start(targetDevice, true, 1, freq);
                if (_micClip == null) return;

                _activeMicDevice = targetDevice;
                _micSampleRate = _micClip.frequency > 0 ? _micClip.frequency : freq;
                _lastMicPos = 0;
                ClearCaptureBuffers();

                if (_micReadBuffer.Length < _micSampleRate)
                    _micReadBuffer = new float[_micSampleRate];
            }
            catch (Exception ex)
            {
                _log.Error($"Failed to start microphone: {ex.Message}");
            }
        }

        private void StopMicrophone()
        {
            try
            {
                if (_micClip != null)
                {
                    Microphone.End(_activeMicDevice);
                    UnityEngine.Object.Destroy(_micClip);
                    _micClip = null;
                }
            }
            catch { }

            _activeMicDevice = null;
            CurrentMicLevel = 0f;
            IsTransmitting = false;
            _wasTransmitting = false;
            ClearCaptureBuffers();
        }

        private void ClearCaptureBuffers()
        {
            _resampleBuffer.Clear();
            _resampleAccum = 0f;
            _vadHangoverTimer = 0f;
            Array.Clear(_frameFloat, 0, _frameFloat.Length);
            Array.Clear(_frameEncoded, 0, _frameEncoded.Length);
            Array.Clear(_frameEncrypted, 0, _frameEncrypted.Length);
            Array.Clear(_micReadBuffer, 0, _micReadBuffer.Length);
        }

        private static uint GenerateRandomSequence()
        {
            byte[] b = new byte[4];
            using var rng = RandomNumberGenerator.Create();
            rng.GetBytes(b);
            return BitConverter.ToUInt32(b, 0);
        }

        public void Tick()
        {
            SyncMicrophoneState();

            if (_micClip == null || !Microphone.IsRecording(_activeMicDevice))
                return;

            int currentPos = Microphone.GetPosition(_activeMicDevice);
            if (currentPos < 0 || currentPos == _lastMicPos)
                return;

            int samplesAvailable = currentPos >= _lastMicPos
                ? currentPos - _lastMicPos
                : (_micClip.samples - _lastMicPos) + currentPos;

            if (samplesAvailable <= 0)
                return;

            if (samplesAvailable > _micReadBuffer.Length)
                _micReadBuffer = new float[samplesAvailable];

            _micClip.GetData(_micReadBuffer, _lastMicPos);
            _lastMicPos = currentPos;

            float gain = PluginConfig.Instance.MicGain;
            float sumSq = 0f;
            int channels = _micClip.channels > 0 ? _micClip.channels : 1;
            float ratio = (float)_micSampleRate / TargetSampleRate;
            int monoFrames = samplesAvailable / channels;

            for (int i = 0; i < monoFrames; i++)
            {
                float s = Math.Clamp(_micReadBuffer[i * channels] * gain, -1f, 1f);
                sumSq += s * s;
            }

            float rms = monoFrames > 0 ? Mathf.Sqrt(sumSq / monoFrames) : 0f;
            CurrentMicLevel = Mathf.Lerp(CurrentMicLevel, rms, 0.5f);

            bool shouldTransmit = !PluginConfig.Instance.SelfMuted && _sessionManager.isConnected;
            if (shouldTransmit)
            {
                if (PluginConfig.Instance.PushToTalk)
                {
                    shouldTransmit = IsPushToTalkHeld();
                }
                else
                {
                    if (rms >= PluginConfig.Instance.VadThreshold)
                        _vadHangoverTimer = 0.25f;
                    else
                        _vadHangoverTimer = Math.Max(0f, _vadHangoverTimer - Time.unscaledDeltaTime);

                    shouldTransmit = _vadHangoverTimer > 0f;
                }
            }

            // Never retain audio samples across muted/unmuted, PTT, or session boundaries!
            if (!shouldTransmit)
            {
                if (_wasTransmitting || _resampleBuffer.Count > 0)
                    ClearCaptureBuffers();
                else
                    Array.Clear(_micReadBuffer, 0, Math.Min(samplesAvailable, _micReadBuffer.Length));

                IsTransmitting = false;
                _wasTransmitting = false;
                return;
            }

            if (!_wasTransmitting)
            {
                _resampleBuffer.Clear();
                _resampleAccum = 0f;
            }

            _wasTransmitting = true;
            IsTransmitting = true;

            for (int i = 0; i < monoFrames; i++)
            {
                float s = Math.Clamp(_micReadBuffer[i * channels] * gain, -1f, 1f);
                _resampleAccum += 1f;
                if (_resampleAccum >= ratio)
                {
                    _resampleAccum -= ratio;
                    _resampleBuffer.Add(s);
                }
            }

            // Immediately wipe raw capture read buffer
            Array.Clear(_micReadBuffer, 0, Math.Min(samplesAvailable, _micReadBuffer.Length));

            while (_resampleBuffer.Count >= FrameSamples)
            {
                for (int i = 0; i < FrameSamples; i++)
                    _frameFloat[i] = _resampleBuffer[i];

                MuLawCodec.Encode(_frameFloat, _frameEncoded, 0, FrameSamples);
                uint seq = _sequence++;

                if (_crypto.IsEnabled)
                {
                    string localUserId = _sessionManager.localPlayer?.userId ?? string.Empty;
                    if (_crypto.TryEncrypt(
                            _frameEncoded, 0, FrameSamples,
                            localUserId, seq, TargetSampleRate,
                            _frameEncrypted, out int envLen))
                    {
                        var packet = new VoicePacket
                        {
                            Sequence = seq,
                            SampleRate = TargetSampleRate,
                            Data = _frameEncrypted,
                            DataLength = envLen,
                            IsEncrypted = true
                        };
                        _sessionManager.SendUnreliable(packet);
                        Array.Clear(_frameEncrypted, 0, envLen);
                    }
                }
                else
                {
                    var packet = new VoicePacket
                    {
                        Sequence = seq,
                        SampleRate = TargetSampleRate,
                        Data = _frameEncoded,
                        DataLength = FrameSamples,
                        IsEncrypted = false
                    };
                    _sessionManager.SendUnreliable(packet);
                }

                Array.Clear(_frameFloat, 0, _frameFloat.Length);
                Array.Clear(_frameEncoded, 0, _frameEncoded.Length);
                _resampleBuffer.RemoveRange(0, FrameSamples);
            }
        }

        private static bool IsPushToTalkHeld()
        {
            if (Input.GetKey(KeyCode.V))
                return true;

            try
            {
                var leftHand = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
                if (leftHand.isValid && leftHand.TryGetFeatureValue(CommonUsages.secondaryButton, out bool yPressed) && yPressed)
                    return true;
            }
            catch { }

            return false;
        }

        private bool IsCurrentLobbyPlayer(string userId)
        {
            var connected = _sessionManager.connectedPlayers;
            if (connected == null) return false;
            for (int i = 0; i < connected.Count; i++)
            {
                var p = connected[i];
                if (p != null && !p.isMe && p.isConnected && string.Equals(p.userId, userId, StringComparison.Ordinal))
                    return true;
            }
            return false;
        }

        private void OnVoicePacketReceived(VoicePacket packet, PlayerType sender)
        {
            if (!PluginConfig.Instance.Enabled || PluginConfig.Instance.MuteAllRemote || !_sessionManager.isConnected)
                return;

            if (sender == null || sender.isMe || !sender.isConnected || string.IsNullOrEmpty(sender.userId))
                return;

            if (packet.DataLength <= 0 || packet.SampleRate < VoicePacket.MinSampleRate || packet.SampleRate > VoicePacket.MaxSampleRate)
                return;

            // Verify sender genuinely belongs to the current active lobby
            if (!IsCurrentLobbyPlayer(sender.userId))
                return;

            var player = GetOrCreateVoicePlayer(sender);
            if (player == null || player.Muted)
                return;

            int count = Math.Min(packet.DataLength, _decodeBuffer.Length);
            MuLawCodec.Decode(packet.Data, 0, count, _decodeBuffer);
            player.PushSamples(_decodeBuffer, count, packet.SampleRate);
            Array.Clear(_decodeBuffer, 0, count);
        }

        private VoicePlayer? GetOrCreateVoicePlayer(PlayerType connectedPlayer)
        {
            if (string.IsNullOrEmpty(connectedPlayer.userId))
                return null;

            if (_players.TryGetValue(connectedPlayer.userId, out var existing) && existing != null)
            {
                existing.UserName = connectedPlayer.userName ?? string.Empty;
                return existing;
            }

            if (_players.Count >= MaxRemotePlayers)
                return null;

            // Do NOT embed raw userName or userId inside Unity GameObject names
            string anonTag = PluginConfig.HashUserId(connectedPlayer.userId).Substring(0, 12);
            var go = new GameObject($"VoicePlayer_{anonTag}");
            if (_rootObject != null)
                go.transform.SetParent(_rootObject.transform, false);
            else
                UnityEngine.Object.DontDestroyOnLoad(go);

            var vp = go.AddComponent<VoicePlayer>();
            vp.Setup(connectedPlayer.userId, connectedPlayer.userName ?? string.Empty);

            // Read-only lookup: never records encountered players' IDs to disk unless user edits them
            var (vol, muted) = PluginConfig.Instance.GetPlayerSettingsSnapshot(connectedPlayer.userId);
            vp.Volume = PluginConfig.Instance.MasterVolume * vol;
            vp.Muted = PluginConfig.Instance.MuteAllRemote || muted;

            _players[connectedPlayer.userId] = vp;
            return vp;
        }

        private void OnPlayerConnected(PlayerType player)
        {
            if (player != null && !player.isMe && !string.IsNullOrEmpty(player.userId))
            {
                GetOrCreateVoicePlayer(player);
                PlayersChanged?.Invoke();
            }
        }

        private void OnPlayerDisconnected(PlayerType player)
        {
            if (player != null && !string.IsNullOrEmpty(player.userId))
            {
                _serializer.RemoveSenderState(player.userId);
                if (_players.TryGetValue(player.userId, out var vp))
                {
                    if (vp != null) UnityEngine.Object.Destroy(vp.gameObject);
                    _players.Remove(player.userId);
                }
                PlayersChanged?.Invoke();
            }
        }

        private void OnSessionDisconnected(DisconnectedReason reason)
        {
            StopMicrophone();
            ClearAllPlayers();
            _serializer.ClearSenderStates();
            _sequence = GenerateRandomSequence();
            PlayersChanged?.Invoke();
        }

        private void ClearAllPlayers()
        {
            foreach (var vp in _players.Values)
            {
                if (vp != null) UnityEngine.Object.Destroy(vp.gameObject);
            }
            _players.Clear();
        }

        public List<RemotePlayerVoiceInfo> GetConnectedPlayers()
        {
            var result = new List<RemotePlayerVoiceInfo>();
            var connected = _sessionManager.connectedPlayers;
            if (connected == null)
                return result;

            foreach (var p in connected)
            {
                if (p == null || p.isMe || string.IsNullOrEmpty(p.userId)) continue;
                var vp = GetOrCreateVoicePlayer(p);
                var (vol, muted) = PluginConfig.Instance.GetPlayerSettingsSnapshot(p.userId);
                result.Add(new RemotePlayerVoiceInfo(
                    p.userId,
                    p.userName ?? string.Empty,
                    vp != null && vp.IsSpeaking,
                    vol,
                    muted));
            }
            return result;
        }

        public void SetPlayerVolume(string userId, float volume)
        {
            volume = Math.Clamp(volume, 0f, 2f);
            PluginConfig.Instance.SetPlayerVolume(userId, volume);

            if (_players.TryGetValue(userId, out var vp) && vp != null)
                vp.Volume = PluginConfig.Instance.MasterVolume * volume;
        }

        public void SetPlayerMuted(string userId, bool muted)
        {
            PluginConfig.Instance.SetPlayerMuted(userId, muted);

            if (_players.TryGetValue(userId, out var vp) && vp != null)
                vp.Muted = PluginConfig.Instance.MuteAllRemote || muted;
        }

        public void RefreshAllPlayerVolumes()
        {
            foreach (var kv in _players)
            {
                if (kv.Value == null) continue;
                var (vol, muted) = PluginConfig.Instance.GetPlayerSettingsSnapshot(kv.Key);
                kv.Value.Volume = PluginConfig.Instance.MasterVolume * vol;
                kv.Value.Muted = PluginConfig.Instance.MuteAllRemote || muted;
            }
        }
    }
}
