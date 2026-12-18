using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Dekoruje wejscia oraz sciany SafeRoomu:
/// - Tworzy zawalona wyrwe z kamiennych blokow i przekrzywionej belki nad przejsciem (bez blokowania gracza).
/// - Naklada krwawy symbol (SafeRoom_BloodSigil) nad wejsciami od zewnatrz (z lekkim czerwonym glowem)
///   oraz na wewnetrznych scianach SafeRoomu (zaschnieta krew).
/// </summary>
public static class SafeRoomDecorator
{
    private static Material exteriorSigilMat;
    private static Material interiorSigilMat;
    private static Material rubbleStoneMat;
    private static Material brokenWoodMat;
    private static Texture2D stoneNoiseTex;
    private static Texture2D woodGrainTex;

    public static void DecorateSafeRoom(GameObject roomObj, float roomSize = 19.0f, float wallThickness = 0.4f, float doorHeight = 1.5f)
    {
        if (roomObj == null) return;
        if (roomObj.transform.Find("SafeRoom_Decorations") != null) return;

        GameObject root = new GameObject("SafeRoom_Decorations");
        root.transform.SetParent(roomObj.transform, false);

        float halfRoom = roomSize * 0.5f;
        float halfWall = wallThickness * 0.5f;

        // 1. Zawalona wyrwa z gruzu + przekrzywiona belka oraz krwawy znak na zewnatrz (N i S)
        BuildCollapsedEntrance(root.transform, "North", new Vector3(0f, 0f, halfRoom), 0f, halfWall, doorHeight, 1f);
        BuildCollapsedEntrance(root.transform, "South", new Vector3(0f, 0f, -halfRoom), 180f, halfWall, doorHeight, -1f);

        // 2. Krwawe symbole wewnatrz SafeRoomu na bocznych pelnych scianach (E i W, z boku od notatki)
        Material intMat = GetInteriorSigilMaterial();
        if (intMat != null)
        {
            CreateSigilQuad(root.transform, "InteriorSigil_East",
                new Vector3(halfRoom - halfWall - 0.03f, 2.35f, -3.6f),
                Quaternion.Euler(0f, 90f, 0f),
                1.55f, intMat);

            CreateSigilQuad(root.transform, "InteriorSigil_West",
                new Vector3(-(halfRoom - halfWall - 0.03f), 2.35f, 3.6f),
                Quaternion.Euler(0f, -90f, 0f),
                1.55f, intMat);
        }
    }

