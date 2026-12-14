# KKS_AssistVRPatcher

English / [日本語](README_ja.md)

A BepInEx 5 plugin for the official VR of Koikatsu Sunshine (KKS). It lets you choose which controller button shows / hides the H-scene menu window (the window where you pick positions).
It was made to stop the game's menu window from toggling every time you press B/Y for ksPlug when KKS_AssistVR and ksPlugVR are used together. It also works without KKS_AssistVR or ksPlugVR. It does not change game files; it uses Harmony.

- Game: `KoikatsuSunshine_VR` (it also loads in normal `KoikatsuSunshine`, but there it only provides the settings and patches nothing)
- Version: 0.2.1
- Settings: `BepInEx\config\kkttspj.kks.assistvrpatcher.cfg`

## Background

- In the original game, pressing **Grip** toggles the menu window.
- **KKS_AssistVR** (`niji.kks_assistvr`) changes this to the **Menu button (B/Y on Quest)**, with no setting to change it back.
- **ksPlugVR** also uses B/Y (short press = switch controller mode, long press = ksPlug menu), so with both plugins every B/Y press also toggles the game's menu window.
- ksPlugVR (1.6.7 and later) opens and closes the game's menu window by itself: a short Grip click opens it (Action mode), pressing Grip while it is shown closes it. With ksPlugVR the game's own check can be turned off and Grip still works.

## Features

The plugin patches `VRHScene.VRProc` after KKS_AssistVR and replaces the menu-window check with its own, using the button set in `ToggleButton`.

The default **Auto (自動)** resolves as follows (logged the first time it is used in H):

| Environment | Auto becomes | Result |
|---|---|---|
| ksPlugVR installed | **Disabled (無効)** | B/Y only does ksPlug actions; the window is toggled by ksPlugVR's Grip (short click = on, slightly longer press = off) |
| No ksPlugVR | **Grip** (original game) | Pressing Grip toggles the window; B/Y does not |

Note: without ksPlugVR, set KKS_AssistVR's `GripMove Button` to something other than Grip (e.g. Trigger), otherwise every grip move also toggles the window.

## Settings

| Key | Default | Description |
|---|---|---|
| `[MenuWindow] ToggleButton` | 自動 (Auto) | Button for the menu window: 自動 (Auto) / Grip / Menu / Trigger / Touchpad (stick click) / Touchpad_<direction> / AssistVRのまま (leave as KKS_AssistVR set it) / 無効 (disabled). Can be changed in game |
| `[MenuWindow] LogToggle` | true | Log each toggle press (for checking; toggles made by ksPlugVR are not logged) |

Settings can also be edited with ConfigurationManager in normal (desktop) KKS before starting VR. Setting names, values and log messages are in Japanese; see [README_ja.md](README_ja.md) for details.

## Tested

In official VR on the author's setup: KKS_AssistVR 0.1.1.3, ksPlugVR 1.7.0 / 1.7.3, and without ksPlug. Not tested: KKS_AssistVR 0.1.1.4 (its menu-button change is the same as in 0.1.1.3), other ksPlugVR versions.

## Install

1. Install BepInEx 5.
2. Copy `KKS_AssistVRPatcher.dll` from the [Releases](../../releases) ZIP to `BepInEx\plugins\KKS_AssistVRPatcher\`.

## Build

Place this folder directly under the game folder and run `build_and_deploy.ps1` (needs the .NET SDK). It builds `Release_KKS`.
The project references `..\..\BepInEx\core\` and `..\..\KoikatsuSunshine_Data\Managed\`. It does not reference KKS_AssistVR or the game's VR assembly (types are found by reflection).
The DLL is copied to `..\Deploy\KKS_AssistVRPatcher\`.

## License

MIT ([LICENSE](LICENSE)). No warranty.
Game files, BepInEx and other plugins are not included.
