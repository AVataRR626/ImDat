# ImDat26

# 1. Introduction #
This repository contains the source code for MathVR 2026, an immersive virtual reality platform for visualizing and interacting with mathematical concepts. This is a part of UNSW Sydney's Thesis project (COMP4951, COMP4952, COMP4953).

# 2. Tech Stack #
- Unity 3D 6.4 (6000.4.11f1)
- Meta Quest 3 (Android XR API)
- XR Interaction Toolkit (XRI 3.5.0+)
- XR Hands (1.7.3 / 1.8.0)
- TextMeshPro (TMP)

# 3. Folder Structure #
- `Assets/_ImDat Assets/`
  - `Scenes/Anuj/`: Active experiment scenes (`Table Menu Test 1.unity`, `Table Menu Test.unity`), physical VR tools, context UI systems, and grid snapping controllers.
  - `Prefabs/`: Production prefabs including `Vector3 World Base.prefab`, operation prefabs (`Vector3 World Op Add`, `Sub`, `Cross`, `Proj`, `Span`, `PlelPip`), `MultiTool Hammer.prefab`, and respawn pads.
  - `Scripts/`: Core foundational logic:
    - `Vector3 Handling/`: Vector representations, arithmetic operations, and relay propagation systems.
    - `Collision Management/`: Interaction delegates, deletion hammers, and contact event dispatchers.
    - `Spawning/`: Prefab instantiation pads and automated vector replication harnesses.
    - `Line Linking/`: Dynamic geometric guideline renderers connecting vectors and operation blocks.
  - `Materials/` & `Images/`: High-visibility emissive materials, vector shaders, and VR UI textures.

# 4. Setup #
1. Ensure you have installed Unity 3D 6.4 (6000.4.11f1) and Android XR API.
2. Ensure you have installed Git.
3. Clone the repository: `git clone https://github.com/AnujTrivedi2005/ImDat26.git`.
4. Open the project in Unity.
5. Build and run the project on the Meta Quest 3.

# 5. Documentation #
## Vector3 Handling ##
This project uses `UnityEngine.Vector3` for storing 3D coordinates. This is different from `System.Numerics.Vector3` which is used in Unity 2025+. The `UnityEngine.Vector3` struct is not a "plain old data" (POD) type and has some specific memory layout requirements. This can cause issues with serialization and data transfer between different systems. To avoid this, we have created a `Vector3Handler` class that can serialize and deserialize `UnityEngine.Vector3` structs in a way that is compatible with Unity's serialization system. See `Assets/_ImDat Assets/Scripts/Vector3 Handling/` for more information.

### Vector3 Relay ###
`Vector3Relay.cs` - `Assets/_ImDat Assets/Scripts/Vector3 Handling/Vector3Relay.cs`
A lightweight reactive data carrier component that encapsulates a `Vector3` value. It acts as the canonical data bridge between physical handles, operation nodes, and floating UI labels. Whenever a vector's value changes, `Vector3Relay` propagates the update across linked components in real time.

### Vector3 Relay Position Set ###
`Vector3RelayPosition.cs` - `Assets/_ImDat Assets/Scripts/Vector3 Handling/Vector3RelayPositionSet.cs`
Binds a transform's position directly to a `Vector3Relay`, ensuring that spatial movement in the scene continuously writes to the underlying vector data model.

### Vector3 Relay Setter Pos Delta ###
`Vector3RelaySetterPosDelta.cs` - `Assets/_ImDat Assets/Scripts/Vector3 Handling/Vector3RelaySetterPosDelta.cs`
Calculates positional deltas between frames or interaction points and maps displacement vectors into target relays.

### Vector3 Transformer ###
`Vector3Transformer.cs` - `Assets/_ImDat Assets/Scripts/Vector3 Handling/Vector3Transformer.cs`
A mathematical transformation pipeline hook for applying linear matrix transformations, basis changes, and affine projections to 3D vectors.

