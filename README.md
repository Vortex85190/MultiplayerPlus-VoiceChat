<a id="top"></a>

# MultiplayerPlus-VoiceChat

<div align="center">

### 🌍 Choose your language / Choisis ta langue / 言語を選択 / Sprache wählen / Elige tu idioma / 언어 선택

[**🇬🇧 English**](#lang-en) &nbsp;|&nbsp;
[**🇫🇷 Français**](#lang-fr) &nbsp;|&nbsp;
[**🇯🇵 日本語**](#lang-ja) &nbsp;|&nbsp;
[**🇩🇪 Deutsch**](#lang-de) &nbsp;|&nbsp;
[**🇪🇸 Español**](#lang-es) &nbsp;|&nbsp;
[**🇰🇷 한국어**](#lang-ko)

<sub>Standalone multiplayer voice chat for <b>BeatSaberPlus / Multiplayer+</b> & vanilla Beat Saber lobbies (<b>1.29.1 – 1.47.0</b>, Vortex Public Privacy-First License).<br/>Does <b>NOT</b> require MultiplayerCore.</sub>

</div>

---

### 🧩 Which mod do I need? / Quel mod choisir ?

| Mod | Purpose (EN) | Rôle (FR) |
| --- | --- | --- |
| **MultiplayerPlus-VoiceChat** | Talk in **Multiplayer+ / Official** lobbies (no MultiplayerCore needed) | Parler en multi sur **Multiplayer+ / Serveurs officiels** |
| **BeatVoiceChat** | Talk in **BeatTogether / MultiplayerCore** lobbies | Parler en multi sur **BeatTogether / MultiplayerCore** |
| **MultiplayerPlus-Avatars** | See **other players' custom avatars** (`.vrm`, `.avatar`, `.vrcbs`) in Multiplayer+ | Voir **l'avatar custom des autres joueurs** en multi |
| **VRC2BeatSaber** | Wear **your own avatar** locally (PhysBones, LipSync, AudioLink, FBT) | Porter **ton propre avatar** en VR (PhysBones, LipSync, FBT) |

---

<a id="lang-en"></a>
## 🇬🇧 English

### What is it for?
Adds **built-in voice chat directly inside Beat Saber** for **BeatSaberPlus / Multiplayer+** and official lobbies — **without needing MultiplayerCore**. Players who don't have the mod installed can still play with you normally.

### Features
- Microphone selection, Self-Mute, Mic Gain, Master Volume.
- Voice Activation (VAD threshold) or **Push-to-Talk** (`V` key / Left `Y` button).
- Lobby **`Voice Chat+`** tab: per-player volume (`0%–200%`), per-player mute, Mute All.
- Compatible with Beat Saber **`1.29.1`, `1.34.2`, `1.37.0`, `1.39.1`, `1.40.8`, `1.42.0`, `1.44.1`, `1.47.0`**.

### Security & Privacy (`v1.0.1`)
- **Physical mic cutoff:** Microphone capture stops completely outside a multiplayer session (unless you enable the manual local mic test), while muted, or when disabled.
- **Buffer wiping:** All audio buffers are cleared on mute, PTT release, packet processing, and disconnect.
- **Anti-DoS & anti-replay:** Strictly bounded parsing, sender membership verification, `100 pkt/s` rate-limit per player, `64`-packet anti-replay window (updated only **after** HMAC check), `32`-player cap.
- **Optional E2EE room code (`MPP_VC2`):** Enter the same code with your friends to encrypt voice with **AES-256-CBC + HMAC-SHA256** (kept in memory only, strict anti-downgrade).
- **Player data protection:** Per-player settings saved only on explicit change with truncated SHA-256 hashed IDs (legacy plaintext IDs purged on startup); anonymized Unity object names; sanitized display names.

### Install
1. Download the `.zip` matching your Beat Saber version from [**Releases**](https://github.com/Vortex85190/MultiplayerPlus-VoiceChat/releases).
2. *(Recommended)* Verify its hash against `SHA256SUMS.txt` (`Get-FileHash .\file.zip -Algorithm SHA256`).
3. Drag & drop the `.zip` onto **BSManager** (requires `BSIPA`, `SiraUtil`, `BSML`).

---

<a id="lang-fr"></a>
## 🇫🇷 Français

### À quoi ça sert ?
Ajoute un **chat vocal intégré directement dans Beat Saber** pour les lobbies **BeatSaberPlus / Multiplayer+** et les serveurs officiels, **sans avoir besoin de MultiplayerCore**. Les joueurs qui n'ont pas le mod peuvent quand même jouer normalement avec toi.

### Fonctions
- Choix du micro, Mute micro, Gain micro, Volume global.
- Détection vocale (seuil VAD) ou **Push-to-Talk** (touche `V` / bouton `Y` gauche).
- Onglet **`Voice Chat+`** dans le lobby : volume individuel (`0%–200%`), mute par joueur, Mute tous.
- Compatible Beat Saber **`1.29.1`, `1.34.2`, `1.37.0`, `1.39.1`, `1.40.8`, `1.42.0`, `1.44.1`, `1.47.0`**.

### Sécurité & Vie privée (`v1.0.1`)
- **Coupure physique du micro :** la capture est arrêtée hors session multijoueur (sauf test micro local activé manuellement), en `Mute`, ou mod désactivé.
- **Effacement mémoire :** tous les buffers audio sont remis à zéro au mute, au relâchement du PTT et à la déconnexion.
- **Anti-DoS & anti-rejeu :** parsing strictement borné, vérification d'appartenance au lobby, rate-limit `100 pkt/s` par joueur, fenêtre anti-rejeu `64` paquets (avancée uniquement **après** vérification HMAC), plafond `32` joueurs.
- **Code salon E2EE optionnel (`MPP_VC2`) :** entrez le même code entre amis pour chiffrer la voix en **AES-256-CBC + HMAC-SHA256** (en mémoire uniquement, anti-downgrade strict).
- **Données des joueurs :** réglages enregistrés uniquement si modifiés avec IDs hachés en SHA-256 tronqué (anciens IDs en clair purgés au démarrage) ; noms d'objets Unity anonymisés ; pseudos assainis.

### Installation
1. Télécharge le `.zip` correspondant à ta version depuis [**Releases**](https://github.com/Vortex85190/MultiplayerPlus-VoiceChat/releases).
2. *(Recommandé)* Vérifie le hash avec `SHA256SUMS.txt` (`Get-FileHash .\fichier.zip -Algorithm SHA256`).
3. Glisse-dépose le `.zip` directement sur **BSManager** (requiert `BSIPA`, `SiraUtil`, `BSML`).

---

<a id="lang-ja"></a>
## 🇯🇵 日本語

### 概要
**BeatSaberPlus / Multiplayer+** および公式ロビー向けの、**MultiplayerCore 不要**の内蔵ボイスチャットです。未導入のプレイヤーとも通常通りプレイできます。

### 主な機能・対応バージョン
- マイク選択、ミュート、VAD / Push-to-Talk（`V` / 左 `Y`）、ゲイン、全体音量、プレイヤー別音量（`0%–200%`）・ミュート。
- 対応バージョン：**`1.29.1` ～ `1.47.0`**（`BSIPA`, `SiraUtil`, `BSML` 必須）。

### セキュリティとプライバシー (`v1.0.1`)
- ロビー外・ミュート時はマイク入力を物理停止し、全オーディオバッファを即時消去。
- 厳格なパケット検証、送信元チェック、レート制限（`100 pkt/s`）、HMAC 認証後のリプレイ防止（64 フレーム窓）。
- 任意の E2EE ルームコード（`MPP_VC2`：**AES-256-CBC + HMAC-SHA256**、メモリ保持のみ、ダウングレード防止）。
- プレイヤー設定は変更時のみ保存し、userId は短縮 SHA-256 ハッシュで保存。

---

<a id="lang-de"></a>
## 🇩🇪 Deutsch

### Wofür ist dieser Mod?
Integrierter **Sprachchat direkt in Beat Saber** für **BeatSaberPlus / Multiplayer+** und offizielle Lobbys — **ohne MultiplayerCore**. Spieler ohne den Mod können normal mitspielen.

### Funktionen & Versionen
- Mikrofonauswahl, Stummschalten, VAD oder Push-to-Talk (`V` / linker `Y`-Knopf), Gain, Gesamtlautstärke sowie Lautstärke (`0%–200%`) und Mute pro Spieler.
- Kompatibel mit Beat Saber **`1.29.1` – `1.47.0`** (`BSIPA`, `SiraUtil`, `BSML` erforderlich).

### Sicherheit & Datenschutz (`v1.0.1`)
- Mikrofon wird außerhalb einer Multiplayer-Sitzung, bei Mute oder deaktiviertem Mod physisch gestoppt; alle Audiopuffer werden sofort gelöscht.
- Strikte Paketbegrenzung, Absenderprüfung, Rate-Limit (`100 pkt/s`), Replay-Schutz (64er-Fenster erst **nach** HMAC-Prüfung).
- Optionaler E2EE-Raumcode (`MPP_VC2`: **AES-256-CBC + HMAC-SHA256**, nur im Arbeitsspeicher, kein Downgrade).
- Spielereinstellungen werden nur bei Änderung und mit gekürztem SHA-256-Hash gespeichert.

---

<a id="lang-es"></a>
## 🇪🇸 Español

### ¿Para qué sirve?
Añade **chat de voz integrado dentro de Beat Saber** para salas **BeatSaberPlus / Multiplayer+** y servidores oficiales, **sin necesitar MultiplayerCore**. Los jugadores sin el mod pueden jugar normalmente contigo.

### Funciones y versiones
- Selección de micrófono, silencio, VAD o Push-to-Talk (tecla `V` / botón `Y` izquierdo), ganancia, volumen general y volumen (`0%–200%`) / silencio por jugador.
- Compatible con Beat Saber **`1.29.1` – `1.47.0`** (requiere `BSIPA`, `SiraUtil`, `BSML`).

### Seguridad y privacidad (`v1.0.1`)
- El micrófono se detiene físicamente fuera de una sesión multijugador o en silencio; todos los búferes de audio se borran al instante.
- Validación estricta de paquetes, verificación del remitente, límite de tasa (`100 pkt/s`) y anti-replay (ventana de 64 tras validar HMAC).
- Código de sala E2EE opcional (`MPP_VC2`: **AES-256-CBC + HMAC-SHA256**, solo en memoria, sin downgrade).
- Los ajustes por jugador solo se guardan si se modifican y con hash SHA-256 truncado.

---

<a id="lang-ko"></a>
## 🇰🇷 한국어

### 용도
**BeatSaberPlus / Multiplayer+** 및 공식 로비에서 **MultiplayerCore 없이** 사용할 수 있는 **Beat Saber 내장 음성 채팅**입니다. 모드가 없는 플레이어도 정상적으로 함께 플레이할 수 있습니다.

### 기능 및 지원 버전
- 마이크 선택, 음소거, VAD / Push-to-Talk(`V` / 왼쪽 `Y` 버튼), 게인, 전체 볼륨, 플레이어별 볼륨(`0%–200%`) 및 음소거.
- 지원 버전: **`1.29.1` ~ `1.47.0`** (`BSIPA`, `SiraUtil`, `BSML` 필수).

### 보안 및 개인정보 보호 (`v1.0.1`)
- 멀티플레이 세션 외부·음소거 시 마이크 캡처를 물리적으로 중단하고 모든 오디오 버퍼를 즉시 초기화.
- 엄격한 패킷 경계 검증, 발신자 확인, 속도 제한(`100 pkt/s`), HMAC 검증 후 갱신되는 리플레이 방지 창(64).
- 선택적 E2EE 방 코드(`MPP_VC2`: **AES-256-CBC + HMAC-SHA256**, 메모리에만 보관, 다운그레이드 차단).
- 플레이어 설정은 변경 시에만 SHA-256 해시 키로 저장.

---

## License & Security
Vortex Public Privacy-First License (Source-Available / Anti-Data-Theft / Share-Alike, with explicit MIT / GPLv3 grant for HardCPP / BeatSaberPlus / Multiplayer+) — see [LICENSE](./LICENSE) and [SECURITY.md](./SECURITY.md).
