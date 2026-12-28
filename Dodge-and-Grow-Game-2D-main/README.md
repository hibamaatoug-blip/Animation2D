# Dodge and Grow (2D)

Jeu 2D développé avec **Unity 6 (`6000.6.4f1`)** et le pipeline **URP 2D**, dans lequel le joueur se déplace pour collecter de la nourriture / des clés, grandir, esquiver les ennemis et tirer des bulles bleues pour les neutraliser temporairement.

## Aperçu du projet

### Scènes incluses (Build Settings)
| Scène | Chemin | Description |
| --- | --- | --- |
| `MainMenu` | `Assets/_Project/Scenes/MainMenu.unity` | Menu principal (Play, Continue, Options, Quit) |
| `Game` | `Assets/_Project/Scenes/Game.unity` | **Niveau 1 ("Easy Start")** — collecte de nourriture (objectif par défaut : 30), croissance du joueur et apparition progressive d'ennemis (`Level1Director`) |
| `LevelSelect` | `Assets/_Project/Scenes/LevelSelect.unity` | Sélection des niveaux |
| `Level2` | `Assets/_Project/Scenes/Level2.unity` | **Niveau 2 (Labyrinthe néon)** — grille générée par code, murs néon cyan, collecte de tous les points et poursuite dans le labyrinthe (`MazeLevel`, `EnemyMazeChase`) |
| `Level3` | `Assets/_Project/Scenes/Level3.unity` | **Niveau 3 ("Gauntlet")** — labyrinthe étendu (25×19), 4 clés à collecter, pièges au sol, ennemis spécialisés (Chaser, Patrol, Ambusher) et sortie centrale verrouillée (`Level3Director`) |

### Contrôles
- **Déplacement** : `Z / Q / S / D` (AZERTY), `W / A / S / D` (QWERTY) ou **flèches directionnelles**
- **Tir de bulle bleue** : `Espace` (dans la dernière direction de déplacement) ou **clic gauche** (visée vers la souris)
  - 3 charges maximum, recharge automatique toutes les 3 s (`PlayerShooter`)
  - Neutralise temporairement les ennemis (ils réapparaissent après 6 s à distance sûre) et rapporte des points

### Structure des dossiers principaux
```text
Assets/
├── _Project/
│   ├── Art/        # Sprites et animations du joueur
│   ├── Editor/     # Outils éditeur (création ennemi, murs écran, idle)
│   ├── Prefabs/    # Prefabs du projet
│   ├── Scenes/     # Scènes principales (MainMenu, Game, LevelSelect, Level2, Level3)
│   └── Scripts/    # Logique du jeu (contrôleur, tir, IA, niveaux, UI, sauvegarde, audio)
├── Editor/         # Scripts d'aide à la configuration éditeur
├── Scenes/         # Scènes additionnelles / modèles
├── Settings/       # Paramètres URP 2D, Renderer2D et Input System
└── TextMesh Pro/   # Polices et shaders TMP
Packages/           # Dépendances Unity (manifest.json, packages-lock.json)
ProjectSettings/    # Configuration du projet Unity
```

### Prérequis techniques
- **Unity** : `6000.6.4f1` (via Unity Hub)
- **Packages clés** : Universal Render Pipeline (`17.6.0`), Input System (`1.20.0`), 2D Animation / Sprite / Tilemap, TextMesh Pro / uGUI (`2.6.0`)

## Installation en local

1. Cloner le dépôt :
   ```bash
   git clone https://github.com/achrefmosbeh-stack/Dodge-and-Grow-Game-2D.git
   ```
2. Ouvrir **Unity Hub**.
3. Cliquer sur **Add → Add project from disk** et sélectionner le dossier `Dodge-and-Grow-Game-2D`.
4. Lancer le projet avec **Unity `6000.6.4f1`**.
   > Au premier lancement, Unity régénère automatiquement le dossier `Library/` (ignoré par Git). Cela peut prendre quelques minutes.
5. Ouvrir `Assets/_Project/Scenes/MainMenu.unity` puis appuyer sur **Play**.

## Bonnes pratiques pour collaborer avec Git

- **Avant de commencer** :
  ```bash
  git pull
  ```
- **Après avoir sauvegardé dans Unity** (`Ctrl + S`) :
  ```bash
  git add .
  git commit -m "Description claire des modifications"
  git push
  ```
- Évitez de modifier la **même scène (`.unity`)** simultanément à deux pour prévenir les conflits de fusion.
- Ne supprimez jamais les fichiers `.meta` à la main : Unity les utilise pour conserver les références entre assets.
- Les dossiers générés (`Library/`, `Temp/`, `Obj/`, `Build/`, `Builds/`, `Logs/`, `UserSettings/`) ainsi que les fichiers IDE/système et `*.meta.bak` sont déjà exclus par `.gitignore`.
