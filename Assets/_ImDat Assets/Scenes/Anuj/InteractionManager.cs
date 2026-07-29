// InteractionManager.cs — DEPRECATED
//
// This script has been split into four focused managers:
//
//   SnapGridManager.cs         — snap toggle, grid size, MovementGridVisualiser setup
//   SelectionHighlightManager.cs — colour-on-select / restore-on-release
//   VectorDisplayManager.cs    — show/hide Vector3Relay UI values
//   LevelManager.cs            — win condition, win UI, scene loading, ResetScene
//
// If you have existing scene references to this component, replace them with the
// relevant new manager above.  You can safely delete this file once migrated.
//
// Each new manager self-registers in Start() — just add it to any GameObject.

using UnityEngine;

[System.Obsolete("InteractionManager is deprecated. Use SnapGridManager, SelectionHighlightManager, VectorDisplayManager, and LevelManager instead.")]
public class InteractionManager : MonoBehaviour
{
    void Awake()
    {
        Debug.LogWarning(
            "[InteractionManager] This component is deprecated and does nothing. " +
            "Replace it with SnapGridManager, SelectionHighlightManager, " +
            "VectorDisplayManager, and LevelManager.",
            this);
    }
}
