using LiteNetLib.Utils;
using SiraUtil.Logging;
using System;
using System.Collections.Generic;
using System.Text;
using Zenject;
#if BS_1_47
using SessionMgr = IBeatSaberMultiplayerSessionManager;
using PlayerType = IBeatSaberConnectedPlayer;
#else
using SessionMgr = IMultiplayerSessionManager;
using PlayerType = IConnectedPlayer;
#endif

namespace MultiplayerPlusVoiceChat.Networking
{
    public class VoicePacket : INetSerializable
    {
        public const int MaxFrameBytes = 480;
        public const int MinSampleRate = 8000;
        public const int MaxSampleRate = 48000;
        public const string PacketTag = "MPP_VC";
        public const string EncryptedPacketTag = "MPP_VC2";

        public uint Sequence { get; set; }
        public ushort SampleRate { get; set; } = 16000;
        public byte[] Data { get; set; } = Array.Empty<byte>();
        public int DataLength { get; set; }
        public bool IsEncrypted { get; set; }

        public void Serialize(NetDataWriter writer)
        {
            writer.Put(Sequence);
            writer.Put(SampleRate);
            int maxAllowed = IsEncrypted ? VoiceCrypto.MaxEnvelopeBytes : MaxFrameBytes;
            int available = Data != null ? Data.Length : 0;
            int len = DataLength < 0 ? 0 : DataLength;
            if (len > maxAllowed) len = maxAllowed;
            if (len > available) len = available;

            writer.Put((ushort)len);
            if (len > 0 && Data != null)
            {
                writer.Put(Data, 0, len);
            }
        }

        public void Deserialize(NetDataReader reader)
        {
            TryDeserializeBounded(reader, reader.AvailableBytes, false);
        }

        internal bool TryDeserializeBounded(NetDataReader reader, int maxRemainingBytes, bool isEncrypted)
        {
            // Header: Sequence (4) + SampleRate (2) + Length (2) = 8 bytes
            if (maxRemainingBytes < 8 || reader.AvailableBytes < 8)
                return false;

            uint seq = reader.GetUInt();
            ushort sampleRate = reader.GetUShort();
            int len = reader.GetUShort();

            if (sampleRate < MinSampleRate || sampleRate > MaxSampleRate)
                return false;

            int maxAllowed = isEncrypted ? VoiceCrypto.MaxEnvelopeBytes : MaxFrameBytes;
            int remaining = maxRemainingBytes - 8;
            if (len < 0 || len > maxAllowed || len > remaining || len > reader.AvailableBytes)
                return false;

            if (len > 0)
            {
                if (Data == null || Data.Length < len)
                    return false;
                reader.GetBytes(Data, len);
            }

            Sequence = seq;
            SampleRate = sampleRate;
            DataLength = len;
            IsEncrypted = isEncrypted;
            return true;
        }
    }

    internal sealed class NativeVoiceSerializer : INetworkPacketSubSerializer<PlayerType>, IInitializable, IDisposable
    {
        private const int MessageTypeId = 101;
        private const int MaxTagBytes = 16;
        private const int MaxPacketsPerSecondPerSender = 100; // Normal rate at 16kHz/320 = 50 pkt/s
        private const int MaxTrackedSenders = 64;
        private const double RateWindowSeconds = 1.0;
        private const double LogThrottleSeconds = 5.0;

        private sealed class SenderGuardState
        {
            public double WindowStart;
            public int WindowCount;
            public bool HasSeq;
            public uint HighestSeq;
            public ulong ReplayMask; // Tracks last 64 sequence numbers relative to HighestSeq
        }

#if HAS_PACKET_PROCESSED_HANDLER
        public INetworkPacketProcessedHandler<PlayerType>? PacketProcessedHandler { get; set; }
#endif

        private readonly SessionMgr _sessionManager;
        private readonly VoiceCrypto _crypto;
        private readonly SiraLog _log;

        private readonly byte[] _tagScratch = new byte[MaxTagBytes];
        private readonly byte[] _rxRawBuffer = new byte[VoiceCrypto.MaxEnvelopeBytes];
        private readonly byte[] _rxPlainBuffer = new byte[VoicePacket.MaxFrameBytes];
        private readonly VoicePacket _rxPacket = new();
        private readonly Dictionary<string, SenderGuardState> _senderStates = new(StringComparer.Ordinal);
        private double _lastWarnTime = -10.0;

