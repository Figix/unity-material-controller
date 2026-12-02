using System;
using UnityEditor;
using UnityEngine;

public static class MaterialControllerIntegration
{
    public static event Action<MaterialController> Prepare;
    public static event Action<MaterialController> FullyBaked;
    public static event Func<Renderer, int, bool> Dynamic;
    public static event Func<MaterialController.PropertyData, SerializedProperty, bool> FloatDrawer;

    internal static void Before(MaterialController c) => Prepare?.Invoke(c);
    internal static void After(MaterialController c) => FullyBaked?.Invoke(c);
    internal static bool IsDynamic(Renderer renderer, int index)
    {
        if (Dynamic != null)
            foreach (Func<Renderer, int, bool> check in Dynamic.GetInvocationList())
                if (check(renderer, index)) return true;
        return false;
    }
    internal static bool Draw(MaterialController.PropertyData p, SerializedProperty value)
    {
        if (FloatDrawer != null)
            foreach (Func<MaterialController.PropertyData, SerializedProperty, bool> draw in FloatDrawer.GetInvocationList())
                if (draw(p, value)) return true;
        return false;
    }
}
