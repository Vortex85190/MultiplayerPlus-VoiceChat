using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using BeatSaberMarkupLanguage.Attributes;
using BeatSaberMarkupLanguage.GameplaySetup;
using BeatSaberMarkupLanguage.Settings;
using MultiplayerPlusVoiceChat.Audio;
using MultiplayerPlusVoiceChat.Configuration;
using Zenject;

namespace MultiplayerPlusVoiceChat.UI
{
    internal sealed class VoiceSettingsHost : INotifyPropertyChanged, IInitializable, IDisposable
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        private const string NoPlayersOption = "(Aucun autre joueur connecté)";

        private readonly BSMLSettings _bsmlSettings;
        private readonly GameplaySetup _gameplaySetup;
        private readonly VoiceManager _voiceManager;

        private List<object> _micOptions = new() { PluginConfig.DefaultMicOption };
        private List<object> _playerOptions = new() { NoPlayersOption };
        private readonly Dictionary<string, string> _displayToUserId = new(StringComparer.Ordinal);
        private string _selectedPlayerDisplay = NoPlayersOption;
        private bool _registeredSettings;
        private bool _registeredTab;

        public VoiceSettingsHost(
            BSMLSettings bsmlSettings,
            GameplaySetup gameplaySetup,
            VoiceManager voiceManager)
        {
            _bsmlSettings = bsmlSettings;
            _gameplaySetup = gameplaySetup;
            _voiceManager = voiceManager;
            RefreshMicrophones(notify: false);
            RefreshPlayers(notify: false);
        }

        public void Initialize()
        {
            try
            {
                _bsmlSettings.AddSettingsMenu(
                    "Multiplayer+ Voice Chat",
                    "MultiplayerPlusVoiceChat.UI.VoiceSettings.bsml",
                    this);
                _registeredSettings = true;
            }
            catch (Exception ex)
            {
                Plugin.Log.Error($"Failed to register BSMLSettings for MultiplayerPlusVoiceChat: {ex}");
            }

            try
            {
                _gameplaySetup.AddTab(
                    "Voice Chat+",
                    "MultiplayerPlusVoiceChat.UI.VoiceLobby.bsml",
                    this,
                    MenuType.Online);
                _registeredTab = true;
            }
            catch (Exception ex)
            {
                Plugin.Log.Error($"Failed to register GameplaySetup tab for MultiplayerPlusVoiceChat: {ex}");
            }

            _voiceManager.PlayersChanged += OnPlayersChanged;
        }

        public void Dispose()
        {
            _voiceManager.PlayersChanged -= OnPlayersChanged;
            _voiceManager.SetLocalMicTestActive(false);

            if (_registeredSettings)
            {
                try { _bsmlSettings.RemoveSettingsMenu(this); } catch { }
                _registeredSettings = false;
            }

            if (_registeredTab)
            {
                try { _gameplaySetup.RemoveTab("Voice Chat+"); } catch { }
                _registeredTab = false;
            }
        }

        private void OnPlayersChanged() => RefreshPlayers(notify: true);

        [UIValue("enabled")]
        public bool Enabled
        {
            get => PluginConfig.Instance.Enabled;
            set
            {
                if (PluginConfig.Instance.Enabled == value) return;
                PluginConfig.Instance.Enabled = value;
                PluginConfig.Instance.Changed();
                _voiceManager.RestartMicrophone();
                Notify();
                Notify(nameof(MicStatusText));
            }
        }

        [UIValue("self-muted")]
        public bool SelfMuted
        {
            get => PluginConfig.Instance.SelfMuted;
            set
            {
                if (PluginConfig.Instance.SelfMuted == value) return;
                PluginConfig.Instance.SelfMuted = value;
                PluginConfig.Instance.Changed();
                _voiceManager.SyncMicrophoneState();
                Notify();
                Notify(nameof(MicStatusText));
            }
        }

        [UIValue("local-mic-test")]
        public bool LocalMicTest
        {
            get => _voiceManager.LocalMicTestActive;
            set
            {
                _voiceManager.SetLocalMicTestActive(value);
                Notify();
                Notify(nameof(MicStatusText));
            }
        }

        [UIValue("mute-all-remote")]
        public bool MuteAllRemote
        {
            get => PluginConfig.Instance.MuteAllRemote;
            set
            {
                if (PluginConfig.Instance.MuteAllRemote == value) return;
                PluginConfig.Instance.MuteAllRemote = value;
                PluginConfig.Instance.Changed();
                _voiceManager.RefreshAllPlayerVolumes();
                Notify();
            }
        }

