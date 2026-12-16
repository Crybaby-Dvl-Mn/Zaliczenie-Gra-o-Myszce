#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(MazeGenerationController))]
public class MazeGenerationControllerEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        MazeGenerationController controller = (MazeGenerationController)target;

        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("Akcje Generatora", EditorStyles.boldLabel);

        GUI.backgroundColor = new Color(0.4f, 0.85f, 0.45f);
        if (GUILayout.Button("Generuj Nowy Losowy Labirynt", GUILayout.Height(32)))
        {
            Undo.RecordObject(controller, "Generate Random Maze");
            controller.GenerateRandomMaze();
        }

        GUI.backgroundColor = new Color(0.45f, 0.75f, 0.95f);
        if (GUILayout.Button("Generuj z Obecnych Ustawien (Kontrolera)", GUILayout.Height(26)))
        {
            controller.GenerateMazeFromController();
        }

        GUI.backgroundColor = new Color(0.95f, 0.45f, 0.45f);
        if (GUILayout.Button("Wyczysc Labirynt", GUILayout.Height(24)))
        {
            controller.ClearMaze();
        }

        GUI.backgroundColor = Color.white;
    }
}
#endif
