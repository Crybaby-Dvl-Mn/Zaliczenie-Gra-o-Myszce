#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using System.Reflection;

namespace PSXShaderKit.Editor
{
    [InitializeOnLoad]
    public static class PSXSetupHelper
    {
        static PSXSetupHelper()
        {
            EditorApplication.delayCall += EnsureFeatureInRenderers;
        }

        [MenuItem("Tools/PSX Shader Kit/Add PSX Feature to Renderers", false, 1)]
        public static void EnsureFeatureInRenderers()
        {
            string[] guids = AssetDatabase.FindAssets("t:ScriptableRendererData");
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                ScriptableRendererData data = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(path);
                if (data == null) continue;

                bool hasFeature = false;
                foreach (var feature in data.rendererFeatures)
                {
                    if (feature is PSXRendererFeature)
                    {
                        hasFeature = true;
                        break;
                    }
                }

                if (!hasFeature)
                {
                    PSXRendererFeature newFeature = ScriptableObject.CreateInstance<PSXRendererFeature>();
                    newFeature.name = "PSXRendererFeature";
                    AssetDatabase.AddObjectToAsset(newFeature, data);
                    
                    // Add via reflection to invoke internal validation
                    FieldInfo featuresField = typeof(ScriptableRendererData).GetField("m_RendererFeatures", BindingFlags.NonPublic | BindingFlags.Instance);
                    if (featuresField != null)
                    {
                        var list = (System.Collections.Generic.List<ScriptableRendererFeature>)featuresField.GetValue(data);
                        list.Add(newFeature);
                        data.SetDirty();
                        EditorUtility.SetDirty(data);
                        AssetDatabase.SaveAssets();
                        Debug.Log($"[PSXShaderKit] Automatically added PSXRendererFeature to {data.name}");
                    }
                }
            }
        }
    }
}
#endif
