using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

#if UNITY_EDITOR
using UnityEditor;
#endif


/// <summary>
/// Drives per-property values on the material(s) of this GameObject and all of its
/// children, via MaterialPropertyBlock, without instancing the material itself.
/// Renderers are found automatically and organized by their hierarchy path relative
/// to this GameObject, so scattered child renderers can still be identified and controlled.
///
/// NOTE ON BATCHING: any renderer this controller writes a MaterialPropertyBlock to is
/// excluded from the SRP Batcher, regardless of the values used. Use "includeInControl"
/// to limit actual control (and therefore the batching cost) to only the renderers that
/// truly need per-instance values; renderers you leave out are still discovered/listed,
/// but never touched by Apply().
/// </summary>
[ExecuteAlways]
public class MaterialController : MonoBehaviour
{
    [Serializable]
    public class PropertyData
    {
        public string propertyName;
        public string displayName;

        public ShaderPropertyType type;

        public float min;
        public float max;

        public bool isHDR;

        public float floatValue;
        public int intValue;
        public Color colorValue = Color.white;
        public Vector4 vectorValue;
        public Texture textureValue;

        // Texture properties implicitly carry a "_ST" (tiling/offset) vector.
        public Vector2 textureScale = Vector2.one;
        public Vector2 textureOffset = Vector2.zero;
    }


    [Serializable]
    public class MaterialSlot
    {
        public int materialIndex;
        public string materialName;
        [Tooltip("Bake this slot's scene values into its material when building the player.")]
        public bool bakeOnBuild;

        public List<PropertyData> properties = new();
    }


    [Serializable]
    public class RendererEntry
    {
        public Renderer renderer;

        // Path relative to the GameObject holding this controller, e.g. "Body/Arm/Hand".
        // Used both for display and as the lookup key from external code.
        public string hierarchyPath;

        // If false, this renderer is listed/found but Apply() will skip it entirely,
        // leaving it free to participate in SRP batching.
        public bool includeInControl = false;

        public List<MaterialSlot> materialSlots = new();
    }


    public List<RendererEntry> rendererEntries = new();


    MaterialPropertyBlock block;

    // "hierarchyPath|materialIndex|propertyName" -> PropertyData
    Dictionary<string, PropertyData> propertyLookup;

    // propertyName -> list of PropertyData sharing that name across renderers/materials,
    // used for the convenience overload that omits hierarchyPath.
    Dictionary<string, List<PropertyData>> propertyByName;


    void OnEnable()
    {
        Initialize();

        if (rendererEntries.Count == 0)
            RefreshProperties();

        Apply();
    }


    void OnValidate()
    {
        Initialize();

        if (rendererEntries.Count > 0)
            Apply();
    }


    void Awake()
    {
        Initialize();
        Apply();
    }



    void Initialize()
    {
        if (block == null)
            block = new MaterialPropertyBlock();
    }



