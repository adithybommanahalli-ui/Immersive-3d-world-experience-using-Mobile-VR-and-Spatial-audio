# Immersive 3D World Experience using Mobile VR and Spatial Audio

A Unity Mobile VR (6DoF) & Spatial Audio project built with Unity `6000.5.10f1`.

## Illustrated walkthrough

[![Open a Unity environment and explore it](docs/walkthrough.gif)](https://raw.githubusercontent.com/adithybommanahalli-ui/Immersive-3d-world-experience-using-Mobile-VR-and-Spatial-audio/main/docs/walkthrough.mp4)

[Download the 12-second video with sound (MP4)](https://raw.githubusercontent.com/adithybommanahalli-ui/Immersive-3d-world-experience-using-Mobile-VR-and-Spatial-audio/main/docs/walkthrough.mp4)

## Download Android APK

The compiled Android build (`arvr_with_new_ui.apk`) is attached in the **[GitHub Releases](https://github.com/adithybommanahalli-ui/Immersive-3d-world-experience-using-Mobile-VR-and-Spatial-audio/releases)** section of this repository.

## Project Structure

- `Assets/` — Scenes, scripts, shaders, audio assets, and 3D `.glb` environments (tracked via Git LFS)
- `Packages/` — Unity package manifest and lockfile
- `ProjectSettings/` — Unity project and XR configuration
- `PresentationReview/` — Presentation and review assets

## Cloning with Large Assets

This repository uses **Git LFS** for `.glb` 3D models. After cloning, make sure Git LFS assets are pulled:

```bash
git lfs install
git lfs pull
```

## Open the project in Unity

1. After pulling the large assets, open the repository root in Unity Hub with the [recorded editor version](ProjectSettings/ProjectVersion.txt).
2. Open [MainMenu.unity](Assets/Scenes/MainMenu.unity), the first scene in [Build Settings](ProjectSettings/EditorBuildSettings.asset).
3. Choose an environment to explore. The build includes Modern City, Modular City, Medieval Fortress, Momoyama Castle, New York Highway, Racing Track and Rome Riverside.

For changes to the soundscape, start with the [audio scripts](Assets/Scripts/Audio/). The [control scripts](Assets/Scripts/Controls/) handle navigation and the exploration interface.

## Author

Aditya Basavaraj
