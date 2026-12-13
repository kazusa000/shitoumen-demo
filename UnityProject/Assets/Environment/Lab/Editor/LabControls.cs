using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using LabEnvironment;

[CustomEditor(typeof(LabDirector))]
sealed class LabControls : Editor
{
    public override void OnInspectorGUI()
    {
        var d=(LabDirector)target;
        if(d.rigs!=null && d.rigs.Length==3)
        {
            EditorGUILayout.LabelField("LAB     /     TIME OF DAY", EditorStyles.boldLabel);
            foreach(LabDirector.TimeOfDay t in System.Enum.GetValues(typeof(LabDirector.TimeOfDay)))
                if(GUILayout.Button((t==d.activeTime?"●   ":"")+t)) { d.SetTime(t); Refresh(d); }
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("SHOT     /     16 : 9", EditorStyles.boldLabel);
            for(int i=0;i<d.shots.Length;i++)
                if(GUILayout.Button((i==d.activeShot?"●   ":"")+d.shots[i].name)) { d.SetShot(i); Refresh(d); }
            EditorGUILayout.Space();
        }
        DrawDefaultInspector();
    }
    static void Refresh(LabDirector d)
    {
        if(!Application.isPlaying) EditorSceneManager.MarkSceneDirty(d.gameObject.scene);
        SceneView.RepaintAll();
        EditorApplication.QueuePlayerLoopUpdate();
    }
}
