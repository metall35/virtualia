using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class RenovarMirador
{
    const string ScenePath = "Assets/SieteCuartos/Mirador.unity";
    const string Finishes = "Assets/SieteCuartos/Acabados/";
    const string DecorRoot = "Reforma | Casa costera";
    const int TextureSize = 512;

    enum Surface { Stone, Oak, Plaster, Linen, Tile }

    [MenuItem("Siete Cuartos/Aplicar acabados de la casa costera")]
    public static void Apply()
    {
        var scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath || EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Abre Mirador y sal de Play antes de aplicar los acabados.");

        var materials = new Palette();
        var existing = GameObject.Find(DecorRoot);
        if (existing != null)
            Object.DestroyImmediate(existing);
        var root = new GameObject(DecorRoot).transform;
        foreach (var renderer in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            UpdateFinish(renderer, materials);

        Exterior(Zone(root, "Fachada y terraza"), materials);
        Dining(Zone(root, "Comedor y cocina"), materials);
        Bedroom(Zone(root, "Dormitorio"), materials);
        Piano(Zone(root, "Salón del piano"), materials);
        Lounge(Zone(root, "Sala alta"), materials);
        LightScene(Zone(root, "Iluminación"), materials);

        EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();
        if (!EditorSceneManager.SaveScene(scene))
            throw new IOException("No se pudo guardar la escena Mirador.");
    }

    sealed class Palette
    {
        public readonly Material Stone, Paving, Oak, Plaster, Linen, Teal, Tile, Metal, Brass;
        public readonly Material Amber, Green, Sage, DarkGreen, Soil, Clay, Glass, Rug, Pool, Sea;

        public Palette()
        {
            var stone = Maps(Surface.Stone);
            var oak = Maps(Surface.Oak);
            var plaster = Maps(Surface.Plaster);
            var linen = Maps(Surface.Linen);
            var tile = Maps(Surface.Tile);
            Stone = Finish("Travertino", "#E3D7C4", .24f, maps: stone, strength: .33f);
            Paving = Finish("Travertino terraza", "#E3D7C4", .24f, maps: stone, tiling: 5, strength: .30f);
            Oak = Finish("Roble ahumado", "#B1774C", .26f, maps: oak, strength: .34f);
            Plaster = Finish("Encalado", "#EEE6D8", .13f, maps: plaster, strength: .38f);
            Linen = Finish("Lino avena", "#DDD0B6", .15f, maps: linen, strength: .3f);
            Teal = Finish("Lino petroleo", "#376059", .17f, maps: linen);
            Rug = Finish("Alfombra yute", "#BA9A71", .09f, maps: linen, tiling: 3);
            Tile = Finish("Ceramica esmaltada", "#769892", .57f, maps: tile, tiling: 4, strength: .43f);
            Metal = Finish("Bronce oscuro", "#48413A", .45f, .58f);
            Brass = Finish("Laton satinado", "#AC824E", .54f, .6f);
            Clay = Finish("Barro cocido", "#A46349", .22f, maps: plaster);
            Green = Finish("Olivo medio", "#47623F", .22f);
            Sage = Finish("Olivo claro", "#718252", .18f);
            DarkGreen = Finish("Olivo sombra", "#344A35", .18f);
            Soil = Finish("Tierra", "#3E3228", .10f, maps: plaster);
            Amber = Finish("Difusor opalino", "#F7CF8B", .33f);
            Amber.EnableKeyword("_EMISSION");
            Amber.SetColor("_EmissionColor", Tint("#FFBD6D") * .48f);
            Glass = Finish("Vidrio claro", "#D8E6E1", .9f);
            Glass.color = new Color(.84f, .91f, .89f, .065f);
            Glass.SetOverrideTag("RenderType", "Transparent");
            Glass.SetFloat("_Mode", 3);
            Glass.SetInt("_SrcBlend", (int)BlendMode.One);
            Glass.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            Glass.SetInt("_ZWrite", 0);
            Glass.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            Glass.renderQueue = (int)RenderQueue.Transparent;
            Pool = Water("Agua piscina", "#087280", "#48B5AB", true);
            Sea = Water("Agua mar", "#245869", "#3C7580", false);
        }
    }

    static Color Tint(string hex)
    {
        ColorUtility.TryParseHtmlString(hex, out var color);
        return color;
    }

    static Material MaterialAsset(string name, Shader shader)
    {
        string path = Finishes + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(material, path);
        }
        else
        {
            material.shader = shader;
            EditorUtility.SetDirty(material);
        }
        return material;
    }

    static Material Finish(string name, string color, float smoothness, float metal = 0,
        (Texture2D albedo, Texture2D normal) maps = default, float tiling = 1, float strength = .4f)
    {
        var material = MaterialAsset(name, Shader.Find("Standard"));
        material.color = Tint(color);
        material.SetFloat("_Glossiness", smoothness);
        material.SetFloat("_Metallic", metal);
        if (maps.albedo != null)
        {
            material.mainTexture = maps.albedo;
            material.mainTextureScale = Vector2.one * tiling;
            material.SetTexture("_BumpMap", maps.normal);
            material.SetFloat("_BumpScale", strength);
            material.EnableKeyword("_NORMALMAP");
        }
        return material;
    }

    static Material Water(string name, string deep, string shallow, bool pool)
    {
        var material = MaterialAsset(name, Shader.Find("SieteCuartos/Agua"));
        material.SetColor("_Deep", Tint(deep));
        material.SetColor("_Shallow", Tint(shallow));
        material.SetColor("_Sky", Tint("#AAC6CA"));
        material.SetFloat("_Pool", pool ? 1 : 0);
        return material;
    }

    static (Texture2D albedo, Texture2D normal) Maps(Surface surface)
    {
        string basePath = Finishes + surface;
        var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(basePath + ".png");
        var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(basePath + "-normal.png");
        if (albedo != null && normal != null)
            return (albedo, normal);

        var colors = new Color32[TextureSize * TextureSize];
        var heights = new float[colors.Length];
        var normals = new Color32[colors.Length];
        for (int y = 0; y < TextureSize; y++)
        for (int x = 0; x < TextureSize; x++)
        {
            int index = y * TextureSize + x;
            var p = new Vector2((x + .5f) / TextureSize, (y + .5f) / TextureSize);
            (float value, float height) = Sample(surface, p);
            colors[index] = new Color(value * 1.02f, value, value * .97f);
            heights[index] = height;
        }

        int mask = TextureSize - 1;
        for (int y = 0; y < TextureSize; y++)
        for (int x = 0; x < TextureSize; x++)
        {
            float dx = heights[y * TextureSize + ((x - 1) & mask)] - heights[y * TextureSize + ((x + 1) & mask)];
            float dy = heights[((y - 1) & mask) * TextureSize + x] - heights[((y + 1) & mask) * TextureSize + x];
            var n = new Vector3(dx * 1.65f, dy * 1.65f, 1).normalized * .5f + Vector3.one * .5f;
            normals[y * TextureSize + x] = new Color(n.x, n.y, n.z, 1);
        }

        return (WriteMap(basePath + ".png", colors, false), WriteMap(basePath + "-normal.png", normals, true));
    }

    static Texture2D WriteMap(string path, Color32[] pixels, bool normal)
    {
        var image = new Texture2D(TextureSize, TextureSize, TextureFormat.RGB24, false, normal);
        image.SetPixels32(pixels);
        image.Apply();
        File.WriteAllBytes(path, image.EncodeToPNG());
        Object.DestroyImmediate(image);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        importer.wrapMode = TextureWrapMode.Repeat;
        importer.mipmapEnabled = true;
        importer.anisoLevel = 8;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static (float value, float height) Sample(Surface surface, Vector2 p)
    {
        float wide = Noise(p, 6, 8);
        float detail = Noise(p, 70, 63);
        switch (surface)
        {
            case Surface.Stone:
                float rows = p.y * 2;
                float seam = Mathf.Max(Seam(rows, .012f), Seam(p.x + Mathf.Floor(rows) * .5f, .006f));
                float pores = Mathf.SmoothStep(0, 1, Mathf.Clamp01((detail - .66f) * 4));
                float veins = Mathf.Sin((p.y * 16 + wide * 1.1f) * Mathf.PI * 2);
                return (.93f + .05f * wide + .026f * veins - .16f * seam - .085f * pores,
                    .55f - .30f * seam - .12f * pores + veins * .035f + detail * .05f);
            case Surface.Oak:
                float grain = Noise(p, 5, 78);
                float fibers = Mathf.Sin((p.y * 91 + Noise(p, 4, 8) * 1.42f) * Mathf.PI * 2);
                float joint = Seam(p.y * 5, .014f);
                float board = Hash(Mathf.FloorToInt(p.y * 5), 4);
                return (.68f + board * .15f + grain * .17f + fibers * .055f - joint * .2f,
                    .5f + grain * .15f + fibers * .028f - joint * .21f);
            case Surface.Linen:
                float warp = Mathf.Sin(p.x * Mathf.PI * 2 * 107);
                float weft = Mathf.Sin(p.y * Mathf.PI * 2 * 118);
                float weave = warp * weft;
                return (.89f + .05f * weave + .04f * wide, .5f + .08f * weave + .04f * detail);
            case Surface.Tile:
                float course = p.y * 2;
                float grout = Mathf.Max(Seam(course, .016f), Seam(p.x + Mathf.Floor(course) * .5f, .012f));
                return (.76f + wide * .19f + grout * .13f, .62f + wide * .09f - grout * .47f);
            default:
                return (.91f + wide * .07f + detail * .04f, .44f + wide * .14f + detail * .13f);
        }
    }

    static float Seam(float coordinate, float width)
    {
        float distance = Mathf.Abs(Mathf.Repeat(coordinate + .5f, 1) - .5f);
        return 1 - Mathf.SmoothStep(0, 1, Mathf.Clamp01(distance / width));
    }

    static float Noise(Vector2 p, int columns, int rows)
    {
        float x = p.x * columns;
        float y = p.y * rows;
        int x0 = (int)x;
        int y0 = (int)y;
        int x1 = (x0 + 1) % columns;
        int y1 = (y0 + 1) % rows;
        float u = Mathf.SmoothStep(0, 1, x - x0);
        float v = Mathf.SmoothStep(0, 1, y - y0);
        return Mathf.Lerp(Mathf.Lerp(Hash(x0, y0), Hash(x1, y0), u),
            Mathf.Lerp(Hash(x0, y1), Hash(x1, y1), u), v);
    }

    static float Hash(int x, int y)
    {
        unchecked
        {
            uint seed = (uint)x * 374761393u + (uint)y * 668265263u + 14442653u;
            seed = (seed ^ (seed >> 13)) * 1274126177u;
            return ((seed ^ (seed >> 16)) & 65535u) / 65535f;
        }
    }

    static void UpdateFinish(Renderer renderer, Palette m)
    {
        string name = renderer.name;
        string old = renderer.sharedMaterial.name;
        if (name is "Maceta" or "Hoja" || name.StartsWith("Cerezo"))
        {
            renderer.enabled = false;
            return;
        }
        if (name == "Balcon")
            renderer.sharedMaterial = m.Paving;
        else if (name.StartsWith("Manta") || name == "Panel piano")
            renderer.sharedMaterial = m.Teal;
        else if (name.StartsWith("Almohada") || name == "Cojin")
            renderer.sharedMaterial = m.Linen;
        else if (name.StartsWith("Lampara_") || name == "Pantalla lampara")
            renderer.sharedMaterial = m.Amber;
        else if (name.StartsWith("Armario") || name == "Barra_82")
            renderer.sharedMaterial = m.Oak;
        else
            renderer.sharedMaterial = old switch
            {
                "stone" => m.Stone,
                "wood" or "oak" => m.Oak,
                "wall" => m.Plaster,
                "linen" => m.Linen,
                "rose" => m.Rug,
                "trim" => m.Metal,
                "laton" => m.Brass,
                "glass" => m.Glass,
                "water" => m.Pool,
                "sea" => m.Sea,
                _ => renderer.sharedMaterial
            };

        if (name.StartsWith("Almohada") || name.StartsWith("Sofa_") || name.StartsWith("Respaldo_") ||
            name.StartsWith("Manta") || name == "Cojin")
        {
            var fabric = renderer.GetComponent<MeshFilter>();
            if (!fabric.sharedMesh.name.StartsWith("Tapizado"))
            {
                Mesh source = fabric.sharedMesh;
                fabric.sharedMesh = RoundedMesh(source.name, source.bounds.size, source.bounds.center);
            }
        }

        if (renderer.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh != null &&
            filter.sharedMesh.tangents.Length == 0 && filter.sharedMesh.uv.Length == filter.sharedMesh.vertexCount &&
            renderer.sharedMaterial.IsKeywordEnabled("_NORMALMAP"))
        {
            // Store tangents in a separate mesh so the original Sculta assets stay intact.
            var source = filter.sharedMesh;
            string path = Finishes + "Mallas/" + source.name + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                if (!AssetDatabase.IsValidFolder(Finishes + "Mallas"))
                    AssetDatabase.CreateFolder(Finishes.TrimEnd('/'), "Mallas");
                mesh = Object.Instantiate(source);
                mesh.name = source.name;
                mesh.RecalculateTangents();
                AssetDatabase.CreateAsset(mesh, path);
            }
            filter.sharedMesh = mesh;
        }
    }

    static Transform Zone(Transform parent, string name)
    {
        var zone = new GameObject(name).transform;
        zone.SetParent(parent, false);
        return zone;
    }

    static Transform Form(Transform parent, string name, Vector3 pos, Vector3 size, Material material,
        PrimitiveType shape = PrimitiveType.Cube, Vector3 rotation = default, bool solid = false, bool cushion = false)
    {
        var go = GameObject.CreatePrimitive(shape);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localEulerAngles = rotation;
        go.transform.localScale = size;
        if (!solid)
            Object.DestroyImmediate(go.GetComponent<Collider>());
        var renderer = go.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        go.isStatic = true;
        return go.transform;
    }

    static void Exterior(Transform zone, Palette m)
    {
        for (int i = 0; i < 12; i++)
        {
            float x = -.24f + i * .76f;
            Form(zone, "Viga de alero", new(x, 2.98f, -5.31f), new(.075f, .12f, 7.53f), m.Oak);
        }

        Form(zone, "Cielo raso oeste", new(-5.75f, 3.279f, 2.48f), new(5.48f, .021f, 7.95f), m.Plaster);
        Form(zone, "Cielo raso este", new(4.15f, 3.279f, 2.48f), new(8.68f, .021f, 7.95f), m.Plaster);
        Form(zone, "Cielo raso superior", new(0, 6.565f, 2.49f), new(16.97f, .027f, 7.96f), m.Plaster);
        Cherry(zone, m);

        Form(zone, "Canto de terraza en roble", new(4, 3.415f, -9.02f), new(9.08f, .20f, .08f), m.Oak);
        foreach (float x in new[] { -.53f, 8.53f })
            Form(zone, "Canto lateral de terraza", new(x, 3.415f, -5.27f), new(.08f, .20f, 7.5f), m.Oak);

        for (int i = 0; i < 11; i++)
        {
            float z = -8.81f + i * .26f;
            Form(zone, "Celosía lateral de terraza", new(8.28f, 4.31f, z),
                new(.11f, 1.60f, .105f), m.Oak, rotation: new(0, 18, 0));
        }
        foreach (float y in new[] { 3.57f, 5.07f })
            Form(zone, "Marco de celosía", new(8.28f, y, -7.5f), new(.14f, .07f, 2.78f), m.Metal);

        for (int i = 0; i < 6; i++)
        {
            float x = -.41f + i * 1.77f;
            Form(zone, "Montante de baranda", new(x, 4.03f, -8.98f), new(.043f, 1.04f, .065f), m.Metal);
        }

        RailingLantern(zone, new(-8.10f, 0, -12.85f), m);
        RailingLantern(zone, new(-8.10f, 0, -8.15f), m);
        Olive(zone, new(-6.9f, .01f, -5.35f), m, .9f);
        Olive(zone, new(-7f, .01f, 4), m, 1.04f);
        Olive(zone, new(7f, .01f, -2), m, .94f);
        Olive(zone, new(7.73f, 3.52f, -8.02f), m, .78f);
        Olive(zone, new(.2f, 3.52f, -8.23f), m, .70f);
        foreach (float x in new[] { 2f, 6f })
        {
            Form(zone, "Respaldo tapizado", new(x, 4.31f, -4.65f), new(1.93f, .42f, .17f), m.Linen, cushion: true);
            Form(zone, "Cojín de terraza", new(x + .43f, 4.36f, -4.79f), new(.46f, .4f, .16f), m.Teal,
                PrimitiveType.Sphere, new(0, 16, 18));
        }
        Form(zone, "Bandeja de mesa", new(4, 4.151f, -6.5f), new(.56f, .035f, .43f), m.Brass, PrimitiveType.Cylinder);
        Form(zone, "Cuenco de cerámica", new(4, 4.22f, -6.5f), new(.28f, .12f, .28f), m.Clay, PrimitiveType.Sphere);
    }

    static void RailingLantern(Transform zone, Vector3 pos, Palette m)
    {
        Form(zone, "Baliza", pos + Vector3.up * .17f, new(.14f, .34f, .14f), m.Metal);
        Form(zone, "Difusor baliza", pos + Vector3.up * .29f, new(.149f, .073f, .149f), m.Amber);
        Form(zone, "Remate baliza", pos + Vector3.up * .34f, new(.164f, .035f, .164f), m.Metal);
    }

    static void Dining(Transform zone, Palette m)
    {
        Form(zone, "Revestimiento de cocina", new(3.88f, 1.46f, 6.287f), new(5.95f, .73f, .035f), m.Tile);
        Form(zone, "Repisa abierta", new(3.88f, 1.78f, 6.08f), new(5.95f, .075f, .42f), m.Oak);
        Form(zone, "Luz bajo repisa", new(3.88f, 1.737f, 5.94f), new(5.77f, .013f, .026f), m.Amber);
        foreach (float x in new[] { 1.6f, 3f, 4.4f, 5.8f })
        {
            Form(zone, "Campana suspendida", new(x, 2.45f, 4.60f), new(.37f, .13f, .37f), m.Brass,
                PrimitiveType.Cylinder);
            Form(zone, "Difusor colgante", new(x, 2.31f, 4.60f), new(.26f, .19f, .26f), m.Amber,
                PrimitiveType.Sphere);
        }
        for (int i = 0; i < 5; i++)
            Form(zone, "Cuenco en repisa", new(1.82f + i * .22f, 1.84f, 6.08f),
                new(.18f, .09f + i * .013f, .18f), i % 2 == 0 ? m.Clay : m.Linen, PrimitiveType.Sphere);

        foreach (float h in new[] { .825f, .854f })
            Form(zone, "Centro de mesa", new(3.2f, h, 1.80f), new(.43f, .026f, .32f),
                h < .84f ? m.Clay : m.Linen, PrimitiveType.Cylinder);
        for (int i = 0; i < 4; i++)
            Form(zone, "Textil de asiento", new(1.75f + i * .85f, .51f, 1.02f),
                new(.53f, .045f, .44f), m.Teal, cushion: true);

        Form(zone, "Banco bajo ventanal", new(-6.94f, .47f, .42f), new(1.9f, .12f, .55f), m.Oak, solid: true);
        foreach (float x in new[] { -7.68f, -6.2f })
            Form(zone, "Pie del banco", new(x, .21f, .42f), new(.08f, .43f, .42f), m.Metal);
    }

    static void Bedroom(Transform zone, Palette m)
    {
        Form(zone, "Cabecero tapizado", new(4.9f, 4.66f, 5.085f), new(2.66f, .61f, .14f), m.Linen, cushion: true);
        for (int i = 1; i < 7; i++)
            Form(zone, "Costura del cabecero", new(3.57f + i * .38f, 4.66f, 5.012f),
                new(.008f, .59f, .004f), m.Rug);
        Form(zone, "Edredón de lino", new(4.9f, 4.225f, 3.35f), new(2.39f, .043f, 1.9f), m.Linen);
        for (int i = 0; i < 3; i++)
            Form(zone, "Costura de manta", new(4.90f, 4.392f, 2.24f + i * .082f), new(2.36f, .026f, .023f), m.Linen);

        for (int i = 0; i < 13; i++)
        {
            float z = 4.43f + i * .144f;
            float x = 8.21f + Mathf.Sin(i * 2.5f) * .053f;
            Form(zone, "Pliegue de cortina", new(x, 5.07f, z + .004f * i),
                new(.115f, 2.99f, .137f), i % 2 == 0 ? m.Linen : m.Rug);
        }
        Form(zone, "Riel de cortina", new(8.20f, 6.53f, 5.36f), new(.11f, .045f, 2.1f), m.Metal);
        Olive(zone, new(7.77f, 3.52f, 5.62f), m, .73f);
        Olive(zone, new(1, 3.52f, 5), m, .91f);
    }

    static void Piano(Transform zone, Palette m)
    {
        Form(zone, "Fondo acústico", new(7.82f, 1.51f, -5.23f), new(.067f, 2.85f, 5.14f), m.Teal);
        for (int i = 0; i < 23; i++)
            Form(zone, "Listón acústico", new(7.756f, 1.51f, -7.73f + i * .226f),
                new(.061f, 2.85f, .114f), m.Oak);
        Form(zone, "Lavado de luz del piano", new(7.68f, 2.97f, -5.22f), new(.032f, .020f, 5.1f), m.Amber);
        Form(zone, "Alfombra de piano", new(4, .013f, -6.08f), new(3.47f, .026f, 3.28f), m.Rug);
        Olive(zone, new(7.43f, .01f, -8.41f), m, .62f);
        Form(zone, "Cerámica de salón", new(7.46f, .24f, -7.78f), new(.31f, .48f, .31f), m.Clay, PrimitiveType.Sphere);
    }

    static void Olive(Transform parent, Vector3 pos, Palette m, float scale)
    {
        var plant = Zone(parent, "Olivo en maceta");
        plant.localPosition = pos;
        plant.localScale = Vector3.one * scale;
        Form(plant, "Maceta", new(0, .22f, 0), new(.59f, .22f, .59f), m.Clay, PrimitiveType.Cylinder);
        Form(plant, "Borde de maceta", new(0, .43f, 0), new(.64f, .036f, .64f), m.Clay, PrimitiveType.Cylinder);
        Form(plant, "Tierra", new(0, .467f, 0), new(.51f, .014f, .51f), m.Soil, PrimitiveType.Cylinder);
        for (int branch = 0; branch < 5; branch++)
        {
            float angle = branch * Mathf.PI * 2 / 5;
            var foot = new Vector3(0, .47f, 0);
            var tip = new Vector3(Mathf.Cos(angle) * .27f, 1.43f + branch % 3 * .17f, Mathf.Sin(angle) * .27f);
            var stem = Form(plant, "Tallo", (foot + tip) / 2, new(.026f, (tip - foot).magnitude * .5f, .026f),
                m.Oak, PrimitiveType.Cylinder);
            stem.localRotation = Quaternion.FromToRotation(Vector3.up, tip - foot);
            for (int leaf = 0; leaf < 9; leaf++)
            {
                float orbit = angle + leaf * 2.4f;
                float distance = .085f + .078f * Hash(branch, leaf);
                var offset = new Vector3(Mathf.Cos(orbit) * distance, -leaf * .05f, Mathf.Sin(orbit) * distance);
                var color = leaf % 3 == 0 ? m.Green : leaf % 3 == 1 ? m.Sage : m.DarkGreen;
                Form(plant, "Hoja", tip + offset, new(.10f, .034f, .275f), color, PrimitiveType.Sphere,
                    new(16 + leaf * 7, orbit * Mathf.Rad2Deg, 14));
            }
        }
    }

    static Mesh FoliageMesh()
    {
        string path = Finishes + "Mallas/Follaje.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh != null)
            return mesh;

        const int sides = 12;
        const int rows = 7;
        var vertices = new Vector3[sides * (rows - 1) + 2];
        var normals = new Vector3[vertices.Length];
        var triangles = new int[6 * sides * (rows - 1)];
        for (int r = 1; r < rows; r++)
        {
            float inclination = Mathf.PI * r / rows;
            for (int side = 0; side < sides; side++)
            {
                float angle = side * Mathf.PI * 2 / sides;
                var v = new Vector3(Mathf.Sin(inclination) * Mathf.Cos(angle), Mathf.Cos(inclination),
                    Mathf.Sin(inclination) * Mathf.Sin(angle));
                int i = (r - 1) * sides + side;
                vertices[i] = v * .5f;
                normals[i] = v;
            }
        }

        int north = vertices.Length - 2;
        int south = vertices.Length - 1;
        vertices[north] = Vector3.up * .5f;
        normals[north] = Vector3.up;
        vertices[south] = Vector3.down * .5f;
        normals[south] = Vector3.down;
        int cursor = 0;
        for (int side = 0; side < sides; side++)
        {
            int next = (side + 1) % sides;
            triangles[cursor++] = north;
            triangles[cursor++] = next;
            triangles[cursor++] = side;
            for (int row = 0; row < rows - 2; row++)
            {
                int a = row * sides + side;
                int b = row * sides + next;
                triangles[cursor++] = a;
                triangles[cursor++] = b;
                triangles[cursor++] = a + sides;
                triangles[cursor++] = b;
                triangles[cursor++] = b + sides;
                triangles[cursor++] = a + sides;
            }
            int bottom = (rows - 2) * sides;
            triangles[cursor++] = south;
            triangles[cursor++] = bottom + side;
            triangles[cursor++] = bottom + next;
        }
        mesh = new Mesh { name = "Follaje", vertices = vertices, normals = normals, triangles = triangles };
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }
    static Mesh RoundedMesh(string name, Vector3 size, Vector3 center)
    {
        string path = Finishes + "Mallas/Tapizado-" + name + ".asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh != null)
            return mesh;
        if (!AssetDatabase.IsValidFolder(Finishes + "Mallas"))
            AssetDatabase.CreateFolder(Finishes.TrimEnd('/'), "Mallas");

        float[] grid = { -.5f, -.46f, -.40f, -.31f, .31f, .40f, .46f, .5f };
        int width = grid.Length;
        var vertices = new Vector3[6 * width * width];
        var normals = new Vector3[vertices.Length];
        var uv = new Vector2[vertices.Length];
        var indices = new int[6 * (width - 1) * (width - 1) * 6];
        var directions = new[] { Vector3.up, Vector3.down, Vector3.right, Vector3.left, Vector3.forward, Vector3.back };
        int index = 0;
        for (int face = 0; face < directions.Length; face++)
        {
            Vector3 direction = directions[face];
            Vector3 u = Vector3.Cross(face < 2 ? Vector3.forward : Vector3.up, direction);
            Vector3 v = Vector3.Cross(direction, u);
            int start = face * width * width;
            for (int y = 0; y < width; y++)
            for (int x = 0; x < width; x++)
            {
                Vector3 p = direction * .5f + u * grid[x] + v * grid[y];
                var core = new Vector3(Mathf.Clamp(p.x, -.33f, .33f), Mathf.Clamp(p.y, -.33f, .33f),
                    Mathf.Clamp(p.z, -.33f, .33f));
                Vector3 normal = (p - core).normalized;
                int vertex = start + y * width + x;
                vertices[vertex] = center + Vector3.Scale(core + normal * .17f, size);
                normals[vertex] = new Vector3(normal.x / size.x, normal.y / size.y, normal.z / size.z).normalized;
                uv[vertex] = new Vector2(grid[x] + .5f, grid[y] + .5f);
                if (x == width - 1 || y == width - 1)
                    continue;

                indices[index++] = vertex;
                indices[index++] = vertex + 1;
                indices[index++] = vertex + width;
                indices[index++] = vertex + 1;
                indices[index++] = vertex + width + 1;
                indices[index++] = vertex + width;
            }
        }

        mesh = new Mesh { name = "Tapizado-" + name, vertices = vertices, normals = normals, uv = uv, triangles = indices };
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    static void Cherry(Transform parent, Palette m)
    {
        var crown = Zone(parent, "Copa de cerezo");
        var rose = Finish("Cerezo rosa", "#C97E83", .14f);
        var coral = Finish("Cerezo coral", "#D29794", .15f);
        var cream = Finish("Cerezo claro", "#F0B2A1", .13f);
        var bark = Finish("Corteza de cerezo", "#775340", .18f);
        for (int branch = 0; branch < 7; branch++)
        {
            float angle = branch * 2.39f;
            float radius = .62f + Hash(branch, 17) * 1.11f;
            var foot = new Vector3(-5, 8.08f + branch * .18f, 4.1f);
            var tip = new Vector3(-5 + Mathf.Cos(angle) * radius, 9.39f + Hash(branch, 25) * 1.06f,
                4.1f + Mathf.Sin(angle) * radius);
            var limb = Form(crown, "Rama", (foot + tip) * .5f, new(.14f, (tip - foot).magnitude * .5f, .14f),
                bark, PrimitiveType.Cylinder);
            limb.localRotation = Quaternion.FromToRotation(Vector3.up, tip - foot);
            for (int cluster = 0; cluster < 7; cluster++)
            {
                float offset = cluster * 2.39f + angle;
                float reach = .27f + .38f * Hash(cluster, branch);
                float lobe = .70f + Hash(cluster, branch + 91) * .52f;
                Form(crown, "Flores de cerezo",
                    tip + new Vector3(Mathf.Cos(offset) * reach, Hash(cluster, branch + 42) * .53f, Mathf.Sin(offset) * reach),
                    new(lobe * 1.36f, lobe * .63f, lobe), cluster % 3 == 0 ? rose : cluster % 3 == 1 ? coral : cream,
                    PrimitiveType.Sphere, new(10 + cluster * 3, offset * Mathf.Rad2Deg, -14));
            }
        }
    }

    static void Lounge(Transform zone, Palette m)
    {
        Form(zone, "Alfombra de la sala", new(-5.68f, 3.527f, 3.31f), new(3.76f, .027f, 3.2f), m.Rug);
        Form(zone, "Mesa baja ovalada", new(-5.60f, 3.96f, 3.56f), new(1.57f, .047f, .85f), m.Oak,
            PrimitiveType.Cylinder, solid: true);
        Form(zone, "Base de mesa baja", new(-5.60f, 3.72f, 3.56f), new(.51f, .20f, .41f), m.Metal,
            PrimitiveType.Cylinder, solid: true);
        Form(zone, "Cojín oliva", new(-6.73f, 4.35f, 1.72f), new(.46f, .40f, .16f), m.Teal,
            rotation: new(11, -11, -13), cushion: true);
        Form(zone, "Cojín crudo", new(-4.57f, 4.35f, 1.72f), new(.43f, .42f, .15f), m.Linen,
            rotation: new(9, 13, 11), cushion: true);
        Form(zone, "Jarrón sobre mesa baja", new(-5.93f, 4.083f, 3.54f), new(.18f, .17f, .18f), m.Clay,
            PrimitiveType.Sphere);
        Olive(zone, new(-7.68f, 3.52f, 5.76f), m, .88f);
        Spot(zone, "Luz cálida de sala", new(-5.68f, 6.45f, 3.41f), new(-5.68f, 3.6f, 3.7f),
            "#FFE2B9", .97f, 5.6f, 110);
    }
    static void LightScene(Transform zone, Palette m)
    {
        var sun = GameObject.Find("Sol").GetComponent<Light>();
        sun.transform.rotation = Quaternion.Euler(29, -32, 0);
        sun.color = Tint("#FFE1BB");
        sun.intensity = .99f;
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = .83f;
        sun.shadowBias = .038f;
        sun.shadowNormalBias = .26f;
        sun.shadowResolution = UnityEngine.Rendering.LightShadowResolution.High;

        var sky = MaterialAsset("Cielo costero", Shader.Find("SieteCuartos/Cielo costero"));
        sky.SetColor("_Zenith", Tint("#4C7F94"));
        sky.SetColor("_Horizon", Tint("#C1D0D0"));
        sky.SetVector("_Sun", -sun.transform.forward);
        RenderSettings.sun = sun;
        RenderSettings.skybox = sky;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = Tint("#A1B4C1");
        RenderSettings.ambientEquatorColor = Tint("#8F8680");
        RenderSettings.ambientGroundColor = Tint("#696962");
        RenderSettings.ambientIntensity = 1;
        RenderSettings.reflectionIntensity = .83f;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = Tint("#BDCFCF");
        RenderSettings.fogDensity = .0047f;
        foreach (var water in new[] { m.Sea, m.Pool })
            water.SetVector("_Sun", -sun.transform.forward);

        Spot(zone, "Cocina · luz de trabajo", new(3.9f, 2.22f, 4.36f), new(3.9f, .99f, 4.80f),
            "#FFD6A4", 2.05f, 5.2f, 105);
        Spot(zone, "Comedor · luz general", new(3.1f, 3.20f, 2.11f), new(3.1f, .72f, 1.7f),
            "#FFE3BD", 1.26f, 5.5f, 112);
        Spot(zone, "Piano · luz general", new(4.3f, 2.91f, -5.95f), new(4.1f, .7f, -6.12f),
            "#FFDEB0", 1.48f, 5.5f, 99);
        Spot(zone, "Piano · luz rasante", new(7.60f, 2.89f, -5.3f), new(7.82f, 1.15f, -5.3f),
            "#F5BB86", 1.06f, 5.6f, 116);
        Spot(zone, "Dormitorio · luz general", new(4.95f, 6.37f, 3.60f), new(4.95f, 4.0f, 4.2f),
            "#FFE6C5", 1.12f, 5.6f, 116);
        foreach (float x in new[] { 3.1f, 6.7f })
            Spot(zone, "Dormitorio · luz de noche", new(x, 4.70f, 4.72f), new(x, 3.93f, 5.04f),
                "#FFBE80", 1.05f, 2.2f, 104);

        DynamicGI.UpdateEnvironment();
    }

    static void Spot(Transform parent, string name, Vector3 position, Vector3 target, string color,
        float intensity, float range, float angle)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(position, Quaternion.LookRotation(target - position));
        var light = go.AddComponent<Light>();
        light.type = LightType.Spot;
        light.color = Tint(color);
        light.intensity = intensity;
        light.range = range;
        light.spotAngle = angle;
        light.innerSpotAngle = angle * .58f;
        light.shadows = LightShadows.None;
        light.bounceIntensity = 0;
    }
}