        public event Action<VoicePacket, PlayerType>? VoicePacketReceived;

        public NativeVoiceSerializer(SessionMgr sessionManager, VoiceCrypto crypto, SiraLog log)
        {
            _sessionManager = sessionManager;
            _crypto = crypto;
            _log = log;
            _rxPacket.Data = _rxRawBuffer;
        }

        public void Initialize()
        {
#if BS_1_47
            _sessionManager.RegisterSerializer((NetworkMessageType)MessageTypeId, this);
#else
            _sessionManager.RegisterSerializer((MultiplayerSessionManager.MessageType)MessageTypeId, this);
#endif
        }

        public void Dispose()
        {
#if BS_1_47
            _sessionManager.UnregisterSerializer((NetworkMessageType)MessageTypeId, this);
#else
            _sessionManager.UnregisterSerializer((MultiplayerSessionManager.MessageType)MessageTypeId, this);
#endif
            _senderStates.Clear();
            Array.Clear(_rxRawBuffer, 0, _rxRawBuffer.Length);
            Array.Clear(_rxPlainBuffer, 0, _rxPlainBuffer.Length);
        }

        public void RemoveSenderState(string? userId)
        {
            if (!string.IsNullOrEmpty(userId))
                _senderStates.Remove(userId);
        }

        public void ClearSenderStates()
        {
            _senderStates.Clear();
            Array.Clear(_rxRawBuffer, 0, _rxRawBuffer.Length);
            Array.Clear(_rxPlainBuffer, 0, _rxPlainBuffer.Length);
        }

        public void Serialize(NetDataWriter writer, INetSerializable packet)
        {
            if (packet is VoicePacket vp && vp.IsEncrypted)
            {
                writer.Put(VoicePacket.EncryptedPacketTag);
            }
            else
            {
                writer.Put(VoicePacket.PacketTag);
            }
            packet.Serialize(writer);
        }

        public void Deserialize(NetDataReader reader, int length, PlayerType data)
        {
            if (reader == null || length < 0)
                return;

            int startPos = reader.Position;
            int boundedLength = Math.Min(length, reader.AvailableBytes);

            try
            {
                // Ignore packets when disconnected or from invalid/local senders
                if (!_sessionManager.isConnected ||
                    data == null ||
                    data.isMe ||
                    !data.isConnected ||
                    string.IsNullOrEmpty(data.userId))
                {
                    return;
                }

                // Strictly bounded LiteNetLib string read: 4-byte LE byte length + UTF-8 bytes
                if (boundedLength < 4 || reader.AvailableBytes < 4)
                    return;

                int tagByteLen = reader.GetInt();
                int remainingAfterTagLen = boundedLength - (reader.Position - startPos);
                if (tagByteLen <= 0 || tagByteLen > MaxTagBytes || tagByteLen > remainingAfterTagLen || tagByteLen > reader.AvailableBytes)
                    return;

                reader.GetBytes(_tagScratch, tagByteLen);
                string tag = Encoding.UTF8.GetString(_tagScratch, 0, tagByteLen);

                bool isEncrypted;
                if (string.Equals(tag, VoicePacket.EncryptedPacketTag, StringComparison.Ordinal))
                {
                    isEncrypted = true;
                }
                else if (string.Equals(tag, VoicePacket.PacketTag, StringComparison.Ordinal))
                {
                    isEncrypted = false;
                }
                else
                {
                    return;
                }

                // Strict no-downgrade policy: when a room passphrase is active, drop ALL plaintext packets!
                bool cryptoActive = _crypto.IsEnabled;
                if (cryptoActive && !isEncrypted)
                    return;
                if (!cryptoActive && isEncrypted)
                    return;

                // Per-sender flood protection BEFORE decoding/decrypting
                if (!AllowSenderPacketRate(data.userId))
                    return;

                int remaining = boundedLength - (reader.Position - startPos);
                _rxPacket.Data = _rxRawBuffer;
                if (!_rxPacket.TryDeserializeBounded(reader, remaining, isEncrypted))
                {
                    LogThrottled("Rejected malformed or oversized voice packet.");
                    return;
                }

                // Pre-check replay/duplicate window WITHOUT advancing state before HMAC verification
                if (!IsSequenceAcceptable(data.userId, _rxPacket.Sequence))
                    return;

                if (isEncrypted)
                {
                    if (!_crypto.TryDecrypt(
                            _rxRawBuffer, 0, _rxPacket.DataLength,
                            data.userId, _rxPacket.Sequence, _rxPacket.SampleRate,
                            _rxPlainBuffer, out int plainLen))
                    {
                        LogThrottled("Rejected voice packet with invalid E2EE tag or key.");
                        return;
                    }

                    _rxPacket.Data = _rxPlainBuffer;
                    _rxPacket.DataLength = plainLen;
                }

                // Advance anti-replay window ONLY after authentication succeeds (prevents forged-seq DoS)
                RecordSequence(data.userId, _rxPacket.Sequence);

                VoicePacketReceived?.Invoke(_rxPacket, data);
            }
            catch (Exception ex)
            {
                LogThrottled($"Failed to deserialize voice packet: {ex.Message}");
            }
            finally
            {
                // Always wipe transient plaintext/ciphertext scratch buffers and consume exact sub-packet length
                Array.Clear(_rxPlainBuffer, 0, _rxPlainBuffer.Length);
                Array.Clear(_rxRawBuffer, 0, _rxRawBuffer.Length);
                _rxPacket.Data = _rxRawBuffer;
                _rxPacket.DataLength = 0;

                int consumed = reader.Position - startPos;
                int left = length - consumed;
                if (left > 0)
                {
                    int toSkip = Math.Min(left, reader.AvailableBytes);
                    if (toSkip > 0) reader.SkipBytes(toSkip);
                }
            }
        }