### Vector3 World Base ###
`Vector3WorldBase.cs` - `Assets/_ImDat Assets/Scripts/Vector3 Handling/Vector3WorldBase.cs`
The primary tangible vector entity in MathVR. Each base vector possesses:
- **`myHandle`**: The draggable origin/tip handle controlling its 3D coordinate.
- **`value`**: The local `Vector3Relay` containing its current vector components.
- **`referenceValue`**: An optional link to another relay. When assigned (as in mirror/resultant vectors), the base vector dynamically mirrors the source vector's value every frame.
- **`myRenderer` & Colliders**: Visual cylinders, arrow cones, and grab affordances.
- **Cloning & Mirroring**: Instantiates dependent mirror objects or decoupled clones.

### Vector3 World Op ###
`Vector3WorldOp.cs` - `Assets/_ImDat Assets/Scripts/Vector3 Handling/Vector3WorldOp.cs`
The composite arithmetic evaluation node. Represents mathematical operations across linear algebra:
- **Supported Operations**: Addition ($a + b$), Subtraction ($a - b$), Cross Product ($a \times b$), Scalar Projection ($\text{proj}_b a$), and Parallelepiped Volume / Span.
- **Operand Collection**: Maintains a dynamic list `operands` of `Vector3WorldBase` instances.
- **Physical Merging**: When a base vector is dropped into the operation block's trigger collider, the operation absorbs it, disables the base vector's individual handle, and tracks its position with the operation block.
- **Reactive Result Evaluation**: Continuously calculates the mathematical result into a dedicated `result` `Vector3Relay` and controls visualization guidelines (parallelograms, projection dashed lines, normal vectors).
- **Operand Swapping**: Provides `SwapOperands()` to instantly reverse operand order (vital for non-commutative operations like $a \times b = -(b \times a)$).

## Scripts ##
### Del Hammer ###
`DelHammer.cs` - `Assets/_ImDat Assets/Scripts/Collision Management/DelHammer.cs`
A physical VR tool component that triggers destruction or deactivation events upon impact with target interactive elements, supporting master and client operational modes with delayed event dispatch.

### Vector Object Spawner ###
`PrefabSpawner.cs` - `Assets/_ImDat Assets/Scripts/Spawning/PrefabSpawner.cs`
World-space respawn pads that allow users to spawn fresh base vectors and operation blocks into the VR workspace on demand.

## New Features & Tools ##
For MathVR2026, we have integrated new features and tools to create a comprehensive math visualization platform with a stable, intuitive UI/UX.

### Snap to Grid ###
A spatial discretisation system that constrains continuous 3D vector manipulation to discrete grid-aligned positions. This ensures vectors align perfectly for mathematical operations. Snapping can be dynamically toggled on or off via UI toggles that interface with `SetSnapEnabled(bool)` in `SnapGridManager.cs`.
- **SnapToGrid.cs:** Attaches to objects and contains the core positional quantisation algorithm, rounding to the nearest grid point across all three axes (`Mathf.Round(pos / gridSize) * gridSize`). It also normalises rotation.
- **SnapGridManager.cs:** A centralised manager that discovers `XRGrabInteractable` objects at runtime, listens for when users release objects, and applies a coroutine-deferred snap (one-frame delay) to avoid conflicts with the XR interaction pipeline.
- **BaseVectorGridSnap.cs & GridSnapGrabTransformer.cs:** Dedicated grab transformers that apply continuous or release-time quantization directly during XR hand manipulation.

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
`CloneTool.cs` / `HammerSpawnClone.cs`
Enables physical cloning of vectors and operations upon hammer contact. When hitting a standalone base vector or an evaluated operation block, it instantiates an independent clone or resultant mirror vector with proper offset and contextual title tagging.

