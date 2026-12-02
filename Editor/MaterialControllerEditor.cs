using UnityEditor;
using UnityEngine;
using System.Linq;
using System.Collections.Generic;

[CustomEditor(typeof(MaterialController))]
public class MaterialControllerEditor : Editor
{
    MaterialController controller;

    string search = "";

    // key: hierarchyPath -> expanded state, key: "hierarchyPath::materialIndex" for material sub-foldouts.
    Dictionary<string, bool> foldoutStates = new();

    void OnEnable()
    {
        controller = target as MaterialController;

        // Play 모드 진입 시 도메인 리로드 타이밍에 따라
        // target이 아직 연결되지 않은 상태로 OnEnable이 호출될 수 있음.
        // 이 경우는 무해하므로 에러 로그 없이 조용히 리턴.
        if (controller == null)
        {
            return;
        }

        Undo.undoRedoPerformed += OnUndoRedo;

        if (controller.rendererEntries.Count == 0)
        {
            controller.RefreshProperties();
        }
    }

    void OnDisable() => Undo.undoRedoPerformed -= OnUndoRedo;

    void OnUndoRedo()
    {
        if (controller == null) return;
        controller.Apply();
        Repaint();
    }

    public override void OnInspectorGUI()
    {
        controller = target as MaterialController;

        if (controller == null)
            return;

        serializedObject.Update();

        DrawControllerHeader();

        GUILayout.Space(10);

        DrawSearch();

        GUILayout.Space(5);

        DrawRendererEntries();

        if (serializedObject.ApplyModifiedProperties())
            controller.Apply();
    }

    void DrawControllerHeader()
    {

        EditorGUILayout.BeginHorizontal();

        if (GUILayout.Button("Refresh (Self + Children)"))
        {
            Undo.RecordObject(
                controller,
                "Refresh Shader");

            controller.RefreshProperties();

            controller.Apply();

            PrefabUtility.RecordPrefabInstancePropertyModifications(controller);
            serializedObject.Update();
        }

        if (GUILayout.Button("Apply"))
        {
            controller.Apply();
        }

        EditorGUILayout.EndHorizontal();

        GUILayout.Space(5);

        int total = controller.rendererEntries.Count;
        int included = controller.rendererEntries.Count(e => e.includeInControl);

        EditorGUILayout.HelpBox(
            total == 0
                ? "No renderers found under this GameObject."
                : $"{total} renderer(s) found, {included} controlled (writing MaterialPropertyBlock).\n" +
                  "Renderers left unchecked below are still listed but never touched by Apply(), " +
                  "so they remain eligible for SRP batching.",
            total == 0 ? MessageType.Warning : MessageType.Info);
    }

    void DrawSearch()
    {

        search =
            EditorGUILayout.TextField(
                "Search",
                search);

    }

