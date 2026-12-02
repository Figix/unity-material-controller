using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Store the configured materials in the imported prefab artifact so Unity's own
// preview renderer sees the same defaults even when it skips MonoBehaviour callbacks.
internal sealed class MaterialControllerThumbnails : AssetPostprocessor
{
    public override uint GetVersion() => 1;

    void OnPostprocessPrefab(GameObject root)
    {
        var generated = new Dictionary<(Renderer, int), Material>();
        foreach (var controller in root.GetComponentsInChildren<MaterialController>(true))
        {
            if (!controller.enabled) continue;
            foreach (var entry in controller.rendererEntries)
            {
                var renderer = entry.renderer;
                if (!entry.includeInControl || !renderer || !renderer.transform.IsChildOf(root.transform)) continue;
                var slots = renderer.sharedMaterials;
                bool changed = false;
                foreach (var slot in entry.materialSlots)
                {
                    int index = slot.materialIndex;
                    if ((uint)index >= slots.Length || !slots[index] || slot.properties.Count == 0) continue;
                    if (!generated.TryGetValue((renderer, index), out var material))
                    {
                        var source = slots[index];
                        string path = AssetDatabase.GetAssetPath(source);
                        if (!string.IsNullOrEmpty(path) && path != assetPath)
                            context.DependsOnArtifact(path);
                        material = new Material(source) { name = source.name };
                        generated.Add((renderer, index), material);
                        string key = SlotKey(root.transform, renderer, index);
                        context.AddObjectToAsset(key, material);
                    }
                    foreach (var property in slot.properties)
                        Apply(material, property);
                    slots[index] = material;
                    changed = true;
                }
                if (changed) renderer.sharedMaterials = slots;
            }
        }
    }

    static string SlotKey(Transform root, Renderer renderer, int slot)
    {
        string key = "MaterialController";
        for (var t = renderer.transform; t != root; t = t.parent)
            key += "_" + t.GetSiblingIndex();
        int component = System.Array.IndexOf(renderer.GetComponents<Renderer>(), renderer);
        return key + "_renderer" + component + "_slot" + slot;
    }

    internal static void Apply(Material material, MaterialController.PropertyData p)
    {
        string name = p.propertyName;
        if (string.IsNullOrEmpty(name) || !material.HasProperty(name)) return;
        switch (p.type)
        {
            case ShaderPropertyType.Color: material.SetColor(name, p.colorValue); break;
            case ShaderPropertyType.Vector: material.SetVector(name, p.vectorValue); break;
            case ShaderPropertyType.Int: material.SetInteger(name, p.intValue); break;
            case ShaderPropertyType.Float:
            case ShaderPropertyType.Range: material.SetFloat(name, p.floatValue); break;
            case ShaderPropertyType.Texture:
                if (p.textureValue) material.SetTexture(name, p.textureValue);
                material.SetTextureScale(name, p.textureScale);
                material.SetTextureOffset(name, p.textureOffset);
                break;
        }
    }
}