### Swap Operand Tool ###
`SwapOperandHammer.cs`
Enables physical swapping of operands in multi-vector operations. Striking an operation block with this tool calls `Vector3WorldOp.SwapOperands()`, inverting the order of operands in the computation list and immediately refreshing the visual guidelines, formula display, and context card title (e.g., from $A + B$ to $B + A$, or $A \times B$ to $B \times A$).

### Lock Tool ###
`HammerLock.cs`
Provides fine-grained degrees of freedom constraint:
- **Head Lock**: Freezes the vector's tip/arrowhead so its vector values cannot be altered by hand, while allowing the entire vector body to still be repositioned. For mirror vectors, locking the head decouples the live relay link, converting the dynamic mirror into an independent clone while preserving its current value.
- **Move / Body Lock**: Freezes the origin and translation of the vector or operation block so it cannot be moved in world space.

### Colour Tool ###
`HammerColour.cs`
Cycles through a high-contrast curated color palette (`Red` $\rightarrow$ `Green` $\rightarrow$ `Blue` $\rightarrow$ `Yellow` $\rightarrow$ `White` $\rightarrow$ `Black` $\rightarrow$ `Original`) for base vectors and mirror vectors. Applies both base albedo color and matching HDR emission glow to ensure visibility against dark spatial computing backdrops.

### Seperate Tool ###
`HammerUnmerge.cs`
A separation tool for composite operations. Striking a merged operation block unmerges all operand base vectors, restores their individual draggable handles and colliders, clears their parent operation references, and disperses them laterally in 3D space with safe spacing so the user can freely re-manipulate them.

### MultiTool Hammer & PokeButton ###
`MultiToolHammer.cs` & `HammerModePokeButton.cs`
Unifies all six physical hammer interactions into a single multi-tool:
1. **Modes**: `Clone`, `Swap`, `Lock`, `Separate`, `Colour`, `Delete`.
2. **Controller Trigger Switching**: Squeezing the controller trigger while holding the hammer advances to the next tool mode with distinct sound and visual cues.
3. **Diegetic PokeButton**: A table-mounted physical button (`XRPokeInteractable`) that players can poke with their index finger to cycle modes. Features:
   - Floating 3D TextMeshPro billboard label showing current mode name and hex color.
   - Dynamic button mesh color tint and emissive glow matching the active mode.
   - Tactile XR haptic impulse sent to the poking hand.
   - Built-in debounce cooldown to prevent double-poking.

### Diegetic Vector Context Display (Context Menus) ###
`VectorContextDisplay.cs` & `VectorContextUIBuilder.cs`
World-space, billboarded UI cards floating beside vectors and operations. Displays:
- **Header**: Vector naming (e.g., `Base Vector A`, `A + B`, `A + B Mirror`, `A + B Locked Clone`).
- **Mathematical Formula & Value**: Live vector coordinates and operation formula (e.g., $a \times b = c$).
- **Responsive 3-Row Action Grid**:
  - Row 1: `[ Move: Locked/Unlocked ]` and `[ Snap: On/Off ]`.
  - Row 2: `[ Lock Head ]` (or `[ Swap ]` on operations) and `[ Delete ]`.
  - Row 3: `[ Colour ]` and `[ Mirror ]` (or `[ Separate ]` on operations).

---

# 6. Domain Model #

The MathVR domain reifies abstract linear algebra into tangible, interactive 3D spatial computational objects. The domain model below formally defines the entities, value objects, aggregates, relationships, state transitions, and business invariants governing the system.

## 6.1 Slide-Ready Architecture Diagrams (Presentation Overviews)

For slide decks, reports, or thesis defense presentations, two diagram formats are provided below:
- **Option 1: 4-Tier Layered Architecture** (Ideal for vertical or full-slide system architecture overviews).
- **Option 2: 3-Stage Pipeline / Dataflow** (Ideal for widescreen 16:9 slides, process workflows, or side-by-side presentation columns).

### Option 1: 4-Tier Layered Architecture (System Overview)

