using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Turns the shared level objects (player, platforms, camera, HUD, buttons, ...) into prefabs
// and makes every level scene use instances of them, so editing a prefab changes every level.
//
// The first scene that contains an object becomes the source of its prefab (keeping any edits
// made there). In the other scenes the object is swapped for a prefab instance in the same spot,
// and every reference to it (LevelManager, camera targets, button targets) is rewired.
[InitializeOnLoad]
public static class PrefabConverter
{
    public const string PrefabFolder = "Assets/Prefabs";
    const string MeshFolder = "Assets/Meshes";

    struct Target
    {
        public string prefab;
        public Func<Scene, IEnumerable<GameObject>> find;
        // Keep the scene object's script settings (e.g. a gate's timer or a pad's launch speed) as overrides.
        public bool copyValues;
        // Keep the scene object's size (e.g. fields of different sizes) as an override.
        public bool keepScale;
    }

    static readonly Target[] Targets =
    {
        new Target { prefab = "Player", find = s => Find<PlayerController>(s) },
        new Target { prefab = "Reflection", find = s => Find<Reflection>(s) },
        new Target { prefab = "StartPlatform", find = s => Find<ElevatorPlatform>(s, p => !p.isExit) },
        new Target { prefab = "EndPlatform", find = s => Find<ElevatorPlatform>(s, p => p.isExit) },
        new Target { prefab = "PlayerCamera", find = s => Find<CinemachineCamera>(s) },
        new Target { prefab = "MainCamera", find = s => Find<CinemachineBrain>(s) },
        new Target { prefab = "Sun", find = s => Find<Light>(s, l => l.type == LightType.Directional) },
        new Target { prefab = "GlobalVolume", find = s => Find<Volume>(s) },
        new Target { prefab = "HUD", find = s => Find<LevelHUD>(s) },
        new Target { prefab = "EventSystem", find = s => Find<EventSystem>(s) },
        // Only standard-size buttons; small ice-puzzle buttons and odd sizes keep their own size.
        new Target { prefab = "Button", find = s => Find<PressureButton>(s, b => b.requiredWeight <= 1 && ButtonSize(b, 2f)), copyValues = true },
        new Target { prefab = "HeavyButton", find = s => Find<PressureButton>(s, b => b.requiredWeight > 1 && ButtonSize(b, 3f)), copyValues = true },
        new Target { prefab = "Crate", find = s => Find<Crate>(s) },
        new Target { prefab = "LaserGrid", find = s => Find<SelectiveBarrier>(s), keepScale = true },
        new Target { prefab = "InverterField", find = s => Find<InverterField>(s), keepScale = true },
        new Target { prefab = "FreezingMist", find = s => Find<FreezeZone>(s), keepScale = true },
        new Target { prefab = "Fire", find = s => Find<HeatZone>(s) },
        // Only gates; lifts and other moving platforms have their own sizes and stay as they are.
        new Target { prefab = "Gate", find = s => Find<MovingPlatform>(s, p => p.name.StartsWith("Gate")), copyValues = true },
        new Target { prefab = "Seesaw", find = FindSeesaws },
        new Target { prefab = "ExtraField", find = s => Find<ExtraField>(s), keepScale = true },
        new Target { prefab = "JumpPad", find = s => Find<JumpPad>(s), copyValues = true },
    };