    public void RefreshProperties()
    {
        Initialize();

        // Preserve include/exclude choices across a refresh, keyed by hierarchy path.
        var previousInclude = rendererEntries.ToDictionary(e => e.hierarchyPath, e => e.includeInControl);

        var fixedSlots = new HashSet<(Renderer, int)>(
            rendererEntries.SelectMany(e => e.materialSlots.Where(s => s.bakeOnBuild)
                .Select(s => (e.renderer, s.materialIndex))));
        rendererEntries.Clear();
        propertyLookup = null;
        propertyByName = null;


        Renderer[] renderers = GetComponentsInChildren<Renderer>(true);

        foreach (var renderer in renderers)
        {
            Material[] mats = renderer.sharedMaterials;

            if (mats == null || mats.Length == 0)
                continue;


            RendererEntry entry = new RendererEntry();
            entry.renderer = renderer;
            entry.hierarchyPath = BuildHierarchyPath(transform, renderer.transform);

            if (previousInclude.TryGetValue(entry.hierarchyPath, out bool wasIncluded))
                entry.includeInControl = wasIncluded;


            for (int matIndex = 0; matIndex < mats.Length; matIndex++)
            {
                Material mat = mats[matIndex];

                if (mat == null)
                    continue;


                MaterialSlot slot = new MaterialSlot();
                slot.materialIndex = matIndex;
                slot.bakeOnBuild = fixedSlots.Contains((renderer, matIndex));
                slot.materialName = mat.name;


                Shader shader = mat.shader;
                int count = shader.GetPropertyCount();


                for (int i = 0; i < count; i++)
                {
                    if (IsInternalProperty(shader, i))
                        continue;


                    string name = shader.GetPropertyName(i);
                    ShaderPropertyType type = shader.GetPropertyType(i);
                    ShaderPropertyFlags flags = shader.GetPropertyFlags(i);


                    PropertyData data = new PropertyData();

                    data.propertyName = name;
                    data.displayName = shader.GetPropertyDescription(i);
                    data.type = type;
                    data.isHDR = (flags & ShaderPropertyFlags.HDR) != 0;


                    switch (type)
                    {
                        case ShaderPropertyType.Color:

                            data.colorValue = mat.GetColor(name);

                            break;



                        case ShaderPropertyType.Vector:

                            data.vectorValue = mat.GetVector(name);

                            break;



                        case ShaderPropertyType.Float:

                            data.floatValue = mat.GetFloat(name);

                            break;



                        case ShaderPropertyType.Range:

                            Vector2 range = shader.GetPropertyRangeLimits(i);

                            data.min = range.x;
                            data.max = range.y;

                            data.floatValue = mat.GetFloat(name);

                            break;



                        case ShaderPropertyType.Int:

                            data.intValue = mat.GetInt(name);

                            break;



                        case ShaderPropertyType.Texture:

                            data.textureValue = mat.GetTexture(name);
                            data.textureScale = mat.GetTextureScale(name);
                            data.textureOffset = mat.GetTextureOffset(name);

                            break;
                    }


                    slot.properties.Add(data);
                }


                entry.materialSlots.Add(slot);
            }


            if (entry.materialSlots.Count > 0)
                rendererEntries.Add(entry);
        }


#if UNITY_EDITOR

        EditorUtility.SetDirty(this);

#endif
    }



    public void Apply()
    {
        Initialize();


        foreach (var entry in rendererEntries)
        {
            if (!entry.includeInControl)
                continue;

            if (entry.renderer == null)
                continue;


            foreach (var slot in entry.materialSlots)
            {
                entry.renderer.GetPropertyBlock(block, slot.materialIndex);


                foreach (var p in slot.properties)
                {
                    switch (p.type)
                    {

                        case ShaderPropertyType.Color:

                            block.SetColor(p.propertyName, p.colorValue);

                            break;



                        case ShaderPropertyType.Vector:

                            block.SetVector(p.propertyName, p.vectorValue);

                            break;



                        case ShaderPropertyType.Float:

                        case ShaderPropertyType.Range:

                            block.SetFloat(p.propertyName, p.floatValue);

                            break;



                        case ShaderPropertyType.Int:

                            block.SetInt(p.propertyName, p.intValue);

                            break;



                        case ShaderPropertyType.Texture:

                            if (p.textureValue != null)
                            {
                                block.SetTexture(p.propertyName, p.textureValue);
                            }

                            // MaterialPropertyBlock has no SetTextureScale/SetTextureOffset.
                            // Tiling/offset is driven by convention via "<name>_ST" (xy = tiling, zw = offset),
                            // which shaders read through the TRANSFORM_TEX macro.
                            block.SetVector(
                                p.propertyName + "_ST",
                                new Vector4(
                                    p.textureScale.x,
                                    p.textureScale.y,
                                    p.textureOffset.x,
                                    p.textureOffset.y));

                            break;
                    }
                }


                entry.renderer.SetPropertyBlock(block, slot.materialIndex);
            }
        }
    }



    /// <summary>
    /// Filters out properties that shouldn't be user-controlled:
    /// - Explicitly hidden by the shader author ([HideInInspector])
    /// - Managed automatically by the renderer itself ([PerRendererData], e.g. _MainTex on Sprites/Default)
    /// - Unity's internal "unity_"-prefixed built-ins
    /// - _Color, since most renderers already expose a base tint elsewhere
    /// This is flag-driven rather than name-guessing, so it generalizes across custom shaders.
    /// </summary>
    bool IsInternalProperty(Shader shader, int index)
    {
        string name = shader.GetPropertyName(index);

        if (string.IsNullOrEmpty(name))
            return true;

        if (name == "_Color")
            return true;

        if (name.StartsWith("unity_"))
            return true;

        ShaderPropertyFlags flags = shader.GetPropertyFlags(index);

        if ((flags & ShaderPropertyFlags.HideInInspector) != 0)
            return true;

        if ((flags & ShaderPropertyFlags.PerRendererData) != 0)
            return true;

        return false;
    }



