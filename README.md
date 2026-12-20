# Run or Die

**Run or Die** is a multiplayer 3D action game built with Unity. One player becomes the Runner and races through a hazardous course within a strict time limit, while another player becomes the Saboteur and uses abilities to stop them.

The game combines parkour movement, grappling, temporary shields, water rescue sequences, environmental hazards, and an online lobby system. Match results and player performance are recorded by a built-in leaderboard.

## Objective

- **Runner:** Reach the finish zone before the 3-minute timer expires.
- **Saboteur:** Prevent the Runner from finishing by controlling hazards, attacking with abilities, and triggering boulders or bombs.

The match ends when the Runner reaches the finish zone or the timer reaches zero.

## Roles

### Runner

The Runner is the objective-focused player. Their controls include walking, sprinting, jumping, camera switching, grappling, and shielding.

Runner abilities:

- Cross the course and reach the finish zone.
- Sprint to move faster.
- Jump and grapple across gaps or onto grappleable surfaces.
- Activate a shield to reduce incoming damage.
- Trigger water rescue contests if they fall or enter a rescue area.

### Saboteur

The Saboteur controls the course from a separate targeting and camera perspective. The Saboteur must spend energy carefully because abilities have cooldowns and some targets are restricted near the Runner's safe area.

Saboteur abilities:

- **Explosion:** Damage or knock the Runner away.
- **Boulder:** Spawn a rolling obstacle in the course.
- **Trigger Bomb:** Place or activate a bomb with one use per round.
- **Find Runner:** Reveal or track the Runner's location.
- **Camera Controls:** Move the Saboteur viewpoint between available camera positions.

## Controls

### Runner

| Action | Keyboard / Mouse | Gamepad |
| --- | --- | --- |
| Move | `W`, `A`, `S`, `D` or arrow keys | Left stick |
| Sprint | Left or Right `Shift` | - |
| Jump | `Space` | Gamepad button South |
| Look | Mouse | Right stick |
| Grapple | Right mouse button | - |
| Shield | `F` | - |
| Switch camera | `V` | Right stick press |
| Unlock cursor | `Esc` | - |

### Saboteur

| Action | Keyboard |
| --- | --- |
| Explosion | `E` |
| Boulder | `B` |
| Trigger bomb | `R` |
| Find Runner | `F` |
| Previous / next camera | `A` / `D` or arrow keys | |

The game also supports touch and joystick device layouts through Unity Input System, although the complete gameplay interface is currently designed primarily for keyboard and mouse.

## Multiplayer

The game uses Unity Netcode for GameObjects and Unity Relay for matchmaking.

1. Enter a player name in the main menu.
2. Choose **Play as Runner** to host a room.
3. Share the generated room code.
4. The Saboteur enters the room code from the main menu.
5. The host waits for the second player and starts the match.

The game includes an optional solo test mode in the scene settings for local development and testing.

## Match Features

- 180-second match timer
- Runner and Saboteur roles
- Server-authoritative round state
- Respawning and fixed respawn points
- Health and damage effects
- Knockback, boulders, spikes, explosions, and push hazards
- Runner shield with a cooldown
- Grapple movement and grappleable surfaces
- First-person and third-person Runner cameras
- Water rescue mini-game and Laboon delivery sequence
- Match results screen
- Overall, Runner, and Saboteur leaderboards

## Scenes

- `Assets/Scenes/MainMenu.unity` - Player name, role selection, room join/create, settings, and leaderboard.
- `Assets/Scenes/Prototype.unity` - Main multiplayer match scene.
- `Assets/Scenes/WaterRescueScene.unity` - Additive water rescue sequence.

## Requirements

- Unity `6000.3.19f1` or a compatible Unity 6.3 release
- Windows, macOS, or a platform supported by the installed Unity project settings
- Internet access for hosted multiplayer through Unity Relay
- Two connected players for the normal two-role match

## Opening and Running the Project

1. Install Unity Hub and Unity `6000.3.19f1`.
2. Add this repository with Unity Hub.
3. Open the project.
4. Open `Assets/Scenes/MainMenu.unity`.
5. Press Play in the Unity Editor.

For multiplayer testing, build or run separate game instances and connect with one room code.

## Building

Use Unity's build menu:

1. Open **File > Build Profiles** or **Build Settings**.
2. Add the `MainMenu`, `Prototype`, and `WaterRescueScene` scenes to build settings.
3. Select the appropriate target platform.
4. Select **Build** or **Build and Run**.

## Project Structure

- `Assets/Scripts/Runner` - Runner movement, grapple, shield, and animation behavior.
- `Assets/Scripts/Saboteur` - Saboteur targeting, abilities, energy, cameras, and restrictions.
- `Assets/Scripts/Gameplay` - Match state, timer, hazards, rescue, respawns, and finish conditions.
- `Assets/Scripts/Multiplayer` - Player roles, spawning, relay, and network setup.
- `Assets/Scripts/Leaderboard` - Local leaderboard storage and match scoring.
- `Assets/Scripts/UI` - Main menu, HUD, match results, and rescue interfaces.
- `Assets/Scenes` - Main menu, match, and rescue scenes.

## Main Dependencies

- Unity Netcode for GameObjects
- Unity Relay
- Unity Input System
- TextMesh Pro
- Universal Render Pipeline

## Development Notes

- Match state is networked and controlled by the server.
- Role selection determines which input map and controls are enabled.
- The Saboteur can only use abilities while the match is playing and outside restricted zones.
- Match scores include finish time, survival, speed, rescues, boulder hits, and water falls.
- Project-specific generated folders such as `Library`, `Temp`, and `Logs` should not be committed.
