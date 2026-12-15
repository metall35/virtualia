using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace AlmaDelBosque.Editor
{
    public static class ConstruirAlmaDelBosqueURP
    {
        private const string Root = "Assets/AlmaDelBosque/";
        private const string FbxPath = Root + "Modelo/AlmaDelBosque.fbx";
        private const string TexDir = Root + "Texturas/";
        private const string MatDir = Root + "Materiales/";
        private const string ViewsDir = Root + "Vistas/";
        private const string ScenePath = Root + "AlmaDelBosque.unity";
        private const string VolumeProfilePath = MatDir + "AlmaDelBosque_VolumeProfile.asset";
        private const string StatusMarker = ViewsDir + "build_v2_ok.txt";

        [MenuItem("Alma del Bosque/Construir y Abrir Escena (URP)")]
        public static void BuildAndOpenScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[AlmaDelBosque URP] Sal del modo Play antes de reconstruir la escena.");
                return;
            }

            if (EditorSceneManager.GetActiveScene().isDirty && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            Directory.CreateDirectory(MatDir);
            Directory.CreateDirectory(ViewsDir);

            ConfigureTextures();
            ConfigureFbxImporter();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
            if (fbxAsset == null)
                throw new FileNotFoundException("No se encontro el FBX en " + FbxPath);

            var palette = BuildUrpPalette();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. Instanciar modelo 3D de Alma del Bosque (Sculta)
            var modelRoot = (GameObject)PrefabUtility.InstantiatePrefab(fbxAsset);
            modelRoot.name = "AlmaDelBosque_Modelo";
            modelRoot.transform.position = Vector3.zero;
            modelRoot.transform.rotation = Quaternion.identity;
            modelRoot.transform.localScale = Vector3.one;

            // 2. Remapear todos los materiales a URP Lit + sombras selectivas + agua animada + colisionadores
            var boundsByName = new Dictionary<string, Bounds>(StringComparer.OrdinalIgnoreCase);
            int rendererCount = 0;

            foreach (var mr in modelRoot.GetComponentsInChildren<MeshRenderer>(true))
            {
                rendererCount++;
                var go = mr.gameObject;
                string objName = go.name.ToLowerInvariant();
                var origMats = mr.sharedMaterials;
                var newMats = new Material[origMats.Length];

                for (int i = 0; i < origMats.Length; i++)
                {
                    string slotName = origMats[i] != null ? origMats[i].name : objName;
                    newMats[i] = ResolveMaterial(slotName, objName, palette);
                }
                mr.sharedMaterials = newMats;

                // Dejar pasar rayos de sol reales por policarbonato translucido y polisombra
                if (objName.Contains("polycarb") || objName.Contains("polisombra") || objName.Contains("water_surface"))
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                else
                    mr.shadowCastingMode = ShadowCastingMode.On;

                if (objName.Contains("water_surface"))
                {
                    if (go.GetComponent<AguaAnimadaURP>() == null)
                        go.AddComponent<AguaAnimadaURP>();
                }
                else
                {
                    go.isStatic = true;
                }

                if (ShouldHaveCollider(objName))
                {
                    var mf = go.GetComponent<MeshFilter>();
                    if (mf != null && mf.sharedMesh != null && go.GetComponent<Collider>() == null)
                    {
                        var mc = go.AddComponent<MeshCollider>();
                        mc.sharedMesh = mf.sharedMesh;
                    }
                }

                if (!boundsByName.ContainsKey(objName))
                    boundsByName[objName] = mr.bounds;
                else
                {
                    var b = boundsByName[objName];
                    b.Encapsulate(mr.bounds);
                    boundsByName[objName] = b;
                }
            }

            Bounds siteBounds = GetBounds(boundsByName, "site_plinth", new Bounds(Vector3.zero, new Vector3(24f, 0.3f, 17.4f)));
            Bounds entryCurb = GetBounds(boundsByName, "entry_curb", new Bounds(new Vector3(-10.2f, 0f, 0f), Vector3.one));
            Bounds islandBounds = GetBounds(boundsByName, "island_curb", new Bounds(new Vector3(0f, 0.3f, -1.1f), new Vector3(10f, 0.5f, 4.5f)));
            Bounds wallPlinth = GetBounds(boundsByName, "water_wall_plinth", new Bounds(new Vector3(0.3f, 0.4f, 5.2f), new Vector3(13.6f, 0.9f, 2.2f)));
            Bounds southCurb = GetBounds(boundsByName, "south_planter_curb", new Bounds(new Vector3(2f, 0.3f, -6.7f), new Vector3(17f, 0.5f, 3.4f)));
            Bounds apronBounds = GetBounds(boundsByName, "concrete_apron", new Bounds(new Vector3(9f, 0f, 2.5f), new Vector3(4f, 0.1f, 3.5f)));

            Vector3 inwardDir = islandBounds.center - entryCurb.center;
            inwardDir.y = 0f;
            inwardDir = inwardDir.sqrMagnitude > 0.01f ? inwardDir.normalized : Vector3.right;

            Vector3 wallSideDir = wallPlinth.center - islandBounds.center;
            wallSideDir.y = 0f;
            wallSideDir = wallSideDir.sqrMagnitude > 0.01f ? wallSideDir.normalized : Vector3.forward;

            // 3. Iluminacion andina URP, Post-Processing Global Volume (Bloom + ACES) y cielo procedural
            SetupUrpLightingAndPostProcess(siteBounds, islandBounds, southCurb, wallSideDir, inwardDir);

            // 4. Entorno perimetral verde de La Ceja
            BuildAndeanBackdrop(siteBounds, wallSideDir, inwardDir, palette);

            // 5. Jugador caminable (New Input System WASD + Mouse + teclas 1-4 + OpenXR)
            Vector3 pAcceso = new Vector3(entryCurb.center.x, 0.04f, 0f) - inwardDir * 3.2f;
            Vector3 tAcceso = new Vector3(islandBounds.center.x, 1.85f, islandBounds.center.z) + wallSideDir * 0.6f;

            Vector3 walkwayCenter = Vector3.Lerp(islandBounds.center, wallPlinth.center, 0.52f);
            Vector3 pMuro = new Vector3(walkwayCenter.x, 0.04f, walkwayCenter.z) - inwardDir * 4.2f;
            Vector3 tMuro = new Vector3(wallPlinth.center.x, 2.05f, wallPlinth.center.z) + inwardDir * 2.4f;

            Vector3 pIsla = new Vector3(apronBounds.center.x, 0.04f, walkwayCenter.z) - inwardDir * 1.4f;
            Vector3 tIsla = new Vector3(islandBounds.center.x, 1.85f, islandBounds.center.z) - inwardDir * 1.8f;

            Vector3 pBoveda = new Vector3(walkwayCenter.x, 0.04f, walkwayCenter.z) + inwardDir * 1.2f;
            Vector3 tBoveda = new Vector3(wallPlinth.center.x, 4.65f, wallPlinth.center.z) - inwardDir * 1.2f;

            var player = new GameObject("Visitante_AlmaDelBosque");
            player.transform.position = pAcceso;
            Vector3 lookFlat = tAcceso - (pAcceso + Vector3.up * 1.63f);
            lookFlat.y = 0f;
            if (lookFlat.sqrMagnitude > 0.001f)
                player.transform.rotation = Quaternion.LookRotation(lookFlat.normalized, Vector3.up);

            var cc = player.AddComponent<CharacterController>();
            cc.height = 1.76f;
            cc.center = Vector3.up * 0.88f;
            cc.radius = 0.24f;
            cc.stepOffset = 0.35f;
            cc.skinWidth = 0.03f;

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(player.transform, false);
            camGo.transform.localPosition = Vector3.up * 1.63f;
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 450f;
            cam.fieldOfView = 58f;
            cam.allowHDR = true;
            var urpCam = camGo.AddComponent<UniversalAdditionalCameraData>();
            urpCam.renderPostProcessing = true;
            urpCam.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            camGo.AddComponent<AudioListener>();

            var recorrido = player.AddComponent<RecorridoAlmaDelBosque>();
            recorrido.eyes = camGo.transform;
            recorrido.spawnPosition = pAcceso;
            recorrido.spawnYaw = player.transform.eulerAngles.y;
            recorrido.viewpoints = new[] { pAcceso, pMuro, pIsla, pBoveda };
            recorrido.viewTargets = new[] { tAcceso, tMuro, tIsla, tBoveda };

            // 6. Guardar escena y registrar ambas escenas en Build Settings
            EditorSceneManager.SaveScene(scene, ScenePath);
            RegisterSceneInBuildSettings(ScenePath);
            if (File.Exists("Assets/SieteCuartos/Mirador.unity"))
                RegisterSceneInBuildSettings("Assets/SieteCuartos/Mirador.unity");
            AssetDatabase.SaveAssets();

            // 7. Capturas URP en tiempo real
            CaptureView(cam, pAcceso + Vector3.up * 1.63f, tAcceso, ViewsDir + "01_Acceso.png", 58f);
            CaptureView(cam, pMuro + Vector3.up * 1.58f, tMuro, ViewsDir + "02_MuroAgua.png", 62f);
            CaptureView(cam, pIsla + Vector3.up * 1.60f, tIsla, ViewsDir + "03_IslaBotanica.png", 60f);
            CaptureView(cam, pBoveda + Vector3.up * 1.40f, tBoveda, ViewsDir + "04_BovedaLucernario.png", 68f);

            camGo.transform.localPosition = Vector3.up * 1.63f;
            camGo.transform.localRotation = Quaternion.identity;
            cam.fieldOfView = 58f;
            EditorSceneManager.SaveScene(scene, ScenePath);

            if (SceneView.lastActiveSceneView != null)
            {
                SceneView.lastActiveSceneView.LookAt(
                    islandBounds.center + wallSideDir * 1.5f + Vector3.up * 1.8f,
                    Quaternion.LookRotation((wallPlinth.center - pMuro).normalized, Vector3.up),
                    12f
                );
                SceneView.lastActiveSceneView.Repaint();
            }

            File.WriteAllText(
                StatusMarker,
                $"ALMA_DEL_BOSQUE_URP_OK\nRenderers: {rendererCount}\nSiteBounds: {siteBounds}\nEntryCurb: {entryCurb.center}\nIsland: {islandBounds.center}\nWallPlinth: {wallPlinth.center}\n"
            );
            AssetDatabase.Refresh();
            Debug.Log($"[AlmaDelBosque URP] Escena creada y abierta en {ScenePath} ({rendererCount} renderers).");
        }

        private static void ConfigureTextures()
        {
            string[] files = Directory.Exists(TexDir) ? Directory.GetFiles(TexDir, "*.png") : Array.Empty<string>();
            foreach (var file in files)
            {
                string assetPath = file.Replace('\\', '/');
                var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                if (importer == null) continue;
                bool isNormal = assetPath.EndsWith("_Normal.png", StringComparison.OrdinalIgnoreCase);
                bool changed = false;

                var wantedType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                if (importer.textureType != wantedType) { importer.textureType = wantedType; changed = true; }
                if (importer.wrapMode != TextureWrapMode.Repeat) { importer.wrapMode = TextureWrapMode.Repeat; changed = true; }
                if (!importer.mipmapEnabled) { importer.mipmapEnabled = true; changed = true; }
                if (importer.anisoLevel != 8) { importer.anisoLevel = 8; changed = true; }

                if (changed) importer.SaveAndReimport();
            }
        }

        private static void ConfigureFbxImporter()
        {
            var importer = AssetImporter.GetAtPath(FbxPath) as ModelImporter;
            if (importer == null) return;
            bool changed = false;
            if (importer.materialImportMode != ModelImporterMaterialImportMode.ImportStandard)
            {
                importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                changed = true;
            }
            if (!importer.isReadable) { importer.isReadable = true; changed = true; }
            if (importer.importNormals != ModelImporterNormals.Import) { importer.importNormals = ModelImporterNormals.Import; changed = true; }
            if (changed) importer.SaveAndReimport();
        }

        private static Dictionary<string, Material> BuildUrpPalette()
        {
            var dict = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
            Texture2D LoadTex(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + name);

            var hbAlb = LoadTex("Herringbone_Albedo.png");
            var hbNorm = LoadTex("Herringbone_Normal.png");
            var stAlb = LoadTex("ChiseledStone_Albedo.png");
            var stNorm = LoadTex("ChiseledStone_Normal.png");
            var cnAlb = LoadTex("Concrete_Albedo.png");
            var cnNorm = LoadTex("Concrete_Normal.png");
            var ctAlb = LoadTex("Corten_Albedo.png");
            var ctNorm = LoadTex("Corten_Normal.png");
            var wdAlb = LoadTex("Wood_Albedo.png");
            var wdNorm = LoadTex("Wood_Normal.png");
            var pcNorm = LoadTex("Polycarb_Normal.png");
            var wtNorm = LoadTex("Water_Normal.png");

            // Pavimentos y arquitectura base (URP Lit)
            dict["herringbone_paver"] = MakeUrp("Adoquin_EspinaPescado", "#EBE5DC", 0.18f, 0.0f, hbAlb, hbNorm, 1.0f, 0.65f);
            dict["chiseled_stone"] = MakeUrp("Piedra_Cincelada", "#CFC8BC", 0.12f, 0.0f, stAlb, stNorm, 0.9f, 0.95f);
            dict["concrete_light"] = MakeUrp("Concreto_Liso", "#D8D6CF", 0.18f, 0.0f, cnAlb, cnNorm, 0.5f, 0.25f);
            dict["concrete_plinth"] = MakeUrp("Concreto_Zocalo", "#D2D0C8", 0.20f, 0.0f, cnAlb, cnNorm, 0.5f, 0.25f);
            dict["stucco_concrete"] = MakeUrp("Concreto_Estuco", "#D7D9D5", 0.16f, 0.0f, cnAlb, cnNorm, 0.6f, 0.30f);
            dict["brushed_concrete"] = MakeUrp("Concreto_Escobillado", "#CFCEC9", 0.15f, 0.0f, cnAlb, cnNorm, 0.8f, 0.35f);
            dict["mortar_rim"] = MakeUrp("Borde_Mortero", "#A4A198", 0.12f, 0.0f, cnAlb, cnNorm, 1.2f, 0.45f);
            dict["gravel_gray"] = MakeUrp("Gravilla_Gris", "#8A8E92", 0.08f, 0.0f, stAlb, stNorm, 3.0f, 0.70f);
            dict["earth_plinth"] = MakeUrp("Plinto_Base", "#3A3834", 0.08f, 0.0f);
            dict["shadow_concrete"] = MakeUrp("Zocalo_Sombra", "#333330", 0.10f, 0.0f);
            dict["water_bed_ochre"] = MakeUrp("Fondo_Canal_Ocre", "#8E7B4A", 0.15f, 0.0f, cnAlb, cnNorm, 0.7f, 0.35f);
            dict["dark_soil"] = MakeUrp("Sustrato_Oscuro", "#2D2620", 0.08f, 0.0f, cnAlb, cnNorm, 1.5f, 0.45f);
            dict["dark_substrate"] = dict["dark_soil"];
            dict["forest_earth"] = MakeUrp("Tierra_Bosque", "#344624", 0.10f, 0.0f, cnAlb, cnNorm, 1.0f, 0.40f);
            dict["pavilion_dark"] = MakeUrp("Pabellon_Oscuro", "#3C3840", 0.26f, 0.15f, cnAlb, cnNorm, 0.5f, 0.18f);
            dict["pavilion_seam"] = MakeUrp("Pabellon_Dilatacion", "#201E24", 0.20f, 0.10f);

            // Metales, placas y madera
            dict["steel_dark"] = MakeUrp("Acero_Celosia", "#27292C", 0.54f, 0.84f);
            dict["gate_charcoal"] = MakeUrp("Porton_Grafito", "#2C2A2A", 0.48f, 0.78f);
            dict["steel_pin"] = MakeUrp("Perno_Acero", "#9EA1A6", 0.72f, 0.90f);
            dict["steel_wand"] = MakeUrp("Lanza_Riego", "#B8BCC0", 0.74f, 0.90f);
            dict["hose_dark"] = MakeUrp("Manguera_Riego", "#2D383C", 0.48f, 0.05f);
            dict["corten_dark"] = MakeUrp("Acero_Corten_Placas", "#68554E", 0.42f, 0.70f, ctAlb, ctNorm, 0.8f, 0.45f);
            dict["sign_brass"] = MakeUrp("Bronce_Letras", "#C9AE8B", 0.62f, 0.76f);
            dict["wood_warm"] = MakeUrp("Madera_Mesa", "#C4956A", 0.34f, 0.0f, wdAlb, wdNorm, 0.8f, 0.45f);
            dict["terracotta"] = MakeUrp("Terracota", "#AA5837", 0.20f, 0.0f, cnAlb, cnNorm, 1.4f, 0.35f);

            // Cubierta: panel opaco blanco, policarbonato translucido acanalado y polisombra
            dict["roof_opaque_white"] = MakeUrp("Techo_Blanco_Opaco", "#EAE7DE", 0.26f, 0.0f);

            var poly = MakeUrp("Techo_Policarbonato", "#D6EEF8", 0.86f, 0.05f, null, pcNorm, 1.8f, 0.35f);
            SetUrpTransparent(poly, new Color(0.84f, 0.93f, 0.98f, 0.28f));
            dict["roof_polycarb"] = poly;

            var poli = MakeUrp("Polisombra_Negra", "#121518", 0.15f, 0.0f);
            SetUrpTransparent(poli, new Color(0.06f, 0.07f, 0.09f, 0.24f));
            dict["polisombra_black"] = poli;

            // Tira LED calida flotante con HDR Emission para Bloom real en URP
            var led = MakeUrp("LED_Calido_Flotante", "#FFF3D1", 0.85f, 0.0f);
            led.EnableKeyword("_EMISSION");
            led.SetColor("_EmissionColor", new Color(1.0f, 0.80f, 0.45f) * 3.4f);
            led.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            dict["led_warm"] = led;

            // Agua cristalina ocre-oliva con ondas normales animadas en URP
            var water = MakeUrp("Agua_Canal_URP", "#8B7D48", 0.96f, 0.05f, null, wtNorm, 0.75f, 0.22f);
            SetUrpTransparent(water, new Color(0.56f, 0.50f, 0.29f, 0.68f));
            dict["shallow_water"] = water;

            // Vegetacion, musgos, bromelias y orquideas
            dict["moss_bright"] = MakeUrp("Musgo_Borde", "#3D8228", 0.14f, 0.0f);
            dict["moss_cushion"] = MakeUrp("Musgo_Zocalo", "#458C2A", 0.14f, 0.0f);
            dict["mondo_grass"] = MakeUrp("Pasto_Oscuro", "#1B3D1C", 0.16f, 0.0f);
            dict["moss_totem"] = MakeUrp("Totem_Musgo", "#5C6D3A", 0.10f, 0.0f, stAlb, stNorm, 1.8f, 0.75f);
            dict["bromeliad_leaf"] = MakeUrp("Bromelia_Hoja", "#3C7D2D", 0.42f, 0.0f);
            dict["bromeliad_crimson"] = MakeUrp("Bromelia_Roja", "#CC2038", 0.48f, 0.0f);
            dict["orchid_green"] = MakeUrp("Orquidea_Hoja", "#327028", 0.44f, 0.0f);
            dict["orchid_white"] = MakeUrp("Orquidea_Blanca", "#FAF7F0", 0.52f, 0.0f);
            dict["orchid_lilac"] = MakeUrp("Orquidea_Lila", "#C76CD1", 0.52f, 0.0f);
            dict["orchid_magenta"] = MakeUrp("Orquidea_Magenta", "#DB2974", 0.52f, 0.0f);
            dict["fern_bark"] = MakeUrp("Tronco_Helecho", "#3D2E21", 0.10f, 0.0f, wdAlb, wdNorm, 2.0f, 0.60f);
            dict["fern_frond"] = MakeUrp("Helecho_Fronda", "#296B24", 0.38f, 0.0f);
            dict["tropical_broad"] = MakeUrp("Follaje_Tropical", "#1F5921", 0.48f, 0.0f);
            dict["tree_bark_dark"] = MakeUrp("Corteza_Arbol", "#3B3028", 0.10f, 0.0f, wdAlb, wdNorm, 1.5f, 0.70f);
            dict["canopy_green_deep"] = MakeUrp("Copa_Andina_Oscura", "#235920", 0.22f, 0.0f);
            dict["canopy_green_sun"] = MakeUrp("Copa_Andina_Sol", "#407D2B", 0.26f, 0.0f);
            dict["backdrop_hill"] = MakeUrp("Ladera_LaCeja", "#2C4D22", 0.08f, 0.0f, cnAlb, cnNorm, 8.0f, 0.35f);
            dict["backdrop_forest"] = MakeUrp("Bosque_Andino_Fondo", "#1E451B", 0.14f, 0.0f);

            return dict;
        }

        private static Material ResolveMaterial(string slotName, string objName, Dictionary<string, Material> palette)
        {
            string clean = slotName.ToLowerInvariant();
            int dot = clean.IndexOf('.');
            if (dot > 0) clean = clean.Substring(0, dot);
            clean = clean.Replace(" (instance)", "").Trim();

            if (palette.TryGetValue(clean, out var exact))
                return exact;

            foreach (var kv in palette)
            {
                if (clean.Contains(kv.Key) || objName.Contains(kv.Key))
                    return kv.Value;
            }

            if (objName.Contains("polycarb")) return palette["roof_polycarb"];
            if (objName.Contains("opaque")) return palette["roof_opaque_white"];
            if (objName.Contains("polisombra")) return palette["polisombra_black"];
            if (objName.Contains("water")) return palette["shallow_water"];
            if (objName.Contains("led")) return palette["led_warm"];
            if (objName.Contains("stone") || objName.Contains("cube")) return palette["chiseled_stone"];
            if (objName.Contains("paver")) return palette["herringbone_paver"];
            if (objName.Contains("truss") || objName.Contains("column") || objName.Contains("purlin")) return palette["steel_dark"];
            if (objName.Contains("fern")) return palette["fern_frond"];
            if (objName.Contains("canopy")) return palette["canopy_green_deep"];
            return palette["concrete_light"];
        }

        private static bool ShouldHaveCollider(string n)
        {
            if (n.Contains("paver") || n.Contains("gravel") || n.Contains("curb") || n.Contains("apron") || n.Contains("step")) return true;
            if (n.Contains("plinth") || n.Contains("wall") || n.Contains("gate") || n.Contains("terrace")) return true;
            if (n.Contains("tier") || n.Contains("table_top") || n.Contains("pavilion_wall") || n.Contains("stone_pier")) return true;
            if (n.Contains("water_basin") || n.Contains("totem")) return true;
            return false;
        }

        private static void SetupUrpLightingAndPostProcess(Bounds site, Bounds island, Bounds southCurb, Vector3 wallSideDir, Vector3 inwardDir)
        {
            var lightRoot = new GameObject("Iluminacion_Andina").transform;

            var sunGo = new GameObject("Sol_LaCeja");
            sunGo.transform.SetParent(lightRoot);
            sunGo.transform.rotation = Quaternion.Euler(46f, 222f, 0f);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = Hex("#FFF4E3");
            sun.intensity = 1.65f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.80f;
            sun.shadowBias = 0.03f;
            sun.shadowNormalBias = 0.25f;
            RenderSettings.sun = sun;

            Vector3[] ledOffsets =
            {
                island.center + inwardDir * -4.3f + wallSideDir * 1.4f,
                island.center + wallSideDir * 2.1f,
                island.center + inwardDir * 4.3f + wallSideDir * 1.2f,
                island.center + inwardDir * 3.8f - wallSideDir * 2.0f,
                island.center - wallSideDir * 2.3f,
                island.center + inwardDir * -3.8f - wallSideDir * 2.0f,
                southCurb.center + wallSideDir * 1.8f - inwardDir * 4.0f,
                southCurb.center + wallSideDir * 1.8f + inwardDir * 2.5f
            };
            for (int i = 0; i < ledOffsets.Length; i++)
            {
                var ptGo = new GameObject($"LED_Acento_{i + 1}");
                ptGo.transform.SetParent(lightRoot);
                ptGo.transform.position = new Vector3(ledOffsets[i].x, 0.08f, ledOffsets[i].z);
                var pt = ptGo.AddComponent<Light>();
                pt.type = LightType.Point;
                pt.color = Hex("#FFC870");
                pt.range = 2.2f;
                pt.intensity = 0.65f;
                pt.shadows = LightShadows.None;
            }

            var probeGo = new GameObject("ReflectionProbe_Orquideario");
            probeGo.transform.SetParent(lightRoot);
            probeGo.transform.position = new Vector3(site.center.x, 3.0f, site.center.z);
            var probe = probeGo.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            probe.size = new Vector3(32f, 14f, 26f);
            probe.intensity = 0.90f;

            // Global Volume URP con Bloom para los LEDs y ACES Tonemapping
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, VolumeProfilePath);
            }
            if (!profile.TryGet<Bloom>(out var bloom))
                bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.05f);
            bloom.intensity.Override(0.45f);
            bloom.scatter.Override(0.65f);

            if (!profile.TryGet<Tonemapping>(out var tone))
                tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);

            if (!profile.TryGet<ColorAdjustments>(out var ca))
                ca = profile.Add<ColorAdjustments>(true);
            ca.postExposure.Override(0.05f);
            ca.contrast.Override(10f);
            ca.saturation.Override(8f);
            EditorUtility.SetDirty(profile);

            var volGo = new GameObject("Global Volume");
            volGo.transform.SetParent(lightRoot);
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = profile;

            var skyShader = Shader.Find("Skybox/Procedural");
            if (skyShader != null)
            {
                var skyMat = CreateOrLoadMat("Cielo_LaCeja", skyShader);
                skyMat.SetFloat("_SunDisk", 2f);
                skyMat.SetFloat("_SunSize", 0.032f);
                skyMat.SetFloat("_AtmosphereThickness", 0.72f);
                skyMat.SetColor("_SkyTint", Hex("#4C82C4"));
                skyMat.SetColor("_GroundColor", Hex("#3D5434"));
                skyMat.SetFloat("_Exposure", 1.10f);
                EditorUtility.SetDirty(skyMat);
                RenderSettings.skybox = skyMat;
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Hex("#8BB4DC");
            RenderSettings.ambientEquatorColor = Hex("#9E9D94");
            RenderSettings.ambientGroundColor = Hex("#5C5649");
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = Hex("#BCD0DF");
            RenderSettings.fogDensity = 0.0042f;
        }

        private static void BuildAndeanBackdrop(Bounds site, Vector3 wallSideDir, Vector3 inwardDir, Dictionary<string, Material> palette)
        {
            var envRoot = new GameObject("Entorno_LaCeja").transform;

            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ladera_Base";
            ground.transform.SetParent(envRoot);
            ground.transform.position = new Vector3(site.center.x, site.min.y - 0.02f, site.center.z);
            ground.transform.localScale = new Vector3(30f, 1f, 30f);
            ground.GetComponent<Renderer>().sharedMaterial = palette["backdrop_hill"];
            ground.isStatic = true;

            var rng = new System.Random(2100);
            for (int i = 0; i < 34; i++)
            {
                float angle = (i / 34f) * Mathf.PI * 2f;
                float dist = 17.5f + (float)rng.NextDouble() * 14f;
                Vector3 dir = inwardDir * Mathf.Cos(angle) + wallSideDir * Mathf.Sin(angle);
                if (Vector3.Dot(dir, -inwardDir) > 0.72f && dist < 24f)
                    continue;

                Vector3 pos = new Vector3(site.center.x, 0f, site.center.z) + dir * dist;
                float h = 5.5f + (float)rng.NextDouble() * 6.5f;
                float r = 2.8f + (float)rng.NextDouble() * 2.6f;

                var trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                trunk.name = $"Bosque_Tronco_{i}";
                trunk.transform.SetParent(envRoot);
                trunk.transform.position = new Vector3(pos.x, h * 0.35f, pos.z);
                trunk.transform.localScale = new Vector3(0.42f, h * 0.38f, 0.42f);
                trunk.GetComponent<Renderer>().sharedMaterial = palette["tree_bark_dark"];
                UnityEngine.Object.DestroyImmediate(trunk.GetComponent<Collider>());
                trunk.isStatic = true;

                var crown = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                crown.name = $"Bosque_Copa_{i}";
                crown.transform.SetParent(envRoot);
                crown.transform.position = new Vector3(pos.x, h * 0.78f, pos.z);
                crown.transform.localScale = new Vector3(r * 1.9f, r * 1.35f, r * 1.8f);
                crown.GetComponent<Renderer>().sharedMaterial = (i % 3 == 0) ? palette["canopy_green_sun"] : palette["backdrop_forest"];
                UnityEngine.Object.DestroyImmediate(crown.GetComponent<Collider>());
                crown.isStatic = true;
            }
        }

        private static Bounds GetBounds(Dictionary<string, Bounds> map, string keyword, Bounds fallback)
        {
            foreach (var kv in map)
            {
                if (kv.Key.Contains(keyword))
                    return kv.Value;
            }
            return fallback;
        }

        private static Material CreateOrLoadMat(string name, Shader shader)
        {
            string path = MatDir + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
                EditorUtility.SetDirty(mat);
            }
            return mat;
        }

        private static Material MakeUrp(string name, string hex, float smoothness, float metallic,
            Texture2D albedo = null, Texture2D normal = null, float tiling = 1f, float bumpScale = 0.5f)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = CreateOrLoadMat(name, shader);
            Color c = Hex(hex);
            mat.SetColor("_BaseColor", c);
            mat.color = c;
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Surface", 0f);
            mat.SetFloat("_ZWrite", 1f);
            if (albedo != null)
            {
                mat.SetTexture("_BaseMap", albedo);
                mat.SetTextureScale("_BaseMap", Vector2.one * tiling);
            }
            if (normal != null)
            {
                mat.SetTexture("_BumpMap", normal);
                mat.SetTextureScale("_BumpMap", Vector2.one * tiling);
                mat.SetFloat("_BumpScale", bumpScale);
                mat.EnableKeyword("_NORMALMAP");
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void SetUrpTransparent(Material mat, Color color)
        {
            mat.SetColor("_BaseColor", color);
            mat.color = color;
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_AlphaClip", 0f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(mat);
        }

        private static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out var c);
            return c;
        }

        private static void RegisterSceneInBuildSettings(string scenePath)
        {
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            foreach (var s in list)
            {
                if (string.Equals(s.path, scenePath, StringComparison.OrdinalIgnoreCase))
                    return;
            }
            list.Add(new EditorBuildSettingsScene(scenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
        }

        private static void CaptureView(Camera cam, Vector3 pos, Vector3 lookAt, string outputPath, float fov)
        {
            cam.transform.position = pos;
            cam.transform.LookAt(lookAt);
            cam.fieldOfView = fov;

            var rt = RenderTexture.GetTemporary(1280, 720, 24);
            var prevTarget = cam.targetTexture;
            var prevActive = RenderTexture.active;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;

            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            tex.Apply();
            File.WriteAllBytes(outputPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);

            cam.targetTexture = prevTarget;
            RenderTexture.active = prevActive;
            RenderTexture.ReleaseTemporary(rt);
        }
    }
}