    private static void BuildCollapsedEntrance(Transform parent, string dirName, Vector3 wallCenterPos, float yRot,
        float halfWall, float doorHeight, float seedSign)
    {
        GameObject group = new GameObject($"CollapsedEntrance_{dirName}");
        group.transform.SetParent(parent, false);
        group.transform.localPosition = wallCenterPos;
        group.transform.localRotation = Quaternion.Euler(0f, yRot, 0f);

        Material stoneMat = GetRubbleStoneMaterial();
        Material woodMat = GetBrokenWoodMaterial();

        // Przekrzywiona drewniana belka opadajaca nad przejsciem (zostawia ~1.35m czystego przeswitu na kucaka)
        CreateDecorativeCube(group.transform, "BrokenTimberBeam",
            new Vector3(0.08f * seedSign, doorHeight + 0.08f, 0f),
            new Vector3(4.15f, 0.30f, 0.56f),
            Quaternion.Euler(0f, 2.5f * seedSign, -4.5f * seedSign),
            woodMat);

        // Nieregularne bloki kamiennego gruzu na krawedziach otworu (tworza poszarpana wyrwe)
        Vector3[] blockPos =
        {
            new Vector3(-1.72f, 0.42f, 0.06f),
            new Vector3(-1.62f, 1.02f, -0.05f),
            new Vector3(-1.18f, doorHeight - 0.06f, 0.08f),
            new Vector3(1.70f, 0.38f, -0.06f),
            new Vector3(1.58f, 0.98f, 0.05f),
            new Vector3(1.16f, doorHeight - 0.04f, -0.07f),
            new Vector3(-0.35f, doorHeight + 0.24f, 0.04f),
            new Vector3(0.48f, doorHeight + 0.22f, -0.05f),
            // Drobny gruz na podlodze po bokach wejscia
            new Vector3(-1.68f, 0.14f, 0.45f),
            new Vector3(1.64f, 0.12f, 0.42f),
            new Vector3(-1.60f, 0.13f, -0.44f),
            new Vector3(1.72f, 0.15f, -0.40f)
        };

        Vector3[] blockScale =
        {
            new Vector3(0.68f, 0.62f, 0.62f),
            new Vector3(0.62f, 0.54f, 0.56f),
            new Vector3(0.75f, 0.36f, 0.54f),
            new Vector3(0.70f, 0.58f, 0.60f),
            new Vector3(0.60f, 0.52f, 0.55f),
            new Vector3(0.74f, 0.34f, 0.54f),
            new Vector3(0.95f, 0.34f, 0.52f),
            new Vector3(0.88f, 0.32f, 0.52f),
            new Vector3(0.44f, 0.26f, 0.42f),
            new Vector3(0.38f, 0.22f, 0.36f),
            new Vector3(0.42f, 0.24f, 0.38f),
            new Vector3(0.46f, 0.28f, 0.40f)
        };

        Vector3[] blockEuler =
        {
            new Vector3(8f, 18f, -14f),
            new Vector3(-10f, -12f, 16f),
            new Vector3(6f, 8f, -12f),
            new Vector3(-9f, -20f, 12f),
            new Vector3(11f, 15f, -18f),
            new Vector3(-5f, -10f, 14f),
            new Vector3(4f, 6f, -6f),
            new Vector3(-6f, -8f, 8f),
            new Vector3(12f, 34f, -10f),
            new Vector3(-8f, -28f, 14f),
            new Vector3(10f, 22f, 8f),
            new Vector3(-12f, -38f, -12f)
        };

        for (int i = 0; i < blockPos.Length; i++)
        {
            CreateDecorativeCube(group.transform, $"RubbleBlock_{i + 1}",
                blockPos[i], blockScale[i], Quaternion.Euler(blockEuler[i]), stoneMat);
        }

        // Krwawy symbol na zewnetrznej scianie nad wejsciem (lekki czerwony glow widoczny w mroku)
        Material extMat = GetExteriorSigilMaterial();
        if (extMat != null)
        {
            // W lokalnym ukladzie sciany +Z to kierunek na zewnatrz pokoju
            CreateSigilQuad(group.transform, $"ExteriorSigil_{dirName}",
                new Vector3(0f, doorHeight + 1.15f, halfWall + 0.03f),
                Quaternion.Euler(0f, 180f, 0f),
                1.35f, extMat);
        }
    }

    private static void CreateDecorativeCube(Transform parent, string objName, Vector3 localPos, Vector3 localScale, Quaternion localRot, Material mat)
    {
        GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obj.name = objName;
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = localPos;
        obj.transform.localRotation = localRot;
        obj.transform.localScale = localScale;

        Collider col = obj.GetComponent<Collider>();
        if (col != null) Object.DestroyImmediate(col);

        MeshRenderer mr = obj.GetComponent<MeshRenderer>();
        if (mr != null && mat != null)
            mr.sharedMaterial = mat;
    }

    private static void CreateSigilQuad(Transform parent, string objName, Vector3 localPos, Quaternion localRot, float size, Material mat)
    {
        GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = objName;
        quad.transform.SetParent(parent, false);
        quad.transform.localPosition = localPos;
        quad.transform.localRotation = localRot;
        quad.transform.localScale = new Vector3(size, size, 1f);

        Collider col = quad.GetComponent<Collider>();
        if (col != null) Object.DestroyImmediate(col);

        MeshRenderer mr = quad.GetComponent<MeshRenderer>();
        if (mr != null)
        {
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }
    }

    private static Texture2D LoadSigilTexture()
    {
        Texture2D tex = Resources.Load<Texture2D>("SafeRoom_BloodSigil");
#if UNITY_EDITOR
        if (tex == null)
        {
            tex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/SafeRoom_BloodSigil.png");
        }
#endif
        return tex;
    }

    private static Material GetExteriorSigilMaterial()
    {
        if (exteriorSigilMat != null) return exteriorSigilMat;
        Texture2D tex = LoadSigilTexture();
        if (tex == null) return null;

        exteriorSigilMat = CreateBloodSigilMaterial(tex,
            new Color(0.55f, 0.03f, 0.03f, 0.94f),
            new Color(0.85f, 0.06f, 0.06f, 1f) * 1.15f);
        return exteriorSigilMat;
    }

