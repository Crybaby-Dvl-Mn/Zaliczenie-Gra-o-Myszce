using System.IO;
using UnityEngine;
using TMPro;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Laduje czcionke z folderu Assets/font/ (BlackChorola-Regular.ttf) jako TMP_FontAsset
/// i automatycznie aplikuje ja do wszystkich elementow TextMeshProUGUI w grze.
/// </summary>
public class GameFontProvider : MonoBehaviour
{
    private const string ResourcesFontName = "BlackChorola-Regular SDF";
    private const string TtfAssetPath = "Assets/font/BlackChorola-Regular.ttf";
    private const string SavedSdfPath = "Assets/Resources/BlackChorola-Regular SDF.asset";

    private static TMP_FontAsset cachedFont;
    private static GameFontProvider instance;
    private float rescanTimer = 0f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        EnsureFontLoaded();
        if (instance == null)
        {
            GameObject go = new GameObject("GameFontProvider");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<GameFontProvider>();
        }
        ApplyToAllActive();
    }

    public static TMP_FontAsset EnsureFontLoaded()
    {
        if (cachedFont != null) return cachedFont;

        cachedFont = Resources.Load<TMP_FontAsset>(ResourcesFontName);

#if UNITY_EDITOR
        if (cachedFont == null)
        {
            cachedFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(SavedSdfPath);
        }

        if (cachedFont == null)
        {
            Font ttf = AssetDatabase.LoadAssetAtPath<Font>(TtfAssetPath);
            if (ttf != null)
            {
                cachedFont = TMP_FontAsset.CreateFontAsset(ttf);
                if (cachedFont != null)
                {
                    cachedFont.name = ResourcesFontName;
                    if (!AssetDatabase.IsValidFolder("Assets/Resources"))
                        AssetDatabase.CreateFolder("Assets", "Resources");

                    AssetDatabase.CreateAsset(cachedFont, SavedSdfPath);
                    if (cachedFont.atlasTexture != null)
                    {
                        cachedFont.atlasTexture.name = $"{ResourcesFontName} Atlas";
                        AssetDatabase.AddObjectToAsset(cachedFont.atlasTexture, cachedFont);
                    }
                    if (cachedFont.material != null)
                    {
                        cachedFont.material.name = $"{ResourcesFontName} Material";
                        AssetDatabase.AddObjectToAsset(cachedFont.material, cachedFont);
                    }
                    AssetDatabase.SaveAssets();
                }
            }
        }
#endif
        return cachedFont;
    }

    public static void ApplyTo(Transform root)
    {
        if (root == null) return;
        TMP_FontAsset font = EnsureFontLoaded();
        if (font == null) return;

        TextMeshProUGUI[] texts = root.GetComponentsInChildren<TextMeshProUGUI>(true);
        for (int i = 0; i < texts.Length; i++)
        {
            if (texts[i] != null && texts[i].font != font)
                texts[i].font = font;
        }
    }

    public static void ApplyToAllActive()
    {
        TMP_FontAsset font = EnsureFontLoaded();
        if (font == null) return;

        TextMeshProUGUI[] texts = FindObjectsByType<TextMeshProUGUI>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < texts.Length; i++)
        {
            if (texts[i] != null && texts[i].font != font)
                texts[i].font = font;
        }
    }

    private void Update()
    {
        rescanTimer -= Time.unscaledDeltaTime;
        if (rescanTimer <= 0f)
        {
            rescanTimer = 0.6f;
            ApplyToAllActive();
        }
    }
}