    static string BuildHierarchyPath(Transform root, Transform target)
    {
        if (target == root)
            return root.name;

        var segments = new List<string>();
        var t = target;

        while (t != null && t != root)
        {
            segments.Add(t.name);
            t = t.parent;
        }

        segments.Reverse();

        return string.Join("/", segments);
    }



    /// <summary>All hierarchy paths currently discovered, for building UI or external lookups.</summary>
    public IEnumerable<string> GetRendererPaths() => rendererEntries.Select(e => e.hierarchyPath);



    // ---------------------------------------------------------------
    // External access API
    // ---------------------------------------------------------------

    void BuildLookupsIfNeeded()
    {
        int totalProps = rendererEntries.Sum(e => e.materialSlots.Sum(s => s.properties.Count));

        if (propertyLookup != null && propertyLookup.Count == totalProps)
            return;

        propertyLookup = new Dictionary<string, PropertyData>();
        propertyByName = new Dictionary<string, List<PropertyData>>();

        foreach (var entry in rendererEntries)
        {
            foreach (var slot in entry.materialSlots)
            {
                foreach (var p in slot.properties)
                {
                    string key = $"{entry.hierarchyPath}|{slot.materialIndex}|{p.propertyName}";
                    propertyLookup[key] = p;

                    if (!propertyByName.TryGetValue(p.propertyName, out var list))
                    {
                        list = new List<PropertyData>();
                        propertyByName[p.propertyName] = list;
                    }

                    list.Add(p);
                }
            }
        }
    }


    /// <summary>
    /// Looks up a property. If hierarchyPath is null, matches the first renderer (in
    /// discovery order) that has a property with this name on the given material index.
    /// Pass hierarchyPath (see GetRendererPaths()) to disambiguate when multiple
    /// renderers share a property name.
    /// </summary>
    public bool TryGetProperty(string propertyName, out PropertyData data, string hierarchyPath = null, int materialIndex = 0)
    {
        BuildLookupsIfNeeded();

        if (hierarchyPath != null)
        {
            string key = $"{hierarchyPath}|{materialIndex}|{propertyName}";
            return propertyLookup.TryGetValue(key, out data);
        }

        if (propertyByName.TryGetValue(propertyName, out var list) && list.Count > 0)
        {
            data = list[0];
            return true;
        }

        data = null;
        return false;
    }


    public void SetFloat(string propertyName, float value, string hierarchyPath = null, int materialIndex = 0, bool applyNow = true)
    {
        if (TryGetProperty(propertyName, out var p, hierarchyPath, materialIndex) &&
            (p.type == ShaderPropertyType.Float || p.type == ShaderPropertyType.Range))
        {
            p.floatValue = value;

            if (applyNow)
                Apply();
        }
    }


    public void SetInt(string propertyName, int value, string hierarchyPath = null, int materialIndex = 0, bool applyNow = true)
    {
        if (TryGetProperty(propertyName, out var p, hierarchyPath, materialIndex) && p.type == ShaderPropertyType.Int)
        {
            p.intValue = value;

            if (applyNow)
                Apply();
        }
    }


    public void SetColor(string propertyName, Color value, string hierarchyPath = null, int materialIndex = 0, bool applyNow = true)
    {
        if (TryGetProperty(propertyName, out var p, hierarchyPath, materialIndex) && p.type == ShaderPropertyType.Color)
        {
            p.colorValue = value;

            if (applyNow)
                Apply();
        }
    }


    public void SetVector(string propertyName, Vector4 value, string hierarchyPath = null, int materialIndex = 0, bool applyNow = true)
    {
        if (TryGetProperty(propertyName, out var p, hierarchyPath, materialIndex) && p.type == ShaderPropertyType.Vector)
        {
            p.vectorValue = value;

            if (applyNow)
                Apply();
        }
    }


    public void SetTexture(string propertyName, Texture value, string hierarchyPath = null, int materialIndex = 0, bool applyNow = true)
    {
        if (TryGetProperty(propertyName, out var p, hierarchyPath, materialIndex) && p.type == ShaderPropertyType.Texture)
        {
            p.textureValue = value;

            if (applyNow)
                Apply();
        }
    }


    public void SetTextureScaleOffset(string propertyName, Vector2 scale, Vector2 offset, string hierarchyPath = null, int materialIndex = 0, bool applyNow = true)
    {
        if (TryGetProperty(propertyName, out var p, hierarchyPath, materialIndex) && p.type == ShaderPropertyType.Texture)
        {
            p.textureScale = scale;
            p.textureOffset = offset;

            if (applyNow)
                Apply();
        }
    }
}