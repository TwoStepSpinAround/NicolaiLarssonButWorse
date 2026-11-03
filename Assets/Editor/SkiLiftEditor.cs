using UnityEditor;
using UnityEngine;

// A draggable handle in the Scene view for where a ski lift drops its riders off.
[CustomEditor(typeof(SkiLift))]
public class SkiLiftEditor : Editor
{
    void OnSceneGUI()
    {
        var lift = (SkiLift)target;
        EditorGUI.BeginChangeCheck();
        Vector3 moved = Handles.PositionHandle(lift.origin, Quaternion.identity);
        Handles.Label(lift.origin + Vector3.up * 0.8f, "Lift origin");
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(lift, "Move Ski Lift Origin");
            lift.origin = moved;
        }
    }
}
