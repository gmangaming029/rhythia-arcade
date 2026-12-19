this build of rhythia is not affiliated with the origonal rhythia rewrite, this build adds features that i like

<p align="center">
  <img src="textures/RhythiaSquircle.png" alt="Rhythia" width="400"/>
</p>

<h3 align="center">A free-to-play rhythm game where you move your mouse across a 3×3 grid.</h3>

<p align="center">
  <a href="https://discord.gg/rhythia"><img src="https://img.shields.io/discord/1064060807320702996?label=Discord&logo=discord&logoColor=white&color=5865F2" alt="Discord"></a>
  <a href="https://godotengine.org/download"><img src="https://img.shields.io/badge/Godot-4.7-%23478CBF?logo=godot-engine&logoColor=white" alt="Godot 4.7">
</p>

---

> *"Rhyt-Rhythmia"*
> — Edward "BTMC" Ling, 2024

> [!CAUTION]
> **Rhythia is NOT affiliated with CAPO Games, Steam Rhythia, or rhythia.com in any way.** We cannot provide support or assistance for any issues related to those platforms. Please ensure you are downloading the correct client from the links below. We do, however, support any modification of our logos and content in the client source under our [license](LICENSE).

---

## Table of Contents

- [About](#about)
- [Downloading the Game](#downloading-the-game)
  - [Rewrite (Current)](#rewrite-current-maintained-client)
  - [Nightly (Legacy)](#nightly-legacy)
- [Installation](#installation)
  - [Windows](#windows)
  - [Linux](#linux)
  - [Linux Troubleshooting](#linux-troubleshooting)
- [User Folder](#user-folder)
- [Getting Maps](#getting-maps)
- [Development](#development)
  - [Prerequisites](#prerequisites)
  - [Project Structure](#project-structure)
  - [Common Changes](#common-changes)
- [Contributing](#contributing)

---

## About

**Rhythia** (formerly *Sound Space Plus*) is a free and open-source rhythm game built with **Godot 4.7** and **C#**.

---

## Downloading the Game

There are currently two builds of the game available.

> [!IMPORTANT]
> **Do not** clone this repository to play the game. Use the download links below instead.

### Rewrite (Current Maintained Client)

The current client being actively maintained, now in early testing.

> [!NOTE]
> **Recommended** — This is the latest version of the client. Please report any bugs found in **#bug-reports** on our [Discord](https://discord.gg/rhythia) server.

You can view all releases on the [Rewrite releases page](https://github.com/Rhythia/Client/releases).

| Platform | Direct Download |
|---|---|
| **Windows** | [Download](https://github.com/gmangaming029/rhythia-arcade/releases/download/playtesting/windows.zip) |
| **Linux** | rhythia-arcade currently does not have a linux release |

You can view the Rewrite source code [here](https://github.com/Rhythia/Client).

### Nightly (Legacy)

The legacy client we all know and (somewhat) love. We recommend this client if you're just starting out for now.

> [!WARNING]
> **Nightly is no longer being maintained.** All current development efforts are focused on the Rewrite client above.

You can view all releases on the [Nightly releases page](https://github.com/David20122/sound-space-plus/releases).

| Platform | Direct Download |
|---|---|
| **Windows** | [Download](https://github.com/David20122/sound-space-plus/releases/latest/download/windows.zip) |
| **Linux** | [Download](https://github.com/David20122/sound-space-plus/releases/latest/download/linux.zip) |

You can view Nightly's source code [here](https://github.com/David20122/sound-space-plus).

---

## Installation

### Windows

1. Download `windows.zip` for your chosen client above.
2. Extract the `.zip` file to a folder of your choice.
3. Run `Rhythia.exe`.

> [!WARNING]
> You **might need to** have the [Visual C++ Redistributable](https://aka.ms/vs/17/release/vc_redist.x64.exe) installed to run the game on Windows!

### Linux

#### GUI File Manager

> [!TIP]
> The following packages are recommended: `thunar`, `thunar-archive-plugin`

1. Download `linux.zip` for your chosen client above.
2. Right-click the downloaded file and extract it.
3. Run `Rhythia.x86_64`.

#### Terminal

> [!WARNING]
> The `unzip` package is **required**. Install it using your distribution's package manager if you don't have it.

1. Download `linux.zip` for your chosen client above.
2. Open your terminal and run the following commands:
   ```bash
   # Assuming the file is in the Downloads folder
   cd $HOME/Downloads
   unzip -d Rhythia linux.zip
   ```
3. Move into the extracted folder and run the game:
   ```bash
   cd Rhythia
   ./Rhythia.x86_64
   ```

### Linux Troubleshooting

If your game doesn't run, make the binary executable from within your Rhythia folder:

```bash
sudo chmod +x Rhythia.x86_64
```

> [!NOTE]
> You need to be a superuser in order to run `sudo`.

Still having issues? Visit the **#support** channel in our [Discord](https://discord.gg/rhythia).

---

## User Folder

Your maps, replays, skins, and settings are stored separately from the game installation:

| Platform | Path |
|---|---|
| **Windows** | `%appdata%\Rhythia` |
| **Linux** | `~/.local/share/Rhythia` |

You can also access the user folder from within the game via the **User Folder** button on the top bar.

> [!NOTE]
> You can change the user folder location to your desired path in **Settings** → **Other** → **Set User Folder Path**

If a folder named `Rhythia` is placed beside the game executable, the game copies its files into the configured user folder on startup. Existing files are never overwritten. The bundled `data.db` (which contains playtime and other local statistics) and `arcade-api.token` are not copied, so each player starts with their own playtime and API credentials.

### Skin Note Appearance

Skins can render notes from either a PNG image or the existing 3D mesh. To use an image, put a PNG in the user data `meshes` folder (for example, `%appdata%\Rhythia\meshes` on Windows). You can select it in **Settings** → **Visual** → **Note Mesh**, or set `note_texture` in the skin's `config.toml` to the file name:

```toml
note_texture = "note.png"
```

PNG and OBJ files in the user `meshes` folder are listed in **Settings** → **Visual** → **Note Mesh**. Selecting a PNG renders it as a 3D note with its alpha transparency. Choose `skin` to use the skin's configured `note_texture` or `note_mesh`. PNG notes are tinted by the selected note colors.

### Animated Skin Cursor

To animate the gameplay and menu cursor, place numbered PNG frames in the selected skin's `game` folder alongside `cursor.png`:

```text
game/
  cursor.png
  cursor1.png
  cursor2.png
  cursor3.png
```

The numbered images play in order and loop continuously. Set the animation speed with `cursor_fps` in the skin's `config.toml` (default: `12`, supported range: `1`–`120` FPS):

```toml
cursor_fps = 24
```

Add more frames by continuing the numbering (`cursor4.png`, `cursor5.png`, and so on). Numbering must start at 1 and remain consecutive; the first missing number ends the animation. If no numbered frames are present, the game uses `cursor.png` as a static cursor. Keep all frames the same dimensions for consistent sizing.

### Skin Settings Icons

The settings category tiles use skin-loadable SVG icons. Add or replace any of these files in the selected skin folder to customize them:

```text
ui/settings/gameplay.svg
ui/settings/visual.svg
ui/settings/audio.svg
ui/settings/video.svg
ui/settings/other.svg
```

Missing icons fall back to the defaults in `skins/default`. SVG icons are rendered at their declared dimensions and can use transparency.

### Skin Intro Video

Add an optional `warning.ogv` and/or `intro.ogv` file to the selected skin folder. `warning.ogv`, when present, plays first with audio muted; `intro.ogv` then plays with its audio. Both play once, and startup continues to the menu when loading is complete. Press a key, mouse button, or controller button to skip the current video. Videos must use Ogg Theora (`.ogv`), supported by Godot's built-in video player.

### Background Editor

Choose **Background Editor** from the top menu to preview and edit the selected menu or game background. Select scene objects to adjust their position, rotation, and scale; add colored box, sphere, cylinder, or quad meshes; or hide existing objects. Save changes per background, or reset that background to its original layout. Layouts are stored in the Rhythia user folder.

### Side Panel Layout Editor

Pause a game, open **Settings** → **Visual**, and select **HUD Side Panel Layout** to customize the side panels around the playfield. Select a widget from the list or click it in the preview, drag it to reposition, and adjust its position, size, or visibility. Save the layout to keep it across sessions, or reset it to the default arrangement. The layout is stored in `side-panel-layout.json` in the Rhythia user folder.

The **No HUD** option hides gameplay HUD elements while keeping the playfield and cursor visible. **No Playfield Outline** hides the playfield border without hiding notes or the cursor.

### Display Test

Choose **Display Test** from the top menu to open full-screen color-bar, grayscale, geometry/safe-area, CRT convergence/overscan, and gameplay-readability patterns. Use the on-screen buttons, Left/Right, or keys 1-5 to switch patterns; press Escape to close. Use the same test on each monitor and compare readability, safe areas, and color detail.

The **Center Main Menu Buttons** option in **Settings** → **Visual** moves the home-menu button column from the left side to the horizontal center of the screen.

### Video Backgrounds

Convert videos to Ogg Theora (`.ogv`) and put them in the user data `spaces` folder (for example, `%appdata%\Rhythia\spaces` on Windows). Restart the game, then select the video from **Settings** → **Visual** → **Menu Space** or **Game Space**. Adjust **Video Background Distance** in Visual settings to move the video behind the playfield; during gameplay, the video is projected onto a camera-aligned 3D plane sized to cover the view, with notes remaining in front. The gameplay cursor is drawn as a screen-space overlay above the 3D scene, and the video dims around it for visibility. Videos loop silently and update continuously; playback cadence is limited by the video's frame rate and the game's rendered frame rate.

### Cinematic Gameplay Effects

Open **Settings** → **Visual** from the main menu or during gameplay to adjust vignette, film grain, chromatic aberration, letterbox bars, color grading, bloom, emissive bloom, lens flare, lens distortion, and depth of field. Effects are off by default and process the 3D view (including the main menu background) without covering the menu UI. Depth of field uses the **Depth of Field Focus Distance** slider; stronger blur and color-channel separation can make notes harder to read, while bloom and lens flare may add rendering cost.

### Bundled OST Collections

Put each bundled collection in its own folder under the project-root `OST` directory. Add a `collection.json` at the collection folder's root and place its `.phxm` charts and optional cover image in that folder (or its subfolders). At startup, missing files are copied into the matching collection folder in the Rhythia user folder's `ost` directory; existing files are never overwritten. The charts are imported into the regular `maps` directory and appear in the play menu; selecting a collection opens its charts.

Example `OST/Example Collection/collection.json`:

```json
{
  "name": "Example Collection",
  "creator": "Rhythia",
  "image": "",
  "outline_color": "#FF0055"
}
```

`image` is optional; when set, it must be a path relative to the collection folder. `outline_color` accepts a Godot HTML color string. The folder name is the collection ID stored with each chart.

---

## Getting Maps

Maps aren't included in the game by default; they must be downloaded and imported into the client. Maps can be found in the Discord server linked above.

---

## Development

### Prerequisites

| Tool | Version | Notes |
|---|---|---|
| [Godot Engine](https://godotengine.org/download) | **4.7** | .NET (C#) build required |
| [.NET SDK](https://dotnet.microsoft.com/download) | **10.0** | |
| [Git LFS](https://git-lfs.github.com/) | Latest | Required for large binary assets |

### Project Structure

```
├── fonts/           # Font assets
├── meshes/          # 3D mesh assets
├── OST/             # Bundled PHXM chart collections and collection.json files
├── prefabs/         # Reusable scene prefabs (UI elements, etc.)
├── scenes/          # Main game scenes (menu, game, results, etc.)
├── scripts/         # C# source code
│   ├── database/    # Database / persistence layer
│   ├── game/        # Core gameplay (attempts, renderers, mods, judgments)
│   ├── map/         # Map parsing and management
│   ├── multiplayer/ # Multiplayer lobby and player logic
│   ├── scenes/      # Scene-specific scripts
│   ├── shaders/     # Shader code
│   ├── skinning/    # Skin loading and management
│   ├── spaces/      # Space-related logic
│   ├── ui/          # UI components and notifications
│   └── util/        # Utility / helper classes
├── sounds/          # Audio assets
├── textures/        # Texture and image assets
├── themes/          # Godot UI themes
└── user/            # Default user data scaffold
```

### Common Changes

| To change | Edit |
|---|---|
| Game version shown in the menu and used for release-note links | `project.godot` → `[application]` → `config/version` |
| Project/display name | `project.godot` → `[application]` → `config/name` |
| Application and exported-game icon | Replace `textures/RhythiaSquircle.png` and run `powershell -NoProfile -ExecutionPolicy Bypass -File ".\Regenerate Icon.ps1"` to rebuild `textures/icon.ico`; the project icon uses the PNG and the Windows export uses the ICO |
| README header logo | Replace `textures/RhythiaSquircle.png`, or update the image source near the top of `README.md` |
| Godot engine version used to build the project | `Rhythia.csproj` → `Godot.NET.Sdk` version |
| Minimum Godot feature version advertised by the project | `project.godot` → `[application]` → `config/features` |
| Bundled default user files | Add or edit files under `user/` |
| Built-in gameplay background spaces | Add a scene under `prefabs/spaces/` and its name to `SettingsProfile.getAvailableSpaces()` |

The menu's version label and release-notes link read `config/version` from `project.godot`; update that value instead of changing the UI scripts.

---

## Contributing

We ❤️ developers! Contributions are welcome — whether it's bug fixes, features, documentation, or translations.

> [!WARNING]
> **this client is a fork of the rhthia rewrite**(https://github.com/Rhythia/Client).

### Required Software

| Software | Notes |
|---|---|
| [Godot 4.7 Stable (.NET)](https://godotengine.org/download) | The C# / .NET build is required |
| [Git](https://git-scm.com/downloads) | Windows: Git for Windows · Linux: `git` package |
| [GitHub Account](https://github.com/signup) | Needed to fork and open pull requests |

**Optional:** [Visual Studio Code](https://code.visualstudio.com/) with the [godot-tools](https://marketplace.visualstudio.com/items?itemName=geequlim.godot-tools) extension.

### Setting Up Your Workspace

#### 1. Fork the Repository

1. Head to the [Rewrite repository](https://github.com/Rhythia/Client).
2. Press the **Fork** button and create a fork under your account.

#### 2. Clone Your Fork

Open a terminal and clone your fork into a folder of your choice:

```bash
# Navigate to your preferred directory
cd Documents/Rhythia

# Clone your fork (replace YOUR_USERNAME with your GitHub username)
git clone https://github.com/YOUR_USERNAME/Client.git

cd Client

# Fetch large files (textures, audio, etc.)
git lfs fetch --all
git lfs pull

# Restore .NET tools
dotnet tool restore
```

#### 3. Open in Godot

1. Open **Godot 4.7 (.NET)**.
2. Click **Import**.
3. Browse to your cloned repository folder and select `project.godot`.
4. Click **Open**.

### Submitting Your Changes

1. **Format** the project:
   ```bash
   dotnet format Rhythia.csproj
   dotnet csharpier format .
   ```

1. **Stage** any new files you created:
   ```bash
   git add ./path/to/your/new/files
   ```

2. **Commit** and **push** your changes:
   ```bash
   git commit -m "Brief description of your change"
   git push origin indev
   ```

3. Go to your forked repository on GitHub — you should see a message like *"This branch is 1 commit ahead of Rhythia/Client:indev"*.

4. Click **Contribute → Open pull request**.

5. Ensure your PR is targeting the **`indev`** branch of the main repository.

6. Review your changes, add a clear title and description, then click **Create pull request**.

7. Wait for maintainers to review your code and provide feedback.

### Guidelines

- Follow existing code style and naming conventions.
- Keep PRs focused — one feature or fix per PR.
- Test your changes locally before submitting.
- For large changes, open an issue first to discuss the approach.
- Always state AI usage in PRs and issues, you should be able to explain and fix any code you submit.

---

## License

Rhythia is licensed under the [GNU Affero General Public License v3.0](LICENSE).
rhythia arcade is also licensed under the [GNU Affero General Public License v3.0](LICENSE)
