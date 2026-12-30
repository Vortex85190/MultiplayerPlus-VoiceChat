using IPA;
using IPA.Config;
using IPA.Config.Stores;
using MultiplayerPlusVoiceChat.Audio;
using MultiplayerPlusVoiceChat.Configuration;
using MultiplayerPlusVoiceChat.Networking;
using MultiplayerPlusVoiceChat.UI;
using SiraUtil.Zenject;
using IPALogger = IPA.Logging.Logger;

namespace MultiplayerPlusVoiceChat
{
    [Plugin(RuntimeOptions.SingleStartInit)]
    public class Plugin
    {
        internal static IPALogger Log { get; private set; } = null!;

        [Init]
        public Plugin(IPALogger logger, Config conf, Zenjector zenjector)
        {
            Log = logger;
            PluginConfig.Instance = conf.Generated<PluginConfig>();
            PluginConfig.Instance.ScrubLegacyPlaintextPlayerIds();

            zenjector.UseLogger(logger);

            zenjector.Install(Location.App, container =>
            {
                container.BindInterfacesAndSelfTo<VoiceCrypto>().AsSingle();
                container.BindInterfacesAndSelfTo<NativeVoiceSerializer>().AsSingle();
                container.BindInterfacesAndSelfTo<VoiceManager>().AsSingle();
            });

            zenjector.Install(Location.Menu, container =>
            {
                container.BindInterfacesTo<VoiceSettingsHost>().AsSingle();
            });

            Log.Info("MultiplayerPlus-VoiceChat initialized.");
        }
    }
}