    private static Material GetInteriorSigilMaterial()
    {
        if (interiorSigilMat != null) return interiorSigilMat;
        Texture2D tex = LoadSigilTexture();
        if (tex == null) return null;

        interiorSigilMat = CreateBloodSigilMaterial(tex,
            new Color(0.28f, 0.015f, 0.015f, 0.88f),
            new Color(0.08f, 0.005f, 0.005f, 1f));
        return interiorSigilMat;
    }

    private static Material CreateBloodSigilMaterial(Texture2D tex, Color baseColor, Color emissionColor)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");

        Material mat = new Material(shader);
        mat.mainTexture = tex;
        mat.color = baseColor;
        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
        if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.EnableKeyword("_EMISSION");
        if (mat.HasProperty("_EmissionMap")) mat.SetTexture("_EmissionMap", tex);
        if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emissionColor);
        mat.renderQueue = 3000;
        return mat;
    }

    private static Material GetRubbleStoneMaterial()
    {
        if (rubbleStoneMat != null) return rubbleStoneMat;
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        rubbleStoneMat = new Material(shader);
        Texture2D tex = GetStoneNoiseTexture();
        Color col = new Color(0.32f, 0.32f, 0.34f, 1f);
        rubbleStoneMat.mainTexture = tex;
        rubbleStoneMat.color = col;
        if (rubbleStoneMat.HasProperty("_BaseMap")) rubbleStoneMat.SetTexture("_BaseMap", tex);
        if (rubbleStoneMat.HasProperty("_BaseColor")) rubbleStoneMat.SetColor("_BaseColor", col);
        if (rubbleStoneMat.HasProperty("_Smoothness")) rubbleStoneMat.SetFloat("_Smoothness", 0.15f);
        return rubbleStoneMat;
    }

    private static Material GetBrokenWoodMaterial()
    {
        if (brokenWoodMat != null) return brokenWoodMat;
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        brokenWoodMat = new Material(shader);
        Texture2D tex = GetWoodGrainTexture();
        Color col = new Color(0.34f, 0.21f, 0.12f, 1f);
        brokenWoodMat.mainTexture = tex;
        brokenWoodMat.color = col;
        if (brokenWoodMat.HasProperty("_BaseMap")) brokenWoodMat.SetTexture("_BaseMap", tex);
        if (brokenWoodMat.HasProperty("_BaseColor")) brokenWoodMat.SetColor("_BaseColor", col);
        if (brokenWoodMat.HasProperty("_Smoothness")) brokenWoodMat.SetFloat("_Smoothness", 0.12f);
        return brokenWoodMat;
    }

    private static Texture2D GetStoneNoiseTexture()
    {
        if (stoneNoiseTex != null) return stoneNoiseTex;
        const int sz = 128;
        stoneNoiseTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        for (int y = 0; y < sz; y++)
        {
            for (int x = 0; x < sz; x++)
            {
                float n1 = Mathf.PerlinNoise(x * 0.08f, y * 0.08f);
                float n2 = Mathf.PerlinNoise(x * 0.24f + 5.1f, y * 0.24f + 2.3f);
                float v = Mathf.Clamp01(0.45f + n1 * 0.35f + n2 * 0.20f);
                stoneNoiseTex.SetPixel(x, y, new Color(v, v, v * 1.03f, 1f));
            }
        }
        stoneNoiseTex.Apply();
        return stoneNoiseTex;
    }

    private static Texture2D GetWoodGrainTexture()
    {
        if (woodGrainTex != null) return woodGrainTex;
        const int sz = 128;
        woodGrainTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        for (int y = 0; y < sz; y++)
        {
            for (int x = 0; x < sz; x++)
            {
                float grain = Mathf.PerlinNoise(x * 0.04f, y * 0.32f);
                float streak = Mathf.PerlinNoise(x * 0.02f + 1.7f, y * 0.75f);
                float v = Mathf.Clamp01(0.45f + grain * 0.38f + streak * 0.17f);
                woodGrainTex.SetPixel(x, y, new Color(v, v * 0.85f, v * 0.70f, 1f));
            }
        }
        woodGrainTex.Apply();
        return woodGrainTex;
    }
}