```mermaid
flowchart TD
    subgraph L1["1. Interaction Layer (VR Input)"]
        XR["XR Hands & Direct Grab (Quest 3)"]
        Ray["XR Ray Interactor (Distance Select)"]
        Poke["Table PokeButton (Haptic Tool Switcher)"]
    end

    subgraph L2["2. Tooling & Spatial Layer"]
        Hammer["MultiTool Hammer (Clone | Swap | Lock | Separate | Colour | Delete)"]
        Grid["SnapGridManager (Discrete 3D Lattice)"]
        ContextUI["Diegetic Context Cards (3D Billboard UI)"]
    end

    subgraph L3["3. Mathematical Engine (Core Domain)"]
        BaseVec["Base Vectors (Vector3WorldBase)"]
        Ops["Operation Blocks (Add | Sub | Cross | Proj | PlelPip)"]
        Relays["Reactive Data Relays (Vector3Relay)"]
        Mirrors["Mirror / Resultant Vectors"]
    end

    subgraph L4["4. Presentation & Sensory Feedback"]
        Render["3D Vector Geometry & Guidelines"]
        TMP["Live TMP Coordinates & Formulas"]
        Haptics["Controller Haptics & Visual Glows"]
    end

    XR --> BaseVec
    XR --> Hammer
    Poke --> Hammer
    Ray --> ContextUI
    Hammer --> BaseVec
    Hammer --> Ops
    ContextUI --> BaseVec
    ContextUI --> Ops
    Grid -.-> BaseVec
    Grid -.-> Ops
    BaseVec -->|Merged as Operands| Ops
    Ops --> Relays
    Relays --> Mirrors
    BaseVec --> Render
    Ops --> Render
    Ops --> TMP
    BaseVec --> TMP
    Hammer --> Haptics
    Poke --> Haptics
```

### Option 2: 3-Stage Pipeline (Compact Widescreen Flow)

```mermaid
flowchart LR
    subgraph S1["1. Physical Interaction"]
        User["VR Hands / Ray"]
        PokeBtn["PokeButton Switch"]
        MultiHammer["MultiTool Hammer"]
    end

    subgraph S2["2. Mathematical Engine"]
        Base["Base Vectors (A, B)"]
        OpBlock["Operation Block (A × B, A + B)"]
        RelayPipe["Reactive Value Relays"]
    end

    subgraph S3["3. Feedback & Outputs"]
        MirrorVec["Mirror / Resultant Vectors"]
        Guides["3D Guidelines & Geometry"]
        Card["Diegetic Context Cards"]
    end

    User -->|Direct Grab / Move| Base
    User -->|Strikes with| MultiHammer
    PokeBtn -->|Cycles 6 Modes| MultiHammer
    MultiHammer -->|Modifies State| Base
    MultiHammer -->|Modifies State| OpBlock
    Base -->|Merged into Trigger| OpBlock
    OpBlock --> RelayPipe
    RelayPipe --> MirrorVec
    OpBlock --> Guides
    OpBlock --> Card
    Base --> Card
```

---

## 6.2 Strategic Design & Bounded Contexts

MathVR is structured across four primary bounded contexts:

```
+-----------------------------------------------------------------------------------+
|                              MathVR 2026 Core System                              |
+-----------------------------------------------------------------------------------+
|  [Core Domain]                      |  [Supporting Subdomain]                     |
|  Mathematical Entity & Value Flow   |  Spatial Geometry & Snapping                |
|  - Vector3WorldBase                 |  - SnapGridManager                          |
|  - Vector3WorldOp                   |  - BaseVectorGridSnap                       |
|  - Vector3Relay                     |  - GridSnapGrabTransformer                  |
|  - Mirror / Resultant Vectors       |  - MovementGridVisualiser                   |
+-------------------------------------+---------------------------------------------+
|  [Generic Subdomain]                |  [Supporting Subdomain]                     |
|  Diegetic UI & Context Inspection   |  Tangible VR Tools & Multi-Modal Control    |
|  - VectorContextDisplay             |  - MultiToolHammer                          |
|  - VectorContextUIBuilder           |  - HammerModePokeButton                     |
|  - Billboard Camera Facing          |  - HammerLock, HammerColour, HammerUnmerge  |
+-----------------------------------------------------------------------------------+
```

