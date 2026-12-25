<a id="top"></a>

# MultiplayerPlus-VoiceChat (Test Release)

<div align="center">

### 🌍 Choose your language / Choisis ta langue / 言語を選択 / Sprache wählen / Elige tu idioma / 언어 선택

[**🇬🇧 English**](#lang-en) &nbsp;|&nbsp;
[**🇫🇷 Français**](#lang-fr) &nbsp;|&nbsp;
[**🇯🇵 日本語**](#lang-ja) &nbsp;|&nbsp;
[**🇩🇪 Deutsch**](#lang-de) &nbsp;|&nbsp;
[**🇪🇸 Español**](#lang-es) &nbsp;|&nbsp;
[**🇰🇷 한국어**](#lang-ko)

<sub>Standalone multiplayer voice chat for <b>BeatSaberPlus / Multiplayer+</b> & vanilla Beat Saber lobbies (<b>1.29.1 – 1.47.0</b>, MIT License).<br/>Does <b>NOT</b> require MultiplayerCore. For BeatTogether/MultiplayerCore lobbies, see <a href="https://github.com/Vortex85190/BeatVoiceChat">BeatVoiceChat</a>.</sub>

</div>

---

<a id="lang-en"></a>
## 🇬🇧 English — Complete Guide

> [!WARNING]
> **TEST PERIOD (Pre-release):** Please report any issues via [GitHub Issues](https://github.com/Vortex85190/MultiplayerPlus-VoiceChat/issues).

### How It Works
- **No MultiplayerCore Required:** Uses Beat Saber's native `IMultiplayerSessionManager` (`NetworkMessageType 101`) with lightweight 16 kHz µ-law encoding.
- **Compatible with BeatSaberPlus / Multiplayer+ & Official Servers:** Anyone with `MultiplayerPlus-VoiceChat` installed can talk and hear each other; players without it can still play with you normally.

### Step 1 — Install via BSManager (Drag & Drop)
1. Download the `.zip` matching your Beat Saber version (`1.29.1`, `1.34.2`, `1.37.0`, `1.39.1`, `1.40.8`, `1.42.0`, `1.44.1`, `1.47.0`) from [**Releases**](https://github.com/Vortex85190/MultiplayerPlus-VoiceChat/releases/tag/v1.0.0-test.1).
2. Drag & drop the `.zip` directly onto **BSManager** (requires `BSIPA`, `SiraUtil`, `BSML`).

### Step 2 — Settings
- **`Mod Settings → Multiplayer+ Voice Chat`:** Mic device selection, Mute Mic, VAD threshold / Push-to-Talk (`V` key / Left `Y` button), Mic Gain, Master Volume.
- **Multiplayer Lobby → `Voice Chat+` tab:** Per-player Volume (`0%–200%`), per-player Mute, Mute All.

---

<a id="lang-fr"></a>
## 🇫🇷 Français — Guide Complet

> [!WARNING]
> **PÉRIODE DE TEST (Pre-release) :** Merci de signaler tout bug via les [Issues GitHub](https://github.com/Vortex85190/MultiplayerPlus-VoiceChat/issues).

### Comment ça marche
- **Sans dépendance à MultiplayerCore :** Utilise directement le `IMultiplayerSessionManager` natif de Beat Saber (`NetworkMessageType 101`) avec encodage audio µ-law 16 kHz.
- **Conçu pour BeatSaberPlus / Multiplayer+ & serveurs officiels :** Tous ceux qui ont `MultiplayerPlus-VoiceChat` s'entendent directement, et les joueurs qui ne l'ont pas peuvent jouer avec vous normalement.

### Étape 1 — Installation avec BSManager (Glisser-Déposer)
1. Téléchargez le `.zip` correspondant à votre version (`1.29.1` à `1.47.0`) dans [**Releases**](https://github.com/Vortex85190/MultiplayerPlus-VoiceChat/releases/tag/v1.0.0-test.1).
2. **Glissez-déposez le `.zip` directement sur BSManager** (requiert `BSIPA`, `SiraUtil`, `BSML`).

### Étape 2 — Réglages
- **`Mod Settings → Multiplayer+ Voice Chat` :** Choix du micro, Mute micro, détection vocale (VAD) ou Push-to-Talk (`V` / bouton `Y`), Gain micro, Volume global.
- **Lobby Multijoueur → onglet `Voice Chat+` :** Volume individuel par joueur (`0%–200%`), Mute par joueur, Mute tous les joueurs.

---

<a id="lang-ja"></a>
## 🇯🇵 日本語 — ガイド
- **概要:** `MultiplayerCore` 不要で BeatSaberPlus / Multiplayer+ 向けに動作するボイスチャットです。
- **導入:** [**Releases**](https://github.com/Vortex85190/MultiplayerPlus-VoiceChat/releases/tag/v1.0.0-test.1) からバージョンに合った `.zip` を **BSManager** にドラッグ＆ドロップしてください（必須：`BSIPA`, `SiraUtil`, `BSML`）。

---

<a id="lang-de"></a>
## 🇩🇪 Deutsch — Anleitung
- **Funktionsweise:** Eigenständiger Voice-Chat ohne `MultiplayerCore` (ideal für BeatSaberPlus / Multiplayer+).
- **Installation:** Passende `.zip` aus [**Releases**](https://github.com/Vortex85190/MultiplayerPlus-VoiceChat/releases/tag/v1.0.0-test.1) per Drag & Drop in **BSManager** ziehen (`BSIPA`, `SiraUtil`, `BSML` erforderlich).

---

<a id="lang-es"></a>
## 🇪🇸 Español — Guía
- **Cómo funciona:** Chat de voz sin depender de `MultiplayerCore` (ideal para BeatSaberPlus / Multiplayer+).
- **Instalación:** Descarga el `.zip` de tu versión en [**Releases**](https://github.com/Vortex85190/MultiplayerPlus-VoiceChat/releases/tag/v1.0.0-test.1) y arrástralo sobre **BSManager** (`BSIPA`, `SiraUtil`, `BSML`).

---

<a id="lang-ko"></a>
## 🇰🇷 한국어 — 가이드
- **작동 방식:** `MultiplayerCore` 없이 동작하는 BeatSaberPlus / Multiplayer+용 음성 채팅 모드입니다.
- **설치:** [**Releases**](https://github.com/Vortex85190/MultiplayerPlus-VoiceChat/releases/tag/v1.0.0-test.1)에서 버전에 맞는 `.zip`을 **BSManager**로 드래그 앤 드롭하세요 (`BSIPA`, `SiraUtil`, `BSML` 필요).

---

## License
MIT License — see [LICENSE](./LICENSE).
