using System.Numerics;

namespace LuauEngine.Editor.Core.Models;

// frozen start-of-drag state for one selected object so multi-frame gizmo drags
// always compute total offsets from the drag origin with zero cumulative drift
public sealed record TransformDragSnapshot(
    SceneNode Node,
    Vector3 StartLocalPosition,
    Quaternion StartLocalRotation,
    Vector3 StartLocalScale,
    Matrix4x4 InverseParentWorld,
    Quaternion ParentWorldRotation);
