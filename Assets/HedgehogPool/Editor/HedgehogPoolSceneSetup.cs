using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HedgehogPool.EditorTools
{
    /// <summary>
    /// Menu: Hedgehog Pool > Open Game Scene.
    /// Creates Assets/HedgehogPool/HedgehogPool.unity (a camera plus the HedgehogPoolGame component)
    /// if it does not exist yet, puts it first in the build settings, and opens it.
    /// </summary>
    public static class HedgehogPoolSceneSetup
    {
        const string ScenePath = "Assets/HedgehogPool/HedgehogPool.unity";

        [MenuItem("Hedgehog Pool/Open Game Scene")]
        public static void OpenOrCreate()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (!File.Exists(ScenePath))
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

                var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
                var cam = camGo.AddComponent<Camera>();
                cam.orthographic = true;
                cam.orthographicSize = 9f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.17f, 0.12f, 0.10f);
                camGo.transform.position = new Vector3(0, 0, -10);

                new GameObject("Hedgehog Pool").AddComponent<HedgehogPoolGame>();

                EditorSceneManager.SaveScene(scene, ScenePath);
                Debug.Log("Hedgehog Pool: created " + ScenePath + ". Press Play, drag back and let go to shoot.");
            }
            else
            {
                EditorSceneManager.OpenScene(ScenePath);
            }

            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            list.RemoveAll(s => s.path == ScenePath || s.path == "Assets/InkfuelExpress/Driving.unity");
            list.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
