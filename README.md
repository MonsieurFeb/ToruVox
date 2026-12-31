# ToruVox

[English](README.md) | [Русский](README.ru.md)

> A simple voxel sandbox built on .NET 10 & Godot 4, designed from the ground up for effortless modding.

**ToruVox** is a clean-slate, modular voxel sandbox inspired by the golden era of modding. Instead of packing hundreds of rigid vanilla mechanics into a monolith, the simulation core is completely decoupled from game content—even the base game is built as an external, replaceable module.

## Core Idea

* **Clean Canvas (`Core` vs `Base`):** `ToruVox.Core` is a pure C# (`net10.0`) simulation library with zero dependency on Godot. All blocks, terrain generation, and recipes live in `ToruVox.Base` (`mods/base/`) and load dynamically via `module.json`.
* **Singleplayer = Local Server:** The client never modifies the world directly. Everything runs through an authoritative `20 TPS` loop (`IGameSession`), keeping game logic strictly separated from rendering.
* **Built for Easy Modding:** Compact files (~300–400 lines), string-based registries (`namespace:id`), and programmatic UI (`UIBuilder` instead of `.tscn` scenes) make the codebase easy to read and extend—both by hand and with AI tools.

## Project Structure

```text
ToruVox/
├── ToruVox.sln
├── src/
│   ├── ToruVox.Core/       # Pure C# (net10.0): 20 TPS session, 16x16x16 chunks, registries, physics, mod loader
│   ├── ToruVox.Client/     # Godot 4.7 (.NET): Camera-relative rendering, GreedyMesher3D, programmatic UI
│   └── ToruVox.Base/       # Official base content module (compiles to mods/base/ with module.json)
├── tools/
│   └── ArchGen/            # Pure C# (net10.0): CLI code-structure scanner generating architecture.md & Mermaid graphs
└── tests/
    └── ToruVox.Tests/      # xUnit (net10.0): Headless 20 TPS simulation, physics, lighting, and fluid unit/integration tests
```

## Current Status

Architecture, technical specification, and vision documents can be found in the `docs` folder; feel free to take a look if you’d like.

## Building & Running

### Requirements
* [.NET 10 SDK](https://dotnet.microsoft.com/)
* [Godot 4.7 (.NET edition)](https://godotengine.org/)

### Steps
```bash
git clone https://github.com/MonsieurFeb/ToruVox.git
cd ToruVox
dotnet build ToruVox.sln
```
Open `src/ToruVox.Client` in **Godot 4.7 (.NET)** and run `Main.tscn`.

## License

MIT License. See [LICENSE](LICENSE) for details.