1. **Mathematical Entity & Reactive Computation Domain (Core Domain)**:
   Responsible for representing algebraic vectors in 3D Euclidean space ($\mathbb{R}^3$), managing parent-child operand relationships, computing composite operations (linear combinations, cross products, projections), and propagating vector data reactively across relational chains.
2. **Spatial Geometry & Discretisation Domain (Supporting Subdomain)**:
   Constrains continuous floating-point transforms to discrete spatial lattices ($\Delta x, \Delta y, \Delta z = k \cdot s$). Handles grabbing constraints, drop-time alignment, and real-time visual grid planes.
3. **Diegetic Context UI Domain (Generic Subdomain)**:
   Provides non-intrusive, world-space visual representations of mathematical states, capability inspectability, and direct action triggers without breaking VR presence.
4. **Tangible VR Tools & Multi-Modal Control Domain (Supporting Subdomain)**:
   Encapsulates physical VR tool metaphors (hammers, buttons, racks), managing mode transitions, collision/trigger dispatch, haptic feedback loops, and debounce synchronization.

---

## 6.3 Domain Model Class Diagram

The following UML class diagram depicts the core domain entities, their attributes, methods, and structural associations:

```mermaid
classDiagram
    direction TB

    class Vector3WorldBase {
        +GameObject myHandle
        +Vector3Relay value
        +Vector3Relay referenceValue
        +Renderer myRenderer
        +Vector3WorldOp myOperation
        +Vector3WorldBase clonePrefab
        +Transform clonePoint
        +bool cloneAllow
        +float spawnClock
        +bool trackRotation
        +Start() void
        +Update() void
        +DetachHandle() void
        +SpawnClone() void
        +DelHammer() void
        +OnDisable() void
    }

    class Vector3WorldOp {
        +Operation operation
        +Vector3Relay result
        +GameObject resultDisplay
        +int maxSubjects
        +List~Vector3WorldBase~ operands
        +Vector3WorldBase clonePrefab
        +Transform clonePoint
        +bool cloneAllow
        +List~LineRendererLink~ guideLines
        +TrackOperands() void
        +SpawnClone() void
        +SwapOperands() void
        +SyncGuidelines_Proj() void
    }

    class Operation {
        <<enumeration>>
        Add
        Sub
        Cross
        Proj
        PlelPip
    }

    class Vector3Relay {
        +Vector3 value
        +bool displayValue
    }

    class VectorContextDisplay {
        +Vector3WorldBase targetVectorBase
        +Vector3WorldOp targetVectorOp
        +TMP_Text titleText
        +TMP_Text bodyText
        +Button lockHeadButton
        +Button lockMoveButton
        +Button snapButton
        +Button deleteButton
        +Button mirrorButton
        +Button colourButton
        +Button swapButton
        +Button separateButton
        +bool billboardToCamera
        +UpdateContextUI() void
        +CloseForMerge() void
    }

    class MultiToolHammer {
        +HammerMode currentMode
        +float cooldownDuration
        +float separateOffsetDistance
        +Renderer hammerHeadRenderer
        +TMP_Text modeLabelText
        +CycleNextMode() void
        +SetMode(HammerMode) void
        +AutoHookPokeButton() void
        +GetColorForMode(HammerMode)$ Color
        +GetTitleForMode(HammerMode)$ string
    }

    class HammerMode {
        <<enumeration>>
        Clone
        Swap
        Lock
        Separate
        Colour
        Delete
    }

    class HammerModePokeButton {
        +MultiToolHammer targetHammer
        +XRBaseInteractable pokeInteractable
        +Button uiButton
        +TMP_Text modeLabel
        +Renderer buttonRenderer
        +float hapticAmplitude
        +float cooldownDuration
        +TriggerCycleMode() void
        +UpdateVisuals() void
        +EnsureModeLabel() void
    }

    class HammerLock {
        <<utility>>
        +IsVectorLocked(Vector3WorldBase)$ bool
        +HasSavedRef(Vector3WorldBase)$ bool
        +SetVectorLocked(Vector3WorldBase, bool)$ void
        +SetChildInteractable(Vector3WorldBase, string, bool)$ void
        +CleanupVector(Vector3WorldBase)$ void
    }

    class HammerColour {
        <<utility>>
        +CycleColour(Vector3WorldBase, float)$ string
        +GetCurrentColourName(Vector3WorldBase)$ string
        +RestoreOriginalColour(Vector3WorldBase)$ void
    }

    class HammerUnmerge {
        <<utility>>
        +SeparateVectors(Vector3WorldOp, float)$ bool
    }

    class SnapGridManager {
        +float gridSize
        +bool snapEnabled
        +SetSnapEnabled(bool) void
        +SetGridSize(float) void
        +SnapPosition(Vector3) Vector3
    }

    %% Relationships
    Vector3WorldOp ..> Operation : uses
    Vector3WorldBase "1" *-- "1" Vector3Relay : value
    Vector3WorldBase "0..1" o-- "1" Vector3Relay : referenceValue (Mirror)
    Vector3WorldBase "0..1" --> "0..1" Vector3WorldOp : myOperation
    Vector3WorldBase "1" *-- "0..1" VectorContextDisplay : inspects

    Vector3WorldOp "1" *-- "1" Vector3Relay : result
    Vector3WorldOp "1" o-- "0..*" Vector3WorldBase : operands
    Vector3WorldOp "1" *-- "0..1" VectorContextDisplay : inspects

    MultiToolHammer ..> HammerMode : currentMode
    MultiToolHammer "1" ..> Vector3WorldBase : manipulates
    MultiToolHammer "1" ..> Vector3WorldOp : manipulates
    MultiToolHammer ..> HammerLock : delegates Lock
    MultiToolHammer ..> HammerColour : delegates Colour
    MultiToolHammer ..> HammerUnmerge : delegates Separate

    HammerModePokeButton "1" --> "1" MultiToolHammer : controls & syncs
    SnapGridManager ..> Vector3WorldBase : discretises
    SnapGridManager ..> Vector3WorldOp : discretises
```

