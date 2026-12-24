using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Little Bloom > Set Up Name Tags
// Ties a satin and lace bow (in the colors of the shop) on each bucket and sticks a label with the flower's name on it.
// The labels are pictures in Models/Vases/NameTags, one for each "Color Name".
// Tags of locked buckets appear when the flower is unlocked.
// Safe to run again: the old tags are removed first.
public static class NameTagSetup
{
    const string Models = "Assets/Models/Vases/";
    const float StickerWidth = 0.11f, StickerHeight = 0.125f;
    const float StickerMiddle = 0.005f;   // height on the bucket: between the handle and the ribbon

    [MenuItem("Little Bloom/Set Up Name Tags")]
    public static void Run()
    {
        // blush, sage, dusty rose, pistachio, mocha
        Material[][] ribbons =
        {
            BowMaterials("Blush", "#E9AFC0"), BowMaterials("Sage", "#9DAE7C"), BowMaterials("Rose", "#C98E96"),
            BowMaterials("Pistachio", "#C9D48F"), BowMaterials("Mocha", "#B08F78")
        };
        Mesh bow = BowMesh();
        Mesh sticker = StickerMesh();
        GameObject row1 = GameObject.Find("VaseRow1");
        GameObject row2 = GameObject.Find("VaseRow2");
        if (bow == null || row1 == null || row2 == null)
        {
            Debug.LogError("Set Up Name Tags: the ribbon model or a vase row is missing.");
            return;
        }

        RemoveOld();
        float aisle = (row1.transform.position.x + row2.transform.position.x) / 2f;

        var holder = new GameObject("NameTags");
        Undo.RegisterCreatedObjectUndo(holder, "Name tags");

        var flowers = Object.FindObjectsByType<FlowerItem>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        var vases = new List<Transform>();
        foreach (Transform row in new[] { row1.transform, row2.transform })
        {
            foreach (Transform child in row)
            {
                if (Regex.IsMatch(child.name, @"^Vase\d+$")) vases.Add(child);
            }
        }

        int count = 0;
        foreach (Transform vase in vases)
        {
            Vector3 toAisle = new Vector3(Mathf.Sign(aisle - vase.position.x), 0f, 0f);
            // the colors go in turns along a row; the second row starts two colors later
            int place = 0;
            foreach (Transform other in vases)
            {
                if (other.parent == vase.parent && other.position.z < vase.position.z) place++;
            }
            int color = (place + (vase.parent == row2.transform ? 2 : 0)) % ribbons.Length;
            AddBow(vase, holder.transform, bow, ribbons[color], toAisle);

            FlowerItem flower = FlowerIn(vase, flowers);
            if (flower == null) continue;
            string flowerLabel = (flower.colorName + " " + flower.flowerName).Replace("'", "");
            Material card = CardMaterial(flowerLabel);
            if (card == null)
            {
                Debug.LogWarning("Set Up Name Tags: no card picture for " + flowerLabel);
                continue;
            }
            var tag = new GameObject("NameTag_" + vase.name);
            Undo.RegisterCreatedObjectUndo(tag, "Name tags");
            // the sticker is made facing +X, around the middle of the bucket
            tag.transform.SetPositionAndRotation(vase.position, Quaternion.Euler(0f, toAisle.x > 0f ? 0f : 180f, 0f));
            tag.AddComponent<MeshFilter>().sharedMesh = sticker;
            tag.AddComponent<MeshRenderer>().sharedMaterial = card;

            // a locked flower is in a hidden group: its tag goes there too
            Transform parent = holder.transform;
            for (Transform t = flower.transform.parent; t != null; t = t.parent)
            {
                if (t.name.StartsWith("LB_Locked")) { parent = t; break; }
            }
            tag.transform.SetParent(parent, true);
            count++;
        }

        // the old floating labels say the same thing
        foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!t.name.StartsWith("LB_Label_Vase")) continue;
            Undo.RecordObject(t.gameObject, "Name tags");
            t.gameObject.SetActive(false);
        }

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("Set Up Name Tags: " + count + " tags. Press Ctrl+S.");
    }

    static FlowerItem FlowerIn(Transform vase, FlowerItem[] flowers)
    {
        foreach (FlowerItem flower in flowers)
        {
            Vector3 offset = flower.transform.position - vase.position;
            if (new Vector2(offset.x, offset.z).magnitude < 0.2f && Mathf.Abs(offset.y) < 0.3f) return flower;
        }
        return null;
    }

    static void RemoveOld()
    {
        foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (t == null) continue;
            if (t.name.StartsWith("NameTag") || t.name.StartsWith("Ribbon_Vase")) Undo.DestroyObjectImmediate(t.gameObject);
        }
    }

    static Mesh BowMesh()
    {
        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(Models + "Ribbon_Bow.fbx");
        return model == null ? null : model.GetComponentInChildren<MeshFilter>().sharedMesh;
    }

    // The band goes around the bucket, under the card, with the bow turned to the aisle.
    static void AddBow(Transform vase, Transform parent, Mesh mesh, Material[] ribbon, Vector3 toAisle)
    {
        var bow = new GameObject("Ribbon_" + vase.name);
        bow.transform.SetParent(parent, false);
        bow.AddComponent<MeshFilter>().sharedMesh = mesh;
        bow.AddComponent<MeshRenderer>().sharedMaterials = ribbon;

        // the bow is the part that sticks out furthest: turn that side to the aisle
        Vector3 front = new Vector3(mesh.bounds.center.x, 0f, mesh.bounds.center.z);
        float turn = Vector3.SignedAngle(front, toAisle, Vector3.up);
        bow.transform.SetPositionAndRotation(vase.position + Vector3.down * 0.088f, Quaternion.Euler(0f, turn, 0f));
    }

    // satin first, lace second, like the parts of the bow model
    static Material[] BowMaterials(string name, string hex)
    {
        Color color;
        ColorUtility.TryParseHtmlString(hex, out color);

        string image = Models + "Lace.png";
        var importer = AssetImporter.GetAtPath(image) as TextureImporter;
        if (importer != null && !importer.mipMapsPreserveCoverage)
        {
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = true;
            importer.mipMapsPreserveCoverage = true;   // the lace does not fade away at a distance
            importer.alphaTestReferenceValue = 0.5f;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 4;
            importer.SaveAndReimport();
        }

        Material satin = PlainMaterial("Bow_" + name, color, 0.45f);

        string path = Models + "Bow_" + name + "_Lace.mat";
        Material lace = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (lace == null)
        {
            lace = new Material(Shader.Find("Legacy Shaders/Transparent/Cutout/Diffuse"));
            lace.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(image);
            lace.color = Color.Lerp(color, Color.white, 0.6f);
            AssetDatabase.CreateAsset(lace, path);
        }
        return new[] { satin, lace };
    }

    // the radius of the silver bucket at a height measured from its middle
    static float BucketRadius(float y)
    {
        return Mathf.Lerp(0.0938f, 0.103f, Mathf.InverseLerp(-0.144f, 0.135f, y));
    }

    // A thin sheet that follows the wall of the bucket, like a real sticker.
    static Mesh StickerMesh()
    {
        const int Across = 16, Up = 8;
        string path = Models + "Sticker.asset";
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool isNew = mesh == null;
        if (isNew) mesh = new Mesh();

        var points = new Vector3[(Across + 1) * (Up + 1)];
        var normals = new Vector3[points.Length];
        var uv = new Vector2[points.Length];
        var triangles = new List<int>();
        for (int j = 0; j <= Up; j++)
        {
            float v = j / (float)Up;
            float y = StickerMiddle + (v - 0.5f) * StickerHeight;
            float radius = BucketRadius(y) + 0.0009f;
            for (int i = 0; i <= Across; i++)
            {
                float u = i / (float)Across;
                float angle = (u - 0.5f) * StickerWidth / radius;
                int k = j * (Across + 1) + i;
                normals[k] = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                points[k] = normals[k] * radius + Vector3.up * y;
                uv[k] = new Vector2(u, v);

                if (i == Across || j == Up) continue;
                int above = k + Across + 1;
                triangles.AddRange(new[] { k, above, above + 1, k, above + 1, k + 1 });
            }
        }

        mesh.Clear();
        mesh.vertices = points;
        mesh.normals = normals;
        mesh.uv = uv;
        mesh.triangles = triangles.ToArray();
        mesh.RecalculateBounds();

        if (isNew) AssetDatabase.CreateAsset(mesh, path);
        else EditorUtility.SetDirty(mesh);
        return mesh;
    }

    static Material CardMaterial(string flowerLabel)
    {
        string image = Models + "NameTags/" + flowerLabel + ".png";
        var importer = AssetImporter.GetAtPath(image) as TextureImporter;
        if (importer == null) return null;
        if (!importer.alphaIsTransparency || importer.anisoLevel != 4)
        {
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = true;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 4;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = 1024;
            importer.SaveAndReimport();
        }

        string path = Models + "NameTags/" + flowerLabel + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        bool isNew = material == null;
        if (isNew) material = new Material(Shader.Find("Legacy Shaders/Transparent/Cutout/Diffuse"));

        // lit like the bucket it is stuck on
        material.shader = Shader.Find("Legacy Shaders/Transparent/Cutout/Diffuse");
        material.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(image);
        material.color = Color.white;

        if (isNew) AssetDatabase.CreateAsset(material, path);
        else EditorUtility.SetDirty(material);
        return material;
    }

    static Material PlainMaterial(string name, Color color, float smoothness)
    {
        string path = Models + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;
        material = new Material(Shader.Find("Standard"));
        material.color = color;
        material.SetFloat("_Glossiness", smoothness);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }
}
