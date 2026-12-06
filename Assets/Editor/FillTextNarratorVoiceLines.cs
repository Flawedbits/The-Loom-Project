using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// Copies voice lines from a folder of clips + the Voice Line Library into the Text Narrator
/// of the open scene, inside the editor (so unsaved scene changes are kept).
/// Runs once automatically per level (Level2, Level3); afterwards use Tools > The Loom > Fill Text Narrator Voice Lines.
[InitializeOnLoad]
public static class FillTextNarratorVoiceLines
{
    private static readonly string[] AutoRunScenes = { "Level2", "Level3" };
    private const string DoneKeyPrefix = "TheLoom.VoiceLinesFilled.";

    static FillTextNarratorVoiceLines()
    {
        EditorApplication.delayCall += TryAutoRun;
        EditorSceneManager.sceneOpened += (scene, mode) => TryAutoRun();
    }

    private static void TryAutoRun()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            return;
        }

        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            if (!scene.isLoaded || System.Array.IndexOf(AutoRunScenes, scene.name) < 0 ||
                EditorPrefs.GetBool(DoneKeyPrefix + scene.name, false))
            {
                continue;
            }

            if (Fill(scene) > 0)
            {
                EditorPrefs.SetBool(DoneKeyPrefix + scene.name, true);
            }
        }
    }

    [MenuItem("Tools/The Loom/Fill Text Narrator Voice Lines")]
    private static void FillFromMenu()
    {
        int total = 0;
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            if (scene.isLoaded)
            {
                total += Fill(scene);
            }
        }

        if (total == 0)
        {
            Debug.Log("Fill Text Narrator Voice Lines: nothing new to add.");
        }
    }

    /// Adds every library line that the scene's narrators do not have yet. Returns how many were added.
    private static int Fill(Scene scene)
    {
        VoiceLineLibrary library = Resources.Load<VoiceLineLibrary>("VoiceLineLibrary");
        if (library == null || library.voiceLines == null)
        {
            return 0;
        }

        int added = 0;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (TextNarrator narrator in root.GetComponentsInChildren<TextNarrator>(true))
            {
                added += FillNarrator(narrator, library);
            }
        }

        if (added > 0)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log($"Fill Text Narrator Voice Lines: added {added} voice line(s) in '{scene.name}'. Save the scene to keep them.");
        }

        return added;
    }

    private static int FillNarrator(TextNarrator narrator, VoiceLineLibrary library)
    {
        var serialized = new SerializedObject(narrator);
        SerializedProperty lines = serialized.FindProperty("voiceLines");

        var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < lines.arraySize; i++)
        {
            string message = lines.GetArrayElementAtIndex(i).FindPropertyRelative("message").stringValue;
            if (message != null)
            {
                existing.Add(message.Trim());
            }
        }

        int added = 0;
        foreach (VoiceLineLibrary.VoiceLine line in library.voiceLines)
        {
            if (line == null || line.clip == null || string.IsNullOrWhiteSpace(line.message) ||
                existing.Contains(line.message.Trim()))
            {
                continue;
            }

            int index = lines.arraySize;
            lines.arraySize = index + 1;
            SerializedProperty element = lines.GetArrayElementAtIndex(index);
            element.FindPropertyRelative("message").stringValue = line.message;
            element.FindPropertyRelative("clip").objectReferenceValue = line.clip;
            existing.Add(line.message.Trim());
            added++;
        }

        if (added > 0)
        {
            serialized.ApplyModifiedProperties(); // also records Undo
        }

        return added;
    }
}