        [UIValue("push-to-talk")]
        public bool PushToTalk
        {
            get => PluginConfig.Instance.PushToTalk;
            set
            {
                if (PluginConfig.Instance.PushToTalk == value) return;
                PluginConfig.Instance.PushToTalk = value;
                PluginConfig.Instance.Changed();
                Notify();
                Notify(nameof(MicStatusText));
            }
        }

        [UIValue("vad-threshold")]
        public float VadThreshold
        {
            get => PluginConfig.Instance.VadThreshold;
            set { PluginConfig.Instance.VadThreshold = value; PluginConfig.Instance.Changed(); Notify(); }
        }

        [UIValue("mic-gain")]
        public float MicGain
        {
            get => PluginConfig.Instance.MicGain;
            set { PluginConfig.Instance.MicGain = value; PluginConfig.Instance.Changed(); Notify(); }
        }

        [UIValue("master-volume")]
        public float MasterVolume
        {
            get => PluginConfig.Instance.MasterVolume;
            set
            {
                PluginConfig.Instance.MasterVolume = value;
                PluginConfig.Instance.Changed();
                _voiceManager.RefreshAllPlayerVolumes();
                Notify();
            }
        }

        [UIValue("room-passphrase")]
        public string RoomPassphrase
        {
            get => _voiceManager.GetRoomPassphraseForUi();
            set
            {
                _voiceManager.SetRoomPassphrase(value);
                Notify();
                Notify(nameof(SecurityStatusText));
            }
        }

        [UIValue("security-status-text")]
        public string SecurityStatusText =>
            _voiceManager.IsE2eeEnabled
                ? "Sécurité : Chiffré E2EE (AES-256 + HMAC, mémoire uniquement)"
                : "Sécurité : Salon ouvert (non chiffré E2EE — entrez un code commun)";

        [UIValue("mic-options")]
        public List<object> MicOptions
        {
            get => _micOptions;
            set { _micOptions = value; Notify(); }
        }

        [UIValue("mic-device")]
        public string MicDevice
        {
            get
            {
                var current = PluginConfig.Instance.MicrophoneDevice;
                return _micOptions.Contains(current) ? current : PluginConfig.DefaultMicOption;
            }
            set
            {
                PluginConfig.Instance.MicrophoneDevice = value;
                PluginConfig.Instance.Changed();
                _voiceManager.RestartMicrophone();
                Notify();
            }
        }

        [UIValue("mic-status-text")]
        public string MicStatusText
        {
            get
            {
                if (!PluginConfig.Instance.Enabled) return "Chat vocal désactivé (micro coupé)";
                if (PluginConfig.Instance.SelfMuted) return "Micro : MUTE (capture coupée)";
                if (!_voiceManager.IsInMultiplayerSession && !_voiceManager.LocalMicTestActive)
                    return "Hors session : capture micro coupée";
                string mode = PluginConfig.Instance.PushToTalk ? "Push-to-Talk (V / Bouton Y)" : "Détection vocale (VAD)";
                int lvl = (int)Math.Clamp(_voiceManager.CurrentMicLevel * 100f, 0f, 100f);
                return $"{mode} | Niveau micro : {lvl}%";
            }
        }

        [UIValue("player-options")]
        public List<object> PlayerOptions
        {
            get => _playerOptions;
            set { _playerOptions = value; Notify(); }
        }

        [UIValue("selected-player")]
        public string SelectedPlayer
        {
            get => _selectedPlayerDisplay;
            set
            {
                _selectedPlayerDisplay = value;
                Notify();
                Notify(nameof(SelectedPlayerMuted));
                Notify(nameof(SelectedPlayerVolume));
            }
        }

        private string? GetSelectedUserId() =>
            _displayToUserId.TryGetValue(_selectedPlayerDisplay, out var uid) ? uid : null;

        [UIValue("selected-player-muted")]
        public bool SelectedPlayerMuted
        {
            get
            {
                var uid = GetSelectedUserId();
                return uid != null && PluginConfig.Instance.GetPlayerSettingsSnapshot(uid).Muted;
            }
            set
            {
                var uid = GetSelectedUserId();
                if (uid == null) return;
                _voiceManager.SetPlayerMuted(uid, value);
                Notify();
                Notify(nameof(LobbySummaryText));
            }
        }