---

## 6.4 Aggregates and Domain Boundaries

### 1. Vector Aggregate
- **Aggregate Root**: `Vector3WorldBase`
- **Internal Entities & Value Objects**:
  - `Vector3Relay (value)`: Encapsulates local coordinate vector $[x, y, z]$.
  - `Vector3Relay (referenceValue)`: Optional reactive upstream provider.
  - `myHandle`: Manipulable endpoint determining orientation and magnitude.
  - `VectorContextDisplay`: Local diegetic inspector and control panel.
- **Responsibilities**:
  - Enforces invariant that if `referenceValue != null`, local `value = referenceValue.value` every frame.
  - Controls lifecycle transitions between standalone vector, merged operand, mirror vector, and decoupled clone.
  - Handles cloning and memory cleanup on destruction.

### 2. Operation Aggregate
- **Aggregate Root**: `Vector3WorldOp`
- **Internal Entities & Value Objects**:
  - `operands (List<Vector3WorldBase>)`: Ordered collection of merged vector entities.
  - `result (Vector3Relay)`: Evaluated output relay.
  - `guideLines (List<LineRendererLink>)`: Visual geometry linking operands to result.
  - `resultDisplay (GameObject)`: Resultant arrow visualization.
  - `VectorContextDisplay`: Operation-level inspector card.
- **Responsibilities**:
  - Enforces operand capacity limits ($N \le \text{maxSubjects}$).
  - Evaluates mathematical functions ($+, -, \times, \text{proj}$) over active operands.
  - Disables individual operand handles upon absorption to maintain single-point-of-control.
  - Executes operand order inversion via `SwapOperands()`.