    static PrefabConverter()
    {
        // Convert the existing levels once. Scenes that already use the prefabs are left as they are.
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (EditorPrefs.GetBool(ConvertedKey, false)) return;
            if (EditorBuildSettings.scenes.Length == 0) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            ConvertAllLevels();
        };
    }

    static string ConvertedKey => $"PrefabConverterDone:{Application.dataPath}";

    public static string PrefabPath(string name) => $"{PrefabFolder}/{name}.prefab";

    [MenuItem("Tools/Use Prefabs In All Levels")]
    static void ConvertFromMenu()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        ConvertAllLevels();
    }

    public static void ConvertAllLevels()
    {
        string returnTo = SceneManager.GetActiveScene().path;
        foreach (var buildScene in EditorBuildSettings.scenes)
        {
            var scene = EditorSceneManager.OpenScene(buildScene.path, OpenSceneMode.Single);
            ConvertScene(scene);
            EditorSceneManager.SaveScene(scene);
        }
        if (!string.IsNullOrEmpty(returnTo)) EditorSceneManager.OpenScene(returnTo);
        EditorPrefs.SetBool(ConvertedKey, true);
        Debug.Log("All levels now use the prefabs in Assets/Prefabs.");
    }

    // Replaces the shared objects in an open scene with prefab instances, creating prefabs that don't exist yet.
    public static void ConvertScene(Scene scene)
    {
        EnsureFolder(PrefabFolder);
        var replaced = new Dictionary<Object, Object>();
        var pairs = new List<(GameObject oldRoot, GameObject newRoot, bool copyValues)>();

        foreach (var target in Targets)
        {
            foreach (var go in target.find(scene).ToList())
            {
                string path = PrefabPath(target.prefab);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);

                if (PrefabUtility.GetCorrespondingObjectFromSource(go) == prefab && prefab != null) continue;

                if (prefab == null)
                {
                    // This object becomes the prefab; it stays in the scene, now as an instance.
                    BakeTiledMeshes(go, target.prefab);
                    PrefabUtility.SaveAsPrefabAssetAndConnect(go, path, InteractionMode.AutomatedAction);
                    continue;
                }

                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                instance.name = go.name;
                instance.transform.SetParent(go.transform.parent, false);
                instance.transform.SetSiblingIndex(go.transform.GetSiblingIndex());
                // Objects that keep their own size also keep their own orientation; others are turned to fit.
                var rotation = target.keepScale ? go.transform.rotation : MatchRotation(go.transform, prefab.transform);
                instance.transform.SetPositionAndRotation(go.transform.position, rotation);
                if (target.keepScale) instance.transform.localScale = go.transform.localScale;

                MapHierarchy(go, instance, replaced);
                pairs.Add((go, instance, target.copyValues));
            }
        }

        if (pairs.Count == 0) return;

        // Links the old objects had to the rest of the scene (camera target, button target, ...).
        foreach (var (oldRoot, newRoot, copyValues) in pairs)
            CopySceneReferences(oldRoot, newRoot, replaced, copyValues);

        // Everything in the scene that pointed at an old object now points at its replacement.
        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var component in root.GetComponentsInChildren<Component>(true))
                if (component != null) Remap(component, replaced);
        }

        foreach (var (oldRoot, _, _) in pairs)
            Object.DestroyImmediate(oldRoot);

        EditorSceneManager.MarkSceneDirty(scene);
    }

    static bool ButtonSize(PressureButton button, float size)
    {
        var trigger = button.GetComponent<BoxCollider>();
        return trigger != null && Mathf.Abs(trigger.size.x - size) < 0.01f;
    }

    static IEnumerable<GameObject> Find<T>(Scene scene, Func<T, bool> filter = null) where T : Component
    {
        return scene.GetRootGameObjects()
            .SelectMany(r => r.GetComponentsInChildren<T>(true))
            .Where(c => filter == null || filter(c))
            .Select(c => c.gameObject)
            .Distinct();
    }

    // The builder makes a seesaw from a separate plank and pivot post; group them under one object.
    static IEnumerable<GameObject> FindSeesaws(Scene scene)
    {
        foreach (var hinge in Find<HingeJoint>(scene).ToList())
        {
            if (hinge.transform.parent != null && hinge.transform.parent.name == "Seesaw")
            {
                yield return hinge.transform.parent.gameObject;
                continue;
            }

            var group = new GameObject("Seesaw");
            SceneManager.MoveGameObjectToScene(group, scene);
            group.transform.SetParent(hinge.transform.parent, false);
            group.transform.position = hinge.transform.position;

            var pivot = Find<Transform>(scene, t => t.name == "Scale Pivot" && t.parent == hinge.transform.parent &&
                Mathf.Abs(t.position.x - hinge.transform.position.x) < 0.01f && Mathf.Abs(t.position.z - hinge.transform.position.z) < 0.01f)
                .FirstOrDefault();
            if (pivot != null) pivot.transform.SetParent(group.transform, true);
            hinge.transform.SetParent(group.transform, true);
            yield return group;
        }
    }

    // A box scaled (a, b, c) in the scene matching a prefab scaled (c, b, a) is the same object turned 90°.
    static Quaternion MatchRotation(Transform old, Transform prefab)
    {
        Vector3 a = old.localScale, b = prefab.localScale;
        bool swapped = !Mathf.Approximately(a.x, a.z) && Mathf.Approximately(a.x, b.z) && Mathf.Approximately(a.z, b.x);
        return swapped ? old.rotation * Quaternion.Euler(0f, 90f, 0f) : old.rotation;
    }

    // Pairs up each object and component in the old hierarchy with its counterpart in the new one.
    static void MapHierarchy(GameObject oldRoot, GameObject newRoot, Dictionary<Object, Object> map)
    {
        foreach (var oldTransform in oldRoot.GetComponentsInChildren<Transform>(true))
        {
            string path = AnimationUtility.CalculateTransformPath(oldTransform, oldRoot.transform);
            var newTransform = path.Length == 0 ? newRoot.transform : newRoot.transform.Find(path);
            if (newTransform == null) continue;

            map[oldTransform.gameObject] = newTransform.gameObject;
            foreach (var group in oldTransform.GetComponents<Component>().Where(c => c != null).GroupBy(c => c.GetType()))
            {
                var counterparts = newTransform.GetComponents(group.Key);
                int i = 0;
                foreach (var oldComponent in group)
                {
                    if (i < counterparts.Length) map[oldComponent] = counterparts[i];
                    i++;
                }
            }
        }
    }

    // Copies references to scene objects outside the old hierarchy onto the matching new components.
    static void CopySceneReferences(GameObject oldRoot, GameObject newRoot, Dictionary<Object, Object> map, bool copyValues)
    {
        foreach (var oldComponent in oldRoot.GetComponentsInChildren<Component>(true))
        {
            if (oldComponent == null || !map.TryGetValue(oldComponent, out var newComponent)) continue;

            if (oldComponent is Transform) continue;

            var source = new SerializedObject(oldComponent);
            var destination = new SerializedObject(newComponent);
            var property = source.GetIterator();
            while (property.NextVisible(true))
            {
                // Plain script settings (numbers, vectors, toggles) on our own scripts.
                if (copyValues && oldComponent is MonoBehaviour && property.propertyType != SerializedPropertyType.ObjectReference
                    && !property.hasVisibleChildren)
                {
                    destination.CopyFromSerializedProperty(property);
                    continue;
                }

                if (!IsUserReference(property)) continue;
                // Only links to other objects in the scene. Generated meshes and other in-memory assets
                // stay as the prefab has them, otherwise they become overrides that block prefab edits.
                var value = property.objectReferenceValue;
                if (!IsSceneObject(value) || IsInside(value, oldRoot)) continue;

                var copy = destination.FindProperty(property.propertyPath);
                if (copy != null) copy.objectReferenceValue = value;
            }
            destination.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    // Only the references shown in the Inspector (Follow, target, player, ...). Hidden internals such as
    // a component's owner object or a Transform's parent and children must never be rewritten.
    static bool IsUserReference(SerializedProperty property)
    {
        return property.propertyType == SerializedPropertyType.ObjectReference && property.name != "m_Script";
    }

    static void Remap(Component component, Dictionary<Object, Object> map)
    {
        if (component is Transform) return;

        var serialized = new SerializedObject(component);
        var property = serialized.GetIterator();
        bool changed = false;
        while (property.NextVisible(true))
        {
            if (!IsUserReference(property)) continue;
            var value = property.objectReferenceValue;
            if (value != null && map.TryGetValue(value, out var replacement))
            {
                property.objectReferenceValue = replacement;
                changed = true;
            }
        }
        if (changed) serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    static bool IsSceneObject(Object value)
    {
        var go = value as GameObject ?? (value as Component)?.gameObject;
        return go != null && go.scene.IsValid();
    }

    static bool IsInside(Object value, GameObject root)
    {
        var go = value as GameObject ?? (value as Component)?.gameObject;
        return go != null && go.transform.IsChildOf(root.transform);
    }

    // Scene boxes generate their tiled mesh on the fly; prefabs get a saved mesh asset instead,
    // so instances don't carry a mesh override.
    static void BakeTiledMeshes(GameObject root, string prefabName)
    {
        foreach (var tiled in root.GetComponentsInChildren<TiledBox>(true))
        {
            EnsureFolder(MeshFolder);
            var mesh = TiledBox.BuildMesh(tiled.transform.lossyScale, tiled.tileSize);
            mesh.name = $"{prefabName}_{tiled.name}";
            string path = AssetDatabase.GenerateUniqueAssetPath($"{MeshFolder}/{mesh.name}.asset");
            AssetDatabase.CreateAsset(mesh, path);

            var filter = tiled.GetComponent<MeshFilter>();
            Object.DestroyImmediate(tiled);
            filter.sharedMesh = mesh;
        }
    }

    static void EnsureFolder(string path)
    {
        if (!AssetDatabase.IsValidFolder(path))
            AssetDatabase.CreateFolder("Assets", path.Substring("Assets/".Length));
    }
}
