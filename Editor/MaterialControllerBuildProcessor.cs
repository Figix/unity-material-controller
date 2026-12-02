using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

internal sealed class MaterialControllerBuildProcessor : IProcessSceneWithReport
{
    public int callbackOrder => 100;

    public void OnProcessScene(Scene scene, BuildReport report)
    {
        if (report == null) return;
        var controllers = scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<MaterialController>(true))
            .Where(c => c.enabled).ToArray();
        var variants = new Dictionary<(Material, string), Material>();
        var claimed = new HashSet<(Renderer, int)>();
        var overlapping = new HashSet<(Renderer, int)>();
        foreach (var c in controllers)
            foreach (var entry in c.rendererEntries.Where(e => e.includeInControl))
                foreach (var slot in entry.materialSlots)
                    if (!claimed.Add((entry.renderer, slot.materialIndex)))
                        overlapping.Add((entry.renderer, slot.materialIndex));

        int fixedCount = 0;
        foreach (var c in controllers)
        {
            if (!c.rendererEntries.Any(e => e.includeInControl && e.materialSlots.Any(s => s.bakeOnBuild))) continue;
            MaterialControllerIntegration.Before(c);
            int baked = 0;
            foreach (var entry in c.rendererEntries)
            {
                if (!entry.includeInControl || !entry.renderer) continue;
                var renderer = entry.renderer;
                var materials = renderer.sharedMaterials;
                foreach (var slot in entry.materialSlots.ToArray())
                {
                    if (!slot.bakeOnBuild) continue;
                    int index = slot.materialIndex;
                    if ((uint)index >= materials.Length || !materials[index] ||
                        overlapping.Contains((renderer, index)) ||
                        MaterialControllerIntegration.IsDynamic(renderer, index))
                    {
                        Debug.LogWarning($"Kept runtime material control: {scene.name}/{entry.hierarchyPath}, slot {index}.", c);
                        continue;
                    }
                    Material source = materials[index];
                    var candidate = new Material(source) { name = source.name };
                    string originalState = EditorJsonUtility.ToJson(candidate);
                    foreach (var property in slot.properties)
                        MaterialControllerThumbnails.Apply(candidate, property);
                    // Compare serialized material values, including texture references and UV transforms.
                    string state = EditorJsonUtility.ToJson(candidate);
                    if (!variants.TryGetValue((source, state), out var result))
                    {
                        result = state == originalState ? source : candidate;
                        variants.Add((source, state), result);
                    }
                    if (result != candidate) Object.DestroyImmediate(candidate);
                    materials[index] = result;
                    renderer.sharedMaterials = materials;
                    renderer.SetPropertyBlock(null, index);
                    entry.materialSlots.Remove(slot); // Awake and external Apply calls skip this baked slot.
                    baked++;
                }
            }
            fixedCount += baked;
            if (baked > 0 && !c.rendererEntries.Any(e => e.includeInControl && e.materialSlots.Count > 0))
            {
                c.enabled = false;
                MaterialControllerIntegration.After(c);
            }
        }
        if (fixedCount > 0) Debug.Log($"MaterialController build: {scene.name}, {fixedCount} fixed slots, {variants.Count} distinct bindings.");
    }
}