        private static double NowSeconds() =>
            System.Diagnostics.Stopwatch.GetTimestamp() / (double)System.Diagnostics.Stopwatch.Frequency;

        private bool AllowSenderPacketRate(string userId)
        {
            double now = NowSeconds();
            if (!_senderStates.TryGetValue(userId, out var state))
            {
                if (_senderStates.Count >= MaxTrackedSenders)
                    return false;
                state = new SenderGuardState { WindowStart = now, WindowCount = 0 };
                _senderStates[userId] = state;
            }

            if (now - state.WindowStart >= RateWindowSeconds)
            {
                state.WindowStart = now;
                state.WindowCount = 1;
                return true;
            }

            if (state.WindowCount >= MaxPacketsPerSecondPerSender)
                return false;

            state.WindowCount++;
            return true;
        }

        private bool IsSequenceAcceptable(string userId, uint seq)
        {
            if (!_senderStates.TryGetValue(userId, out var state))
                return false;

            if (!state.HasSeq)
                return true;

            int diff = unchecked((int)(seq - state.HighestSeq));
            if (diff > 0)
                return true;
            if (diff == 0)
                return false; // Duplicate

            int behind = -diff;
            if (behind >= 64)
                return false; // Too old / replay

            ulong bit = 1UL << behind;
            return (state.ReplayMask & bit) == 0;
        }

        private void RecordSequence(string userId, uint seq)
        {
            if (!_senderStates.TryGetValue(userId, out var state))
                return;

            if (!state.HasSeq)
            {
                state.HasSeq = true;
                state.HighestSeq = seq;
                state.ReplayMask = 1UL;
                return;
            }

            int diff = unchecked((int)(seq - state.HighestSeq));
            if (diff > 0)
            {
                state.ReplayMask = diff >= 64 ? 1UL : (state.ReplayMask << diff) | 1UL;
                state.HighestSeq = seq;
            }
            else if (diff < 0)
            {
                int behind = -diff;
                if (behind < 64)
                    state.ReplayMask |= 1UL << behind;
            }
        }

        private void LogThrottled(string message)
        {
            double now = NowSeconds();
            if (now - _lastWarnTime >= LogThrottleSeconds)
            {
                _lastWarnTime = now;
                _log.Warn(message);
            }
        }

        public bool HandlesType(Type type)
        {
            return type == typeof(VoicePacket);
        }
    }
}
