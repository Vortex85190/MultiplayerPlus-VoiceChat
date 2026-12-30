using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using IPA.Config.Stores;
using IPA.Config.Stores.Attributes;
using IPA.Config.Stores.Converters;

[assembly: InternalsVisibleTo(GeneratedStore.AssemblyVisibilityTarget)]
namespace MultiplayerPlusVoiceChat.Configuration
{
    public class PlayerVoiceSettings
    {
        public virtual float Volume { get; set; } = 1.0f;
        public virtual bool Muted { get; set; } = false;
    }

    internal class PluginConfig
    {
        public static PluginConfig Instance { get; set; } = null!;

        public const string DefaultMicOption = "Par défaut (Système)";
        private const string HashedKeyPrefix = "h:";
        private readonly object _settingsLock = new();

        public virtual bool Enabled { get; set; } = true;
        public virtual string MicrophoneDevice { get; set; } = DefaultMicOption;
        public virtual bool SelfMuted { get; set; } = false;
        public virtual bool PushToTalk { get; set; } = false;
        public virtual float VadThreshold { get; set; } = 0.015f;
        public virtual float MicGain { get; set; } = 1.0f;
        public virtual float MasterVolume { get; set; } = 1.0f;
        public virtual bool MuteAllRemote { get; set; } = false;

        // Per-player settings keyed ONLY by truncated SHA-256 hash of userId (never raw userIds on disk!)
        // Entries are persisted ONLY when the user explicitly customizes volume (!= 1.0) or mute (true).
        [UseConverter(typeof(DictionaryConverter<PlayerVoiceSettings>))]
        public virtual Dictionary<string, PlayerVoiceSettings> PlayerSettings { get; set; } = new();

        public static string HashUserId(string? userId)
        {
            if (string.IsNullOrEmpty(userId))
                return "0000000000000000";

            using var sha = SHA256.Create();
            byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes("MPPVC-ID:" + userId));
            var sb = new StringBuilder(32);
            for (int i = 0; i < 16; i++)
                sb.Append(hash[i].ToString("x2"));
            return sb.ToString();
        }

        private static string GetStorageKey(string userId) => HashedKeyPrefix + HashUserId(userId);

        /// <summary>
        /// Read-only lookup: never creates or persists an entry for encountered players!
        /// </summary>
        public (float Volume, bool Muted) GetPlayerSettingsSnapshot(string? userId)
        {
            if (string.IsNullOrEmpty(userId))
                return (1.0f, false);

            lock (_settingsLock)
            {
                string key = GetStorageKey(userId);
                if (PlayerSettings != null && PlayerSettings.TryGetValue(key, out var settings) && settings != null)
                {
                    return (Math.Clamp(settings.Volume, 0f, 2f), settings.Muted);
                }
            }
            return (1.0f, false);
        }

        public void SetPlayerVolume(string? userId, float volume)
        {
            if (string.IsNullOrEmpty(userId)) return;
            float clamped = Math.Clamp(volume, 0f, 2f);
            bool modified = false;

            lock (_settingsLock)
            {
                PlayerSettings ??= new Dictionary<string, PlayerVoiceSettings>();
                string key = GetStorageKey(userId);
                bool has = PlayerSettings.TryGetValue(key, out var settings) && settings != null;
                bool muted = has && settings!.Muted;

                if (Math.Abs(clamped - 1.0f) < 0.001f && !muted)
                {
                    if (has) { PlayerSettings.Remove(key); modified = true; }
                }
                else
                {
                    if (!has)
                    {
                        settings = new PlayerVoiceSettings();
                        PlayerSettings[key] = settings;
                    }
                    settings!.Volume = clamped;
                    modified = true;
                }
            }

            if (modified) Changed();
        }

        public void SetPlayerMuted(string? userId, bool muted)
        {
            if (string.IsNullOrEmpty(userId)) return;
            bool modified = false;

            lock (_settingsLock)
            {
                PlayerSettings ??= new Dictionary<string, PlayerVoiceSettings>();
                string key = GetStorageKey(userId);
                bool has = PlayerSettings.TryGetValue(key, out var settings) && settings != null;
                float vol = has ? settings!.Volume : 1.0f;

                if (!muted && Math.Abs(vol - 1.0f) < 0.001f)
                {
                    if (has) { PlayerSettings.Remove(key); modified = true; }
                }
                else
                {
                    if (!has)
                    {
                        settings = new PlayerVoiceSettings();
                        PlayerSettings[key] = settings;
                    }
                    settings!.Muted = muted;
                    modified = true;
                }
            }

            if (modified) Changed();
        }

        /// <summary>
        /// Removes any legacy plaintext userId keys from disk config so historical player IDs are not retained.
        /// </summary>
        public void ScrubLegacyPlaintextPlayerIds()
        {
            bool changed = false;
            lock (_settingsLock)
            {
                if (PlayerSettings == null || PlayerSettings.Count == 0)
                    return;

                var toRemove = new List<string>();
                foreach (var kv in PlayerSettings)
                {
                    if (!kv.Key.StartsWith(HashedKeyPrefix, StringComparison.Ordinal))
                        toRemove.Add(kv.Key);
                }

                for (int i = 0; i < toRemove.Count; i++)
                {
                    PlayerSettings.Remove(toRemove[i]);
                    changed = true;
                }
            }

            if (changed) Changed();
        }

        public virtual void Changed()
        {
        }
    }
}