    void DrawRendererEntries()
    {

        if (controller.rendererEntries == null)
            return;

        var entries = serializedObject.FindProperty("rendererEntries");
        for (int i = 0; i < entries.arraySize; i++)
        {

            var entry = controller.rendererEntries[i];
            var entryData = entries.GetArrayElementAtIndex(i);
            bool hasMatch = string.IsNullOrEmpty(search) ||
                entry.hierarchyPath.ToLower().Contains(search.ToLower()) ||
                entry.materialSlots.Any(s => s.properties.Any(p =>
                    p.propertyName.ToLower().Contains(search.ToLower())));

            if (!hasMatch)
                continue;

            string entryKey = entry.hierarchyPath;

            if (!foldoutStates.TryGetValue(entryKey, out bool expanded))
                expanded = true;

            EditorGUILayout.BeginHorizontal();

            expanded = EditorGUILayout.Foldout(expanded, entry.hierarchyPath, true);

            var included = entryData.FindPropertyRelative("includeInControl");
            EditorGUI.BeginChangeCheck();
            bool enableControl = GUILayout.Toggle(included.boolValue, "Control", GUILayout.Width(65));
            if (EditorGUI.EndChangeCheck())
                included.boolValue = enableControl;
            EditorGUILayout.EndHorizontal();

            foldoutStates[entryKey] = expanded;

            if (!expanded)
                continue;

            EditorGUI.indentLevel++;

            if (!included.boolValue)
            {
                EditorGUILayout.HelpBox("Not controlled — values shown are read-only reference.", MessageType.None);
            }

            EditorGUI.BeginDisabledGroup(!included.boolValue);

            for (int j = 0; j < entry.materialSlots.Count; j++)
            {
                var slot = entry.materialSlots[j];
                var slotData = entryData.FindPropertyRelative("materialSlots").GetArrayElementAtIndex(j);
                var properties = slotData.FindPropertyRelative("properties");
                bool slotMatch = string.IsNullOrEmpty(search) ||
                    entry.hierarchyPath.ToLower().Contains(search.ToLower()) ||
                    slot.properties.Any(p => p.propertyName.ToLower().Contains(search.ToLower()));

                if (!slotMatch)
                    continue;

                string slotKey = $"{entryKey}::{slot.materialIndex}";

                bool drawSlotHeader = entry.materialSlots.Count > 1;
                bool slotExpanded = true;

                if (drawSlotHeader)
                {
                    if (!foldoutStates.TryGetValue(slotKey, out slotExpanded))
                        slotExpanded = true;

                    slotExpanded = EditorGUILayout.Foldout(
                        slotExpanded,
                        $"[{slot.materialIndex}] {slot.materialName}",
                        true);

                    foldoutStates[slotKey] = slotExpanded;
                }

                if (!slotExpanded)
                    continue;

                if (drawSlotHeader)
                    EditorGUI.indentLevel++;

                EditorGUILayout.PropertyField(slotData.FindPropertyRelative("bakeOnBuild"),
                    new GUIContent("빌드 시 고정", "씬의 최종값으로 머티리얼을 준비합니다. 플레이 중 변경할 슬롯은 해제하세요."));

                for (int k = 0; k < slot.properties.Count; k++)
                {
                    var property = slot.properties[k];
                    if (!string.IsNullOrEmpty(search))
                    {
                        if (!property.propertyName.ToLower().Contains(search.ToLower()) &&
                            !entry.hierarchyPath.ToLower().Contains(search.ToLower()))
                            continue;
                    }

                    DrawProperty(property, properties.GetArrayElementAtIndex(k));
                }

                if (drawSlotHeader)
                    EditorGUI.indentLevel--;
            }

            EditorGUI.EndDisabledGroup();

            EditorGUI.indentLevel--;

            GUILayout.Space(6);
        }

    }



    void DrawProperty(MaterialController.PropertyData property, SerializedProperty data)
    {
        var label = new GUIContent(property.displayName);
        switch (property.type)
        {
            case UnityEngine.Rendering.ShaderPropertyType.Float:
                var number = data.FindPropertyRelative("floatValue");
                if (!MaterialControllerIntegration.Draw(property, number))
                    EditorGUILayout.PropertyField(number, label);
                break;
            case UnityEngine.Rendering.ShaderPropertyType.Range:
                EditorGUILayout.Slider(data.FindPropertyRelative("floatValue"), property.min, property.max, label);
                break;
            case UnityEngine.Rendering.ShaderPropertyType.Color:
                var color = data.FindPropertyRelative("colorValue");
                EditorGUI.BeginChangeCheck();
                Color selectedColor = EditorGUILayout.ColorField(label, color.colorValue, true, true, property.isHDR);
                if (EditorGUI.EndChangeCheck())
                    color.colorValue = selectedColor;
                break;
            case UnityEngine.Rendering.ShaderPropertyType.Vector:
                EditorGUILayout.PropertyField(data.FindPropertyRelative("vectorValue"), label);
                break;
            case UnityEngine.Rendering.ShaderPropertyType.Int:
                EditorGUILayout.PropertyField(data.FindPropertyRelative("intValue"), label);
                break;
            case UnityEngine.Rendering.ShaderPropertyType.Texture:
                var texture = data.FindPropertyRelative("textureValue");
                EditorGUI.BeginChangeCheck();
                var selectedTexture = EditorGUILayout.ObjectField(label, texture.objectReferenceValue, typeof(Texture), false);
                if (EditorGUI.EndChangeCheck())
                    texture.objectReferenceValue = selectedTexture;
                EditorGUI.indentLevel++;
                EditorGUILayout.PropertyField(data.FindPropertyRelative("textureScale"), new GUIContent("Tiling"));
                EditorGUILayout.PropertyField(data.FindPropertyRelative("textureOffset"), new GUIContent("Offset"));
                EditorGUI.indentLevel--;
                break;
        }
    }
}
