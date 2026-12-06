# Aethervale: Realm & Harvest

![Unity](https://img.shields.io/badge/Unity-6000.6.10f1-black?logo=unity)
![Render Pipeline](https://img.shields.io/badge/URP-17.6.0-blue)
![Input](https://img.shields.io/badge/Input-New%20Input%20System-green)
![3D Format](https://img.shields.io/badge/3D%20Assets-glTFast%20(.glb)-orange)
![License](https://img.shields.io/badge/License-MIT-lightgrey)

**Aethervale: Realm & Harvest** is an open-source **Unity 6 (URP)** medieval fantasy kingdom-builder, farming, and crafting simulation framework. Built with modular C# architecture, JSON-driven economy data, and an automated **glTFast (`.glb`) 2K PBR** asset pipeline, this repository serves as both an active game project and a production-structured starter kit for indie developers and students.

---

## ✨ Key Features

### Core Gameplay Systems
* **Grid-Based Building Placement:** Modular grid placement system with automated procedural/GLB prefab mounting (`AethervalePrefabArchitect.cs`, `AethervaleSceneSetup.cs`).
* **Data-Driven Economy & Crafting:** Fully configurable items, recipes, and production chains powered by `economy_data.json` and `ProductionBuilding.cs`.
* **Farming, Mining & Forging:** Complete resource loop featuring terraced farming, 5-tier mineral mining, and weapon/armor/relic forging (`MiningAndSmithingManager.cs`).
* **Kingdom Quest Progression:** Structured quest system (`KingdomQuestAndHudWidget.cs`) with progression buffs, furnace upgrades, and unlockable blueprints.
* **Living Village & Fantasy Creatures:** Autonomous villager and creature routines (`VillageLifeController.cs`) featuring **8 villager professions** (*Farmer, Artisan, Baker, Apothecary, Blacksmith, Scholar, Male/Female Villagers*) and **4 fantasy creatures** (*Feather-Gryphon, Mooncalf, Sylvan Spirit-Stag, Runic Mossback Tortoise*).
* **Procedural Audio & HD UI:** Clean HUD/build menu (`UIManager.cs`) paired with lightweight procedural SFX.

### World & Environment
* **Expanded 2x Stylized Terrain:** Ridged mountains, flowing river with waterfall and sea estuary, terraced settlement canals, smooth spline roads, a natural stalactite cave, and an ancient ruin gate.

### Implemented Production Buildings
1. **Canal Watermill & Bakery** — Processes crops into Royal Bread & Spiced Bread.
2. **Apothecary Conservatory** — Crafts Vitality Elixirs (worker speed buffs) and Beast Feed.
3. **Aether Beast Sanctuary** — Attracts fantasy creatures and generates rare passive drops (*Gryphon Feather*, *Runic Moss*).
4. **Scholar's Relic Archive** — Unlocks advanced blueprints, high-tier forging recipes, and ruin gate lore quests.

---

## 🛠️ Tech Stack

* **Engine:** Unity `6000.6.10f1` (Windows PC 64-bit)
* **Render Pipeline:** Universal Render Pipeline (`URP 17.6.0`)
* **Input:** Unity New Input System
* **3D Asset Runtime/Editor:** `glTFast` (`.glb` with 2K PBR textures)
* **3D AI Asset Pipeline:** Hunyuan3D-2.1 (Google Colab Pro notebook workflow for generating clean `.glb` + PBR 2K assets)

---

## 📂 Project Structure

```text
Assets/
├── Art/
│   ├── Buildings/
│   │   └── Concepts/                 # Studio concept references for 3D generation
│   ├── Characters/
│   │   └── MedievalVillager/         # 8 Villager profession .glb models
│   └── Creatures/
│       └── FantasyCreatures/         # 4 Fantasy creature .glb models
├── Data/
│   └── economy_data.json             # Items, recipes, and economy balancing
└── Scripts/
    ├── AethervalePrefabArchitect.cs  # Auto-GLB & procedural prefab builder
    ├── AethervaleSceneSetup.cs       # Scene & world initialization
    ├── KingdomQuestAndHudWidget.cs   # Quest progression & HUD controller
    ├── MiningAndSmithingManager.cs   # 5-tier mining & forging logic
    ├── ProductionBuilding.cs         # Building crafting & passive drop logic
    ├── UIManager.cs                  # Build menu & HD UI management
    └── VillageLifeController.cs      # NPC & fantasy creature AI routines
```

---

## 🚀 Getting Started

### Prerequisites
* [Unity Hub](https://unity.com/download) with **Unity 6000.6.10f1** installed.
* Git & Git LFS (recommended for `.glb` and 2K texture files).

### Installation
1. Clone the repository:
   ```bash
   git clone https://github.com/azurakey07-ux/Aethervale.git
   cd Aethervale
   ```
2. Open **Unity Hub**, click **Add > Add project from disk**, and select the cloned folder.
3. Wait for Unity to resolve packages (`URP 17.6.0`, `New Input System`, `glTFast`).
4. Open the main scene and press **Play** (0 warnings, 0 errors build target).

---

## 🎨 3D Asset Pipeline (Hunyuan3D-2.1 -> Unity)

This project includes a streamlined workflow for turning 2D isometric studio concepts into game-ready `.glb` assets:
1. Place clean, white-background 3/4 isometric reference images in `Assets/Art/Buildings/Concepts/`.
2. Process images through the Hunyuan3D-2.1 PBR pipeline to export `.glb` meshes with 2K PBR textures.
3. Drop the exported `.glb` files into `Assets/Art/Buildings/`—`AethervalePrefabArchitect.cs` automatically mounts them onto their corresponding building prefabs.

---

## 🗺️ Roadmap

- [x] Core grid building placement, farming, 5-tier mining, and forging systems
- [x] 8 Villager professions & 4 Fantasy creatures integrated via `.glb`
- [x] 5 Kingdom Progression Quests & 4 new production buildings (logic & JSON data)
- [ ] Finalize 2K PBR `.glb` models for the 4 new production buildings
- [ ] Sea estuary expansion & Riverfront Trading Dock mechanics
- [ ] Automated unit tests & URP performance profiling for low-spec hardware

---

## 🤝 Contributing

Contributions, bug reports, and feature suggestions are welcome!
1. Fork the repository.
2. Create your feature branch (`git checkout -b feature/AmazingFeature`).
3. Commit your changes (`git commit -m 'Add some AmazingFeature'`).
4. Push to the branch (`git push origin feature/AmazingFeature`).
5. Open a Pull Request.

---

## 📄 License

Distributed under the **MIT License**. See `LICENSE` for more information.
