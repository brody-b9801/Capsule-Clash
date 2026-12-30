using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class GradientShadingToggle
{
    private const string MenuPath = "Tools/Use Gradient Shading";
    private static readonly int UseGradientsID = Shader.PropertyToID("_UseGradients");
    private static List<Material> materials;

    [MenuItem(MenuPath)]
    private static void Toggle()
    {
        materials = FindMaterials();
        float value = GradientsOn() ? 0f : 1f;
        Undo.RecordObjects(materials.ToArray(), "Toggle Gradient Shading");
        foreach (Material material in materials)
        {
            material.SetFloat(UseGradientsID, value);
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssetIfDirty(material);
        }
    }

    [MenuItem(MenuPath, true)]
    private static bool UpdateCheckmark()
    {
        if (materials == null || materials.Any(material => material == null)) materials = FindMaterials();
        Menu.SetChecked(MenuPath, GradientsOn());
        return true;
    }

    private static bool GradientsOn() => materials.Any(material => material.GetFloat(UseGradientsID) > 0.5f);

    private static List<Material> FindMaterials() => AssetDatabase.FindAssets("t:Material", new[] { "Assets" })
        .Select(AssetDatabase.GUIDToAssetPath)
        .Where(path => path.EndsWith(".mat"))
        .Select(AssetDatabase.LoadAssetAtPath<Material>)
        .Where(material => material != null && material.HasProperty(UseGradientsID))
        .ToList();
}