        [UIValue("selected-player-volume")]
        public float SelectedPlayerVolume
        {
            get
            {
                var uid = GetSelectedUserId();
                return uid != null ? PluginConfig.Instance.GetPlayerSettingsSnapshot(uid).Volume : 1.0f;
            }
            set
            {
                var uid = GetSelectedUserId();
                if (uid == null) return;
                _voiceManager.SetPlayerVolume(uid, value);
                Notify();
                Notify(nameof(LobbySummaryText));
            }
        }

        [UIValue("lobby-summary-text")]
        public string LobbySummaryText
        {
            get
            {
                var players = _voiceManager.GetConnectedPlayers();
                if (players.Count == 0)
                    return "Aucun autre joueur dans la session multijoueur.";

                var parts = players.Select(p =>
                {
                    string safeName = SanitizeDisplayName(p.UserName, p.UserId);
                    string state = p.Muted ? "MUTE" : (p.IsSpeaking ? "PARLE" : $"{(int)(p.Volume * 100)}%");
                    return $"{safeName} [{state}]";
                });
                return string.Join("  |  ", parts);
            }
        }

        [UIAction("refresh-mics")]
        public void RefreshMicsAction() => RefreshMicrophones(notify: true);

        [UIAction("refresh-players")]
        public void RefreshPlayersAction() => RefreshPlayers(notify: true);

        [UIAction("clear-passphrase")]
        public void ClearPassphraseAction()
        {
            RoomPassphrase = string.Empty;
        }

        [UIAction("percent-formatter")]
        public string PercentFormatter(float value) => $"{(int)Math.Round(value * 100f)}%";

        private static string SanitizeDisplayName(string? rawName, string userId)
        {
            string shortHash = PluginConfig.HashUserId(userId).Substring(0, 6);
            if (string.IsNullOrWhiteSpace(rawName))
                return $"Joueur-{shortHash}";

            var sb = new StringBuilder(Math.Min(rawName.Length, 32));
            foreach (char ch in rawName)
            {
                // Strip control chars and TMP rich-text tag delimiters to prevent UI injection/spoofing
                if (char.IsControl(ch) || ch == '<' || ch == '>')
                    continue;
                sb.Append(ch);
                if (sb.Length >= 32)
                    break;
            }

            string cleaned = sb.ToString().Trim();
            return cleaned.Length > 0 ? cleaned : $"Joueur-{shortHash}";
        }

        private void RefreshMicrophones(bool notify)
        {
            _micOptions = VoiceManager.GetAvailableMicrophones().Cast<object>().ToList();
            if (notify)
            {
                Notify(nameof(MicOptions));
                Notify(nameof(MicDevice));
                Notify(nameof(MicStatusText));
            }
        }

        private void RefreshPlayers(bool notify)
        {
            var players = _voiceManager.GetConnectedPlayers();
            _displayToUserId.Clear();

            if (players.Count == 0)
            {
                _playerOptions = new List<object> { NoPlayersOption };
                _selectedPlayerDisplay = NoPlayersOption;
            }
            else
            {
                var opts = new List<object>();
                foreach (var p in players)
                {
                    string baseLabel = SanitizeDisplayName(p.UserName, p.UserId);
                    string shortHash = PluginConfig.HashUserId(p.UserId).Substring(0, 6);
                    string label = baseLabel;
                    if (_displayToUserId.ContainsKey(label))
                        label = $"{baseLabel} ({shortHash})";
                    int suffix = 2;
                    while (_displayToUserId.ContainsKey(label))
                        label = $"{baseLabel} ({shortHash}#{suffix++})";

                    _displayToUserId[label] = p.UserId;
                    opts.Add(label);
                }
                _playerOptions = opts;
                if (!_displayToUserId.ContainsKey(_selectedPlayerDisplay))
                    _selectedPlayerDisplay = (string)opts[0];
            }

            if (notify)
            {
                Notify(nameof(PlayerOptions));
                Notify(nameof(SelectedPlayer));
                Notify(nameof(SelectedPlayerMuted));
                Notify(nameof(SelectedPlayerVolume));
                Notify(nameof(LobbySummaryText));
                Notify(nameof(MicStatusText));
                Notify(nameof(SecurityStatusText));
            }
        }

        private void Notify([CallerMemberName] string? propName = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propName));
    }
}
