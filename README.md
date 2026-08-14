# ImDat26

# 1. Introduction #
This repository contains the source code for MathVR 2026, an immersive virtual reality platform for visualizing and interacting with mathematical concepts. This is a part of UNSW Sydeny's Thesis project (COMP4951, COMP4952, COMP4953).

# 2. Tech Stack #
- Unity 3D 6.4 (6000.4.11f1)
- Meta Quest 3 (Android XR API)

# 3. Folder Structure #

# 4. Setup #
1. Ensure you have installed Unity 3D 6.4 (6000.4.11f1) and Android XR API.
2. Ensure you have installed Git.
3. Clone the repository `git clone https://github.com/AnujTrivedi2005/ImDat26.git`.
4. Open the project in Unity.
5. Build and run the project on the Meta Quest 3.

# 5. Documentation #
## Vector3 Handling ##
This project uses `UnityEngine.Vector3` for storing 3D coordinates. This is different from `System.Numerics.Vector3` which is used in Unity 2025+. The `UnityEngine.Vector3` struct is not a "plain old data" (POD) type and has some specific memory layout requirements. This can cause issues with serialization and data transfer between different systems. To avoid this, we have created a `Vector3Handler` class that can serialize and deserialize `UnityEngine.Vector3` structs in a way that is compatible with Unity's serialization system. See `Assets/Scripts/Utility/Vector3Handler.cs` for more information.

### Vector3 Relay ###
`Vector3Relay.cs` - `Assets/Scripts/Utility/Vector3Relay.cs`



### Vector3 Relay Position Set ###
`Vector3RelayPosition.cs` - `Assets/Scripts/Utility/Vector3RelayPosition.cs`



### Vector3 Relay Setter Pos Delta ###
`Vector3RelayPositionSet.cs` - `Assets/Scripts/Utility/Vector3RelayPositionSet.cs`

### Vector3 Transformer ###

### Vector3 World Base ###

### Vector3 World Op ###

## Scripts ##
### Del Hammer ###

### Vector Object Spawner ###


## New Features & Tools ##
For MathVR2026, we are also integrating new features and tools to create a more comprehensive math visualization platform with a stable UI/UX.

### Snap to Grid ###
A spatial discretisation system that constrains continuous 3D vector manipulation to discrete grid-aligned positions. This ensures vectors align perfectly for mathematical operations. Snapping can be dynamically toggled on or off via UI toggles that interface with `SetSnapEnabled(bool)` in `SnapGridManager.cs`.
- **SnapToGrid.cs:** Attaches to objects and contains the core positional quantisation algorithm, rounding to the nearest grid point across all three axes (`Mathf.Round(pos / gridSize) * gridSize`). It also normalises rotation.
- **SnapGridManager.cs:** A centralised manager that discovers `XRGrabInteractable` objects at runtime, listens for when users release objects, and applies a coroutine-deferred snap (one-frame delay) to avoid conflicts with the XR interaction pipeline.

### Object Interaction ###
The interaction framework relies heavily on Unity's **XR Interaction Toolkit** combined with **XR Hands**.
- **XR Hands & Raycasters:** Users can manipulate vectors using direct interactions (physical hand grabbing/pinching via XR Hands) or distance interactions (using XR Ray Interactors to point and select objects from afar). 
- **SelectionHighlightManager.cs:** A manager component providing immediate visual feedback for all interactive objects. It dynamically discovers all `XRGrabInteractable` components in the scene at startup, extracts their `MeshRenderer` components, and caches their original base colors in a dictionary. When a user hovers over or grabs an object (triggering XR selection events), the manager safely tints the object to indicate it's active, then perfectly restores the cached original color on release.

### Reset Level ###
Provides a mechanism for users to instantly restart their current learning environment if they get stuck or want to retry an operation.
- **LevelManager.cs:** Contains a public `ResetScene()` method that interfaces with Unity's `SceneManager` to reload the currently active scene. This method is designed to be wired directly to a physical UI button in the VR world (e.g., via an XR Poke Interactor) to allow seamless, diegetic level resetting.

### Grid Size Toggle ###
Allows users to dynamically scale the spatial resolution of the environment to suit different scales of vectors.
- Users can adjust a physical XR slider in the world, which triggers `SetGridSize(float)` on the `SnapGridManager`. 
- This instantly pushes the new grid size to all `MovementGridVisualiser` components on every vector, instantly updating the procedural grid visuals and the internal snapping math.

### Toggle Values ###
Provides a global toggle to show or hide the numeric coordinates (e.g., [x, y, z]) floating above the vectors, helping to reduce visual clutter.
- **VectorDisplayManager.cs:** A centralised manager that acts as a global switch for the UI value displays. It can be wired to a physical in-game button or wrist menu toggle to globally enable or disable the coordinate text canvases across all `Vector3Relay` components in the scene simultaneously.
### Clone Tool ###

### Swap Operand Tool ###

### Lock Tool ###

### Colour Tool ###

### Seperate Tool ###