### 3. Tooling Aggregate
- **Aggregate Root**: `MultiToolHammer`
- **Internal Entities & Collaborators**:
  - `HammerMode (Value Object)`: Discrete active state.
  - `HammerModePokeButton`: External diegetic actuator for mode cycling.
  - `HammerLock`, `HammerColour`, `HammerUnmerge`: Stateless execution delegates.
- **Responsibilities**:
  - Coordinates physical collisions and trigger overlaps.
  - Manages cooldown timers to ensure idempotency and debounce user interactions.
  - Synchronizes visual status (colors, labels, shaders) across both hammer and poke button.

---

## 6.5 State Machines & Lifecycle Dynamics

### 6.5.1 Vector & Mirror Lifecycle

The lifecycle of a vector follows a state transition path from instantiation to operation merging, mirror generation, and lock decoupling:

```mermaid
stateDiagram-v2
    direction TB

    [*] --> StandaloneBase : Spawner Instantiation
    StandaloneBase --> SnappedBase : Snap To Grid Active
    SnappedBase --> StandaloneBase : Snap Disabled

    StandaloneBase --> HeadLockedBase : Lock Head Action
    HeadLockedBase --> StandaloneBase : Unlock Head Action

    StandaloneBase --> MergedOperand : OnTriggerEnter(Vector3WorldOp)
    state MergedOperand {
        [*] --> OperandTracking
        OperandTracking --> OperandSwapped : Swap Operands Action
        OperandSwapped --> OperandTracking
    }

    MergedOperand --> StandaloneBase : Separate / Unmerge Action

    state Vector3WorldOp {
        [*] --> EmptyOp
        EmptyOp --> PartialOp : 1 Operand Absorbed
        PartialOp --> EvaluatedOp : Required Operands Absorbed
    }

    EvaluatedOp --> LiveMirror : Spawn Mirror Action
    state LiveMirror {
        [*] --> ReactiveSync : referenceValue = Op.result
    }

    LiveMirror --> DecoupledClone : Lock Head Action
    note right of DecoupledClone
        referenceValue decoupled & cached.
        Transforms into independent clone.
    end note

    DecoupledClone --> LiveMirror : Unlock Head Action

    StandaloneBase --> [*] : Delete Action
    EvaluatedOp --> [*] : Delete Action
    LiveMirror --> [*] : Delete Action
    DecoupledClone --> [*] : Delete Action
```

---

### 6.5.2 MultiTool Hammer Mode Cycling

The `MultiToolHammer` cycles deterministically across six states. The transition is triggered either by a controller trigger squeeze or by physical interaction with the `HammerModePokeButton`:

```mermaid
stateDiagram-v2
    direction LR

    Clone --> Swap : Poke / Trigger
    Swap --> Lock : Poke / Trigger
    Lock --> Separate : Poke / Trigger
    Separate --> Colour : Poke / Trigger
    Colour --> Delete : Poke / Trigger
    Delete --> Clone : Poke / Trigger
```

---

### 6.5.3 Reactive Value Propagation Sequence

When a player moves a base vector in VR, changes cascade reactively through operations and dependent mirrors:

```mermaid
sequenceDiagram
    autonumber
    actor Player as VR Player Hand
    participant Handle as Base Vector Handle
    participant Base as Vector3WorldBase (A)
    participant RelayA as Vector3Relay (A.value)
    participant Op as Vector3WorldOp (A + B)
    participant ResultRelay as Vector3Relay (Op.result)
    participant Mirror as Vector3WorldBase (Mirror)
    participant UI as VectorContextDisplay

    Player->>Handle: Grabs & Translates Handle
    Handle->>Base: Updates World Position
    Base->>RelayA: Writes new (x, y, z) coordinates
    RelayA->>Op: Triggers Operands Evaluation
    Op->>Op: Computes Result: (A.value + B.value)
    Op->>ResultRelay: Updates Result Value
    ResultRelay->>Mirror: Mirror.Update() reads referenceValue
    Mirror->>Mirror: Sets local value = Op.result.value
    Op->>UI: Updates Formula & Coordinate Text
    Mirror->>UI: Updates Mirror Card Components
```

