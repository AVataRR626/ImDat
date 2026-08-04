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


