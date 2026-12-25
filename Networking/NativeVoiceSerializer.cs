using LiteNetLib.Utils;
using SiraUtil.Logging;
using System;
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
        public const int MaxFrameBytes = 1024;
        public const string PacketTag = "MPP_VC";

        public uint Sequence { get; set; }
        public ushort SampleRate { get; set; } = 16000;
        public byte[] Data { get; set; } = Array.Empty<byte>();
        public int DataLength { get; set; }

        public void Serialize(NetDataWriter writer)
        {
            writer.Put(Sequence);
            writer.Put(SampleRate);
            int len = DataLength > MaxFrameBytes ? MaxFrameBytes : DataLength;
            writer.Put((ushort)len);
            if (len > 0)
            {
                writer.Put(Data, 0, len);
            }
        }

        public void Deserialize(NetDataReader reader)
        {
            Sequence = reader.GetUInt();
            SampleRate = reader.GetUShort();
            int len = reader.GetUShort();
            if (len > MaxFrameBytes) len = MaxFrameBytes;
            DataLength = len;
            if (len > 0)
            {
                if (Data.Length < len)
                    Data = new byte[len];
                reader.GetBytes(Data, len);
            }
        }
    }

    internal sealed class NativeVoiceSerializer : INetworkPacketSubSerializer<PlayerType>, IInitializable, IDisposable
    {
        private const int MessageTypeId = 101;

#if HAS_PACKET_PROCESSED_HANDLER
        public INetworkPacketProcessedHandler<PlayerType>? PacketProcessedHandler { get; set; }
#endif

        private readonly SessionMgr _sessionManager;
        private readonly SiraLog _log;

        public event Action<VoicePacket, PlayerType>? VoicePacketReceived;

        public NativeVoiceSerializer(SessionMgr sessionManager, SiraLog log)
        {
            _sessionManager = sessionManager;
            _log = log;
        }

        public void Initialize()
        {
#if HAS_PACKET_PROCESSED_HANDLER
            _sessionManager.RegisterSerializer((NetworkMessageType)MessageTypeId, this);
#else
            _sessionManager.RegisterSerializer((MultiplayerSessionManager.MessageType)MessageTypeId, this);
#endif
        }

        public void Dispose()
        {
#if HAS_PACKET_PROCESSED_HANDLER
            _sessionManager.UnregisterSerializer((NetworkMessageType)MessageTypeId, this);
#else
            _sessionManager.UnregisterSerializer((MultiplayerSessionManager.MessageType)MessageTypeId, this);
#endif
        }

        public void Serialize(NetDataWriter writer, INetSerializable packet)
        {
            writer.Put(VoicePacket.PacketTag);
            packet.Serialize(writer);
        }

        public void Deserialize(NetDataReader reader, int length, PlayerType data)
        {
            int startPos = reader.Position;
            string tag = reader.GetString();
            if (tag == VoicePacket.PacketTag)
            {
                try
                {
                    var packet = new VoicePacket();
                    packet.Deserialize(reader);
                    VoicePacketReceived?.Invoke(packet, data);
                }
                catch (Exception ex)
                {
                    _log.Warn($"Failed to deserialize voice packet: {ex.Message}");
                }
            }

            int consumed = reader.Position - startPos;
            if (consumed < length)
                reader.SkipBytes(length - consumed);
        }

        public bool HandlesType(Type type)
        {
            return type == typeof(VoicePacket);
        }
    }
}