---

## 6.6 Ubiquitous Language & Domain Glossary

| Term | Domain Definition |
| :--- | :--- |
| **Base Vector** | A primary tangible 3D arrow entity (`Vector3WorldBase`) with an independent origin handle, tip handle, and orientation. |
| **Operation Block** | A composite mathematical evaluation node (`Vector3WorldOp`) that accepts merged operands and computes a resultant vector. |
| **Operand** | A base vector whose positional control has been surrendered to an operation block upon entering its trigger volume. |
| **Mirror Vector** | A base vector whose `referenceValue` points to another vector or operation result, making its values dynamically update in sync with the source. |
| **Decoupled Clone** | A former mirror vector whose `referenceValue` was detached (e.g. by locking its head), freezing its state into an independent vector. |
| **Head Lock** | A constraint state that disables manipulation of a vector's tip handle, preventing alterations to its magnitude and direction. |
| **Move / Body Lock** | A constraint state that freezes an entity's origin transform, preventing spatial translation in the world. |
| **Spatial Lattice** | A 3D discrete grid governed by `SnapGridManager` where object coordinates are rounded to multiples of `gridSize`. |
| **MultiTool Hammer** | A versatile physical tool (`MultiToolHammer`) with an internal state machine that performs one of six actions upon impact. |
| **PokeButton** | A diegetic table-mounted button (`HammerModePokeButton`) supporting tactile XR poke interactions to switch tool modes. |
| **Diegetic Context UI** | World-space floating context cards (`VectorContextDisplay`) attached directly to vectors to present metadata and controls in VR. |

---

## 6.7 Domain Invariants & Business Logic Rules

1. **Operand Cardinality Invariant**:
   - Binary operations (`Add`, `Sub`, `Cross`, `Proj`) require exactly 2 operands to evaluate and display a resultant vector.
   - Ternary operations (`PlelPip`) require exactly 3 operands to compute the scalar triple product and 3D bounding geometry.
   - While operands count is less than required, `resultDisplay` remains inactive.

2. **Handle Ownership & Ingestion Invariant**:
   - When a base vector merges into an operation block, its `myHandle` must be deactivated (`DetachHandle()`), its direct grabbing collider disabled, and its context UI closed. Positional tracking is transferred exclusively to `Vector3WorldOp.TrackOperands()`.

3. **Mirror Binding & Decoupling Invariant**:
   - A mirror vector linked to an upstream source via `referenceValue` cannot spawn another mirror (prevents recursive mirror loops).
   - Locking the head of a mirror vector caches `referenceValue` into internal state and sets `referenceValue = null`. This freezes the vector's current coordinates and renames the display to `{Title} Locked Clone`. Unlocking restores the reactive `referenceValue` link.

4. **Separation Dispersion Invariant**:
   - Unmerging an operation via `HammerUnmerge.SeparateVectors()` restores `myHandle`, re-enables colliders, clears `myOperation = null`, and translates operands laterally along predefined vectors ($\pm \Delta d \cdot \hat{x}, +\Delta d \cdot \hat{y}$) to prevent immediate re-triggering of the merge collider.

5. **Tool Idempotency & Haptic Debounce Invariant**:
   - Every physical tool impact and poke interaction enforces a minimum cooldown ($t_{\text{cooldown}} \ge 0.25\text{s}$), preventing multi-frame collision bounce or double-poking races.
   - Poking the `PokeButton` triggers an XR haptic impulse ($\text{amplitude} = 0.5$, $\text{duration} = 0.06\text{s}$) on the poking hand controller.
