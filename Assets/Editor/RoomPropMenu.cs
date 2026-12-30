using Prototype;
using UnityEditor;
using UnityEngine;

/// <summary>하이어라키 우클릭 → Prototype → 방 기믹. 방 한가운데에 하나 놓는다.</summary>
public static class RoomPropMenu
{
    [MenuItem("GameObject/Prototype/방 기믹/함정", false, 10)]
    private static void Trap() => Create<TrapProp>("Trap");

    [MenuItem("GameObject/Prototype/방 기믹/장애물", false, 11)]
    private static void Obstacle() => Create<ObstacleProp>("Obstacle");

    [MenuItem("GameObject/Prototype/방 기믹/파괴물", false, 12)]
    private static void Breakable() => Create<BreakableProp>("Breakable");

    private static void Create<T>(string name) where T : RoomProp
    {
        var go = new GameObject(name);
        go.AddComponent<T>();
        Undo.RegisterCreatedObjectUndo(go, $"{name} 놓기");
        Selection.activeGameObject = go;
    }
}
