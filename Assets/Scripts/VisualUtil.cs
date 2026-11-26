using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Utilidades para construir geometría con primitivas y materiales de color,
/// compatibles con Built-in, URP y HDRP.
/// </summary>
public static class VisualUtil
{
    /// <summary>Capa (sin nombre) usada por los iconos del minimapa. La cámara principal no la dibuja.</summary>
    public const int MinimapLayer = 31;

    static readonly Dictionary<Color, Material> cache = new Dictionary<Color, Material>();

    public static Material CreateMaterial(Color color)
    {
        Shader s = null;
        if (GraphicsSettings.currentRenderPipeline != null)
        {
            s = Shader.Find("Universal Render Pipeline/Lit");
            if (s == null) s = Shader.Find("HDRP/Lit");
        }
        if (s == null) s = Shader.Find("Standard");
        if (s == null) s = Shader.Find("Sprites/Default");

        var m = new Material(s);
        SetColor(m, color);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.1f);
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.1f);
        return m;
    }

    /// <summary>Material compartido por color (evita crear uno por objeto).</summary>
    public static Material Shared(Color color)
    {
        if (!cache.TryGetValue(color, out var m) || m == null)
        {
            m = CreateMaterial(color);
            cache[color] = m;
        }
        return m;
    }

    public static void SetColor(Material m, Color c)
    {
        if (m == null) return;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Color")) m.SetColor("_Color", c);
    }

    /// <summary>Cambia el color de un renderer (crea una instancia de material propia).</summary>
    public static void SetColor(Renderer r, Color c)
    {
        if (r != null) SetColor(r.material, c);
    }

    public static GameObject CreatePrimitive(PrimitiveType type, string name, Vector3 localPos, Vector3 localScale,
                                             Material mat, Transform parent = null, bool keepCollider = false)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = localScale;

        var r = go.GetComponent<Renderer>();
        if (r != null && mat != null) r.sharedMaterial = mat;

        if (!keepCollider)
        {
            var c = go.GetComponent<Collider>();
            if (c != null)
            {
                if (Application.isPlaying) Object.Destroy(c);
                else Object.DestroyImmediate(c);
            }
        }
        return go;
    }

    public static GameObject CreatePrimitive(PrimitiveType type, string name, Vector3 localPos, Vector3 localScale,
                                             Color color, Transform parent = null, bool keepCollider = false)
    {
        return CreatePrimitive(type, name, localPos, localScale, Shared(color), parent, keepCollider);
    }

    public static void SetLayerRecursive(GameObject go, int layer)
    {
        go.layer = layer;
        foreach (Transform t in go.transform) SetLayerRecursive(t.gameObject, layer);
    }

    public static void StripShadows(GameObject go)
    {
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
    }
}
