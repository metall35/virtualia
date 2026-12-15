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
    [InitializeOnLoad]
    public static class ConstruirAlmaDelBosqueURP
    {
        private const string Root = "Assets/AlmaDelBosque/";
        private const string FbxPath = Root + "Modelo/AlmaDelBosque.fbx";
        private const string TexDir = Root + "Texturas/";
        private const string BotTexDir = Root + "Texturas/Botanica/";
        private const string MatDir = Root + "Materiales/";
        private const string ViewsDir = Root + "Vistas/";
        private const string ScenePath = Root + "AlmaDelBosque.unity";
        private const string VolumeProfilePath = MatDir + "AlmaDelBosque_VolumeProfile.asset";
        private const string StatusMarker = ViewsDir + "build_v3_ok.txt";

        private static int autoRetries;

        static ConstruirAlmaDelBosqueURP()
        {
            EditorApplication.delayCall += TryAutoBuildOnce;
        }

        private static void TryAutoBuildOnce()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                if (autoRetries++ < 40)
                    EditorApplication.delayCall += TryAutoBuildOnce;
                return;
            }

            if (File.Exists(ScenePath) && File.Exists(StatusMarker))
                return;

            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
            if (fbx == null)
            {
                if (autoRetries++ < 40)
                {
                    AssetDatabase.Refresh();
                    EditorApplication.delayCall += TryAutoBuildOnce;
                }
                return;
            }

            try
            {
                BuildAndOpenScene();
            }
            catch (Exception ex)
            {
                Debug.LogError("[AlmaDelBosque URP v3] Error en construccion automatica: " + ex);
            }
        }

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

            ConfigureAllTextures();
            ConfigureFbxImporter();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
            if (fbxAsset == null)
                throw new FileNotFoundException("No se encontro el FBX en " + FbxPath);

            var palette = BuildUrpPalette();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. Instanciar modelo 3D expandido y cerrado de Alma del Bosque v3 (38m x 26m)
            var modelRoot = (GameObject)PrefabUtility.InstantiatePrefab(fbxAsset);
            modelRoot.name = "AlmaDelBosque_Modelo";
            modelRoot.transform.position = Vector3.zero;
            modelRoot.transform.rotation = Quaternion.identity;
            modelRoot.transform.localScale = Vector3.one;

            // 2. Asignar materiales PBR 2K + Shader BotanicalSSS en orquideas y follaje + colisionadores caminables
            var boundsByName = new Dictionary<string, Bounds>(StringComparer.OrdinalIgnoreCase);
            int rendererCount = 0;
            int orchidMeshCount = 0;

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

                if (objName.Contains("orchid"))
                    orchidMeshCount++;

                // Evitar Z-fighting y parpadeo de sombras en superficies coplanares y micro-petalos
                if (objName.Contains("site_plinth"))
                {
                    go.transform.localPosition += new Vector3(0f, -0.09f, 0f);
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                }
                else if (objName.Contains("polycarb") || objName.Contains("glass") || objName.Contains("polisombra")
                    || objName.Contains("water_surface") || objName.Contains("orchid") || objName.Contains("andean_enclosing_hills")
                    || objName.EndsWith("_moss") || objName.Contains("concrete_apron") || objName.Contains("gravel_approach"))
                {
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                }
                else
                {
                    mr.shadowCastingMode = ShadowCastingMode.On;
                }

                // Animacion de ondas del canal de agua
                if (objName.Contains("water_surface"))
                {
                    if (go.GetComponent<AguaAnimadaURP>() == null)
                        go.AddComponent<AguaAnimadaURP>();
                }
                else if (!objName.Contains("orchid") && !objName.Contains("fern") && !objName.Contains("canopy"))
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

            Bounds siteBounds = GetBounds(boundsByName, "main_paver_deck", new Bounds(Vector3.zero, new Vector3(38.6f, 0.2f, 26.4f)));
            Bounds entryCurb = GetBounds(boundsByName, "entry_curb", new Bounds(new Vector3(-19.2f, 0f, 0f), Vector3.one));
            Bounds centralMound = GetBounds(boundsByName, "mound_central_hero_curb", new Bounds(new Vector3(-1.0f, 0.25f, -0.5f), new Vector3(9.4f, 0.5f, 4.7f)));
            Bounds westGoldMound = GetBounds(boundsByName, "mound_west_golden_curb", new Bounds(new Vector3(-11.2f, 0.25f, -4.2f), new Vector3(6.2f, 0.5f, 3.8f)));
            Bounds northMossMound = GetBounds(boundsByName, "mound_north_moss_curb", new Bounds(new Vector3(-9.6f, 0.2f, 3.6f), new Vector3(5.4f, 0.4f, 3.0f)));
            Bounds eastEpiphyteMound = GetBounds(boundsByName, "mound_east_epiphyte_curb", new Bounds(new Vector3(9.2f, 0.3f, 1.8f), new Vector3(7.6f, 0.6f, 4.4f)));
            Bounds eastPavMound = GetBounds(boundsByName, "mound_east_pavilion_curb", new Bounds(new Vector3(9.6f, 0.25f, -5.8f), new Vector3(6.4f, 0.5f, 3.5f)));
            Bounds waterWall = GetBounds(boundsByName, "north_chiseled_stone_wall", new Bounds(new Vector3(0f, 3.2f, 12.2f), new Vector3(38f, 6.4f, 2f)));
            Bounds pavilionWall = GetBounds(boundsByName, "pavilion_wall_base", new Bounds(new Vector3(18.6f, 2.8f, 0f), new Vector3(1f, 5.6f, 25f)));

            // Calcular ejes reales importados desde Blender FBX (independiente de signo Z/X)
            Vector3 inwardDir = pavilionWall.center - entryCurb.center;
            inwardDir.y = 0f;
            inwardDir = inwardDir.sqrMagnitude > 0.1f ? inwardDir.normalized : Vector3.right;

            Vector3 wallSideDir = waterWall.center - siteBounds.center;
            wallSideDir.y = 0f;
            wallSideDir = wallSideDir.sqrMagnitude > 0.1f ? wallSideDir.normalized : Vector3.forward;

            // 3. Iluminacion andina URP Forward+, HDRI Skybox, Reflection Probes, Light Probes, Rayos de Sol y Bruma
            var moundCenters = new[] { centralMound.center, westGoldMound.center, northMossMound.center, eastEpiphyteMound.center, eastPavMound.center };
            SetupCinematicUrpLighting(siteBounds, moundCenters, waterWall, pavilionWall, inwardDir, wallSideDir);

            // 4. Visitante caminable (WASD + Mouse + OpenXR Quest VR) + 6 atajos de camara (teclas 1-6)
            Vector3 pAcceso = entryCurb.center + inwardDir * 2.2f;
            pAcceso.y = 0.04f;
            Vector3 tAcceso = centralMound.center + Vector3.up * 1.45f;

            Vector3 pMuro = Vector3.Lerp(northMossMound.center, waterWall.center, 0.44f) + inwardDir * 3.8f;
            pMuro.y = 0.04f;
            Vector3 tMuro = waterWall.center + inwardDir * 3.5f - wallSideDir * 0.6f;
            tMuro.y = 2.15f;

            Vector3 pMonticulos = centralMound.center - inwardDir * 4.5f + wallSideDir * 4.4f;
            pMonticulos.y = 0.04f;
            Vector3 tMonticulos = eastEpiphyteMound.center + Vector3.up * 1.45f;

            Vector3 pOrquideas = centralMound.center - wallSideDir * 3.15f - inwardDir * 0.8f;
            pOrquideas.y = 0.04f;
            Vector3 tOrquideas = centralMound.center - wallSideDir * 0.9f + Vector3.up * 1.18f;

            Vector3 pPabellon = pavilionWall.center - inwardDir * 4.2f - wallSideDir * 2.2f;
            pPabellon.y = 0.04f;
            Vector3 tPabellon = centralMound.center + wallSideDir * 0.8f + Vector3.up * 1.65f;

            Vector3 pBoveda = centralMound.center + wallSideDir * 4.2f + inwardDir * 2.0f;
            pBoveda.y = 0.04f;
            Vector3 tBoveda = centralMound.center - wallSideDir * 1.0f + Vector3.up * 5.6f;

            var player = new GameObject("Visitante_AlmaDelBosque");
            player.transform.position = pAcceso;
            Vector3 lookFlat = tAcceso - (pAcceso + Vector3.up * 1.65f);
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
            camGo.transform.localPosition = Vector3.up * 1.65f;
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.15f;
            cam.farClipPlane = 220f;
            cam.fieldOfView = 58f;
            cam.allowHDR = true;
            var urpCam = camGo.AddComponent<UniversalAdditionalCameraData>();
            urpCam.renderPostProcessing = true;
            urpCam.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            urpCam.antialiasingQuality = AntialiasingQuality.High;
            camGo.AddComponent<AudioListener>();

            var recorrido = player.AddComponent<RecorridoAlmaDelBosque>();
            recorrido.eyes = camGo.transform;
            recorrido.spawnPosition = pAcceso;
            recorrido.spawnYaw = player.transform.eulerAngles.y;
            recorrido.viewpoints = new[] { pAcceso, pMuro, pMonticulos, pOrquideas, pPabellon, pBoveda };
            recorrido.viewTargets = new[] { tAcceso, tMuro, tMonticulos, tOrquideas, tPabellon, tBoveda };

            // 5. Guardar escena y registrar Build Settings
            EditorSceneManager.SaveScene(scene, ScenePath);
            RegisterSceneInBuildSettings(ScenePath);
            if (File.Exists("Assets/SieteCuartos/Mirador.unity"))
                RegisterSceneInBuildSettings("Assets/SieteCuartos/Mirador.unity");
            AssetDatabase.SaveAssets();

            // Actualizar Reflection Probes antes de las capturas
            foreach (var probe in UnityEngine.Object.FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None))
                probe.RenderProbe();

            // 6. Capturas URP en tiempo real (6 vistas clave del santuario mejorado!)
            CaptureView(cam, pAcceso + Vector3.up * 1.70f, tAcceso, ViewsDir + "01_Acceso.png", 60f);
            CaptureView(cam, pMuro + Vector3.up * 1.65f, tMuro, ViewsDir + "02_MuroAgua.png", 60f);
            CaptureView(cam, pMonticulos + Vector3.up * 1.72f, tMonticulos, ViewsDir + "03_MonticulosCaminos.png", 60f);
            CaptureView(cam, pOrquideas + Vector3.up * 1.48f, tOrquideas, ViewsDir + "04_OrquideasCloseup.png", 44f);
            CaptureView(cam, pPabellon + Vector3.up * 1.78f, tPabellon, ViewsDir + "05_PabellonCerrado.png", 62f);
            CaptureView(cam, pBoveda + Vector3.up * 1.45f, tBoveda, ViewsDir + "06_BovedaLucernario.png", 68f);

            // Restaurar transformacion de camara en el visitante
            camGo.transform.localPosition = Vector3.up * 1.65f;
            camGo.transform.localRotation = Quaternion.identity;
            cam.fieldOfView = 58f;
            EditorSceneManager.SaveScene(scene, ScenePath);

            if (SceneView.lastActiveSceneView != null)
            {
                SceneView.lastActiveSceneView.LookAt(
                    centralMound.center + Vector3.up * 1.5f,
                    Quaternion.LookRotation((centralMound.center - pAcceso).normalized, Vector3.up),
                    14f
                );
                SceneView.lastActiveSceneView.Repaint();
            }

            File.WriteAllText(
                StatusMarker,
                $"ALMA_DEL_BOSQUE_URP_V3_OK\nRenderers: {rendererCount}\nOrchidMeshes: {orchidMeshCount}\nSiteBounds: {siteBounds}\nCentralMound: {centralMound.center}\nEastEpiphyte: {eastEpiphyteMound.center}\nWaterWall: {waterWall.center}\n"
            );
            AssetDatabase.Refresh();
            Debug.Log($"[AlmaDelBosque URP v3] Escena reconstruida en {ScenePath} ({rendererCount} renderers, {orchidMeshCount} mallas de orquideas).");
        }

        private static void ConfigureAllTextures()
        {
            ConfigureFolderTextures(TexDir);
            ConfigureFolderTextures(BotTexDir);

            // Configurar HDRI panoramico 2K
            string hdriPath = TexDir + "Cielo_Andino_HDRI.exr";
            var hdriImp = AssetImporter.GetAtPath(hdriPath) as TextureImporter;
            if (hdriImp != null)
            {
                bool ch = false;
                if (hdriImp.textureType != TextureImporterType.Default) { hdriImp.textureType = TextureImporterType.Default; ch = true; }
                if (hdriImp.textureShape != TextureImporterShape.Texture2D) { hdriImp.textureShape = TextureImporterShape.Texture2D; ch = true; }
                if (hdriImp.sRGBTexture) { hdriImp.sRGBTexture = false; ch = true; }
                if (hdriImp.maxTextureSize != 2048) { hdriImp.maxTextureSize = 2048; ch = true; }
                if (ch) hdriImp.SaveAndReimport();
            }
        }

        private static void ConfigureFolderTextures(string dir)
        {
            if (!Directory.Exists(dir)) return;
            var files = new List<string>();
            files.AddRange(Directory.GetFiles(dir, "*.png"));
            files.AddRange(Directory.GetFiles(dir, "*.jpg"));

            foreach (var file in files)
            {
                string assetPath = file.Replace('\\', '/');
                var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                if (importer == null) continue;

                string lower = assetPath.ToLowerInvariant();
                bool isNormal = lower.Contains("_normal.") || lower.Contains("_nor_gl");
                bool isLinear = lower.Contains("_ao.") || lower.Contains("_smoothness.") || lower.Contains("_rough") || lower.Contains("_arm_") || lower.Contains("_trans.");
                bool isCutout = lower.Contains("fernfrond_albedo") || lower.Contains("tropicalleaf_albedo") || lower.Contains("canopycluster_albedo");
                bool isPetal = lower.Contains("orchid_") || lower.Contains("bromeliad_");

                bool changed = false;
                var wantedType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                if (importer.textureType != wantedType) { importer.textureType = wantedType; changed = true; }

                bool wantedSrgb = !(isNormal || isLinear);
                if (importer.sRGBTexture != wantedSrgb) { importer.sRGBTexture = wantedSrgb; changed = true; }

                var wantedWrap = (isCutout || isPetal) ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                if (importer.wrapMode != wantedWrap) { importer.wrapMode = wantedWrap; changed = true; }

                if (!importer.mipmapEnabled) { importer.mipmapEnabled = true; changed = true; }
                if (importer.anisoLevel != 8) { importer.anisoLevel = 8; changed = true; }

                if (isCutout)
                {
                    if (!importer.alphaIsTransparency) { importer.alphaIsTransparency = true; changed = true; }
                    if (!importer.mipMapsPreserveCoverage) { importer.mipMapsPreserveCoverage = true; changed = true; }
                    if (Mathf.Abs(importer.alphaTestReferenceValue - 0.40f) > 0.02f) { importer.alphaTestReferenceValue = 0.40f; changed = true; }
                }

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
            if (importer.importTangents != ModelImporterTangents.CalculateMikk) { importer.importTangents = ModelImporterTangents.CalculateMikk; changed = true; }
            if (changed) importer.SaveAndReimport();
        }

        private static Dictionary<string, Material> BuildUrpPalette()
        {
            var dict = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
            Texture2D LoadTex(string rel) => AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + rel);

            // PBR 2K arquitectonicos y naturales (con Albedo + Normal + AO + Smoothness!)
            dict["herringbone_paver"] = MakeUrpPbr("Adoquin_EspinaPescado", "#F4EFE7", 0.32f, 0.0f,
                LoadTex("Herringbone_Albedo.png"), LoadTex("Herringbone_Normal.png"), LoadTex("Herringbone_AO.png"), LoadTex("Herringbone_Smoothness.png"), 1.0f, 0.72f);
            dict["chiseled_stone"] = MakeUrpPbr("Piedra_Cincelada", "#DDD7CC", 0.24f, 0.0f,
                LoadTex("ChiseledStone_Albedo.png"), LoadTex("ChiseledStone_Normal.png"), LoadTex("ChiseledStone_AO.png"), LoadTex("ChiseledStone_Smoothness.png"), 1.0f, 0.92f);
            dict["concrete_light"] = MakeUrpPbr("Concreto_Liso", "#E6E3DC", 0.26f, 0.0f,
                LoadTex("Concrete_Albedo.png"), LoadTex("Concrete_Normal.png"), LoadTex("Concrete_AO.png"), LoadTex("Concrete_Smoothness.png"), 1.0f, 0.35f);
            dict["concrete_plinth"] = MakeUrpPbr("Concreto_Zocalo", "#DCD9D0", 0.28f, 0.0f,
                LoadTex("Concrete_Albedo.png"), LoadTex("Concrete_Normal.png"), LoadTex("Concrete_AO.png"), LoadTex("Concrete_Smoothness.png"), 1.0f, 0.38f);
            dict["stucco_concrete"] = MakeUrpPbr("Concreto_Estuco", "#E3E2DC", 0.22f, 0.0f,
                LoadTex("Concrete_Albedo.png"), LoadTex("Concrete_Normal.png"), LoadTex("Concrete_AO.png"), LoadTex("Concrete_Smoothness.png"), 1.0f, 0.42f);
            dict["brushed_concrete"] = MakeUrpPbr("Concreto_Escobillado", "#D4D2CC", 0.24f, 0.0f,
                LoadTex("BrushedConcrete_Albedo.png"), LoadTex("BrushedConcrete_Normal.png"), LoadTex("BrushedConcrete_AO.png"), LoadTex("BrushedConcrete_Smoothness.png"), 1.0f, 0.45f);
            dict["mortar_rim"] = MakeUrpPbr("Borde_Mortero", "#ABA89E", 0.18f, 0.0f,
                LoadTex("BrushedConcrete_Albedo.png"), LoadTex("BrushedConcrete_Normal.png"), LoadTex("BrushedConcrete_AO.png"), null, 1.2f, 0.55f);
            dict["earth_plinth"] = MakeUrpPbr("Plinto_Base", "#34322E", 0.10f, 0.0f);
            dict["shadow_concrete"] = MakeUrpPbr("Zocalo_Sombra", "#252523", 0.12f, 0.0f);
            dict["water_bed_ochre"] = MakeUrpPbr("Fondo_Canal_Ocre", "#7D6C3E", 0.22f, 0.0f,
                LoadTex("BrushedConcrete_Albedo.png"), LoadTex("BrushedConcrete_Normal.png"), null, null, 0.8f, 0.35f);
            dict["dark_substrate"] = MakeUrpPbr("Sustrato_Oscuro", "#5C4D3E", 0.14f, 0.0f,
                LoadTex("ForestSoil_Albedo.png"), LoadTex("ForestSoil_Normal.png"), LoadTex("ForestSoil_AO.png"), null, 1.4f, 0.80f);
            dict["dark_soil"] = dict["dark_substrate"];
            dict["pavilion_dark"] = MakeUrpPbr("Pabellon_Oscuro", "#3D3A40", 0.34f, 0.14f,
                LoadTex("BrushedConcrete_Albedo.png"), LoadTex("BrushedConcrete_Normal.png"), LoadTex("BrushedConcrete_AO.png"), null, 0.7f, 0.30f);
            dict["pavilion_seam"] = MakeUrpPbr("Pabellon_Dilatacion", "#1B1A1E", 0.25f, 0.20f);

            // Metales, Corten y Madera Cedro
            dict["steel_dark"] = MakeUrpPbr("Acero_Celosia", "#23262A", 0.56f, 0.86f);
            dict["gate_charcoal"] = MakeUrpPbr("Porton_Grafito", "#28282A", 0.50f, 0.80f);
            dict["steel_pin"] = MakeUrpPbr("Perno_Acero", "#A5A9AE", 0.76f, 0.92f);
            dict["corten_dark"] = MakeUrpPbr("Acero_Corten_Placas", "#9A624B", 0.38f, 0.52f,
                LoadTex("Corten_Albedo.png"), LoadTex("Corten_Normal.png"), LoadTex("Corten_AO.png"), LoadTex("Corten_Smoothness.png"), 1.0f, 0.65f);
            dict["sign_brass"] = MakeUrpPbr("Bronce_Letras", "#D4B684", 0.68f, 0.84f);
            dict["wood_warm"] = MakeUrpPbr("Madera_Mesa", "#D6A87A", 0.42f, 0.0f,
                LoadTex("Wood_Albedo.png"), LoadTex("Wood_Normal.png"), LoadTex("Wood_AO.png"), LoadTex("Wood_Smoothness.png"), 1.0f, 0.55f);
            dict["terracotta"] = MakeUrpPbr("Terracota", "#B85C3A", 0.24f, 0.0f,
                LoadTex("Concrete_Albedo.png"), LoadTex("Concrete_Normal.png"), null, null, 1.5f, 0.40f);

            // Musgos, cortezas y laderas andinas
            dict["moss_cushion"] = MakeUrpPbr("Musgo_Zocalo", "#B8D8A0", 0.16f, 0.0f,
                LoadTex("Moss_Albedo.png"), LoadTex("Moss_Normal.png"), null, null, 1.4f, 0.85f);
            dict["moss_bright"] = dict["moss_cushion"];
            dict["moss_totem"] = MakeUrpPbr("Totem_Musgo", "#9AC084", 0.14f, 0.0f,
                LoadTex("Moss_Albedo.png"), LoadTex("Moss_Normal.png"), null, null, 1.8f, 0.95f);
            dict["tree_bark_dark"] = MakeUrpPbr("Corteza_Arbol", "#B8B0A6", 0.14f, 0.0f,
                LoadTex("TreeBark_Albedo.png"), LoadTex("TreeBark_Normal.png"), LoadTex("TreeBark_AO.png"), null, 1.4f, 0.90f);
            dict["fern_bark"] = MakeUrpPbr("Tronco_Helecho", "#9C8E7C", 0.12f, 0.0f,
                LoadTex("TreeBark_Albedo.png"), LoadTex("TreeBark_Normal.png"), LoadTex("TreeBark_AO.png"), null, 2.0f, 0.85f);
            dict["backdrop_hill"] = MakeUrpPbr("Ladera_LaCeja", "#608652", 0.10f, 0.0f,
                LoadTex("Moss_Albedo.png"), LoadTex("Moss_Normal.png"), null, null, 12.0f, 0.50f);

            // Cubierta bioclimatica, cerramiento de vidrio translucido, polisombra, LED y agua
            dict["roof_opaque_white"] = MakeUrpPbr("Techo_Blanco_Opaco", "#F0EDE5", 0.26f, 0.0f);

            var poly = MakeUrpPbr("Techo_Policarbonato", "#DDF0FA", 0.88f, 0.04f, null, LoadTex("Polycarb_Normal.png"), null, null, 2.2f, 0.42f);
            SetUrpTransparent(poly, new Color(0.86f, 0.94f, 0.98f, 0.24f));
            dict["roof_polycarb"] = poly;

            var glass = MakeUrpPbr("Vidrio_Invernadero", "#E0F2EE", 0.95f, 0.06f);
            SetUrpTransparent(glass, new Color(0.85f, 0.95f, 0.92f, 0.18f));
            dict["glass_conservatory"] = glass;

            var poli = MakeUrpPbr("Polisombra_Negra", "#111417", 0.14f, 0.0f);
            SetUrpTransparent(poli, new Color(0.06f, 0.08f, 0.09f, 0.22f));
            dict["polisombra_black"] = poli;

            var led = MakeUrpPbr("LED_Calido_Flotante", "#FFF4D6", 0.85f, 0.0f);
            led.EnableKeyword("_EMISSION");
            led.SetColor("_EmissionColor", new Color(1.0f, 0.79f, 0.44f) * 3.8f);
            led.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            dict["led_warm"] = led;

            var water = MakeUrpPbr("Agua_Canal_URP", "#7B7844", 0.97f, 0.06f, null, LoadTex("Water_Normal.png"), null, null, 1.4f, 0.25f);
            SetUrpTransparent(water, new Color(0.45f, 0.48f, 0.28f, 0.64f));
            dict["shallow_water"] = water;

            // =========================================================================
            // ORQUIDEAS HEROE COLOMBIANAS (Shader URP Custom: BotanicalSSS + Brisa!)
            // =========================================================================
            dict["orchid_cattleya_petal"] = MakeBotanicalSSS("Orquidea_Cattleya_Petalo",
                LoadTex("Orchid_Cattleya_Petal_Albedo.png"), LoadTex("Orchid_Cattleya_Petal_Normal.png"),
                Color.white, new Color(1.0f, 0.80f, 0.96f), 0.95f, 0.56f, 0.011f, false);

            dict["orchid_cattleya_lip"] = MakeBotanicalSSS("Orquidea_Cattleya_Labelo",
                LoadTex("Orchid_Cattleya_Lip_Albedo.png"), LoadTex("Orchid_Cattleya_Lip_Normal.png"),
                Color.white, new Color(1.0f, 0.78f, 0.42f), 1.05f, 0.50f, 0.011f, false);

            dict["orchid_phal_white"] = MakeBotanicalSSS("Orquidea_Phal_Blanca",
                LoadTex("Orchid_Phal_White_Albedo.png"), LoadTex("Orchid_Phal_Normal.png"),
                Color.white, new Color(1.0f, 0.98f, 0.90f), 1.15f, 0.62f, 0.014f, false);

            dict["orchid_phal_magenta"] = MakeBotanicalSSS("Orquidea_Phal_Magenta",
                LoadTex("Orchid_Phal_Magenta_Albedo.png"), LoadTex("Orchid_Phal_Normal.png"),
                Color.white, new Color(1.0f, 0.45f, 0.82f), 1.00f, 0.58f, 0.014f, false);

            dict["orchid_phal_lip"] = MakeBotanicalSSS("Orquidea_Phal_Labelo",
                LoadTex("Orchid_Phal_Lip_Albedo.png"), LoadTex("Orchid_Phal_Normal.png"),
                Color.white, new Color(1.0f, 0.75f, 0.35f), 0.92f, 0.55f, 0.014f, false);

            dict["orchid_oncidium_gold"] = MakeBotanicalSSS("Orquidea_Oncidium_Oro",
                LoadTex("Orchid_Oncidium_Gold_Albedo.png"), LoadTex("Orchid_Phal_Normal.png"),
                Color.white, new Color(1.0f, 0.92f, 0.30f), 1.20f, 0.56f, 0.018f, false);

            dict["orchid_miltoniopsis"] = MakeBotanicalSSS("Orquidea_Miltoniopsis",
                LoadTex("Orchid_Miltoniopsis_Albedo.png"), LoadTex("Orchid_Cattleya_Petal_Normal.png"),
                Color.white, new Color(1.0f, 0.52f, 0.66f), 0.95f, 0.48f, 0.012f, false);

            dict["orchid_masdevallia"] = MakeBotanicalSSS("Orquidea_Masdevallia",
                LoadTex("Orchid_Masdevallia_Albedo.png"), LoadTex("Orchid_Phal_Normal.png"),
                Color.white, new Color(1.0f, 0.58f, 0.18f), 1.25f, 0.60f, 0.013f, false);

            dict["orchid_leaf"] = MakeBotanicalSSS("Orquidea_Hoja",
                LoadTex("Orchid_Leaf_Albedo.png"), LoadTex("Orchid_Leaf_Normal.png"),
                Color.white, new Color(0.65f, 0.95f, 0.42f), 0.65f, 0.62f, 0.008f, false);

            dict["orchid_stem"] = MakeBotanicalSSS("Orquidea_Tallo",
                null, null, Hex("#386624"), new Color(0.65f, 0.95f, 0.42f), 0.45f, 0.45f, 0.010f, false);

            dict["orchid_root"] = MakeUrpPbr("Orquidea_RaizAerea", "#AAB498", 0.22f, 0.0f);

            // Bromelias, Helechos Arboreos y Copas del Bosque Nuboso (con Alpha Clipping + SSS!)
            dict["bromeliad_leaf"] = MakeBotanicalSSS("Bromelia_Hoja",
                LoadTex("Bromeliad_Leaf_Albedo.png"), LoadTex("Orchid_Leaf_Normal.png"),
                Color.white, new Color(0.65f, 0.95f, 0.42f), 0.65f, 0.58f, 0.008f, false);

            dict["bromeliad_crimson"] = MakeBotanicalSSS("Bromelia_Roja",
                LoadTex("Bromeliad_Bract_Albedo.png"), LoadTex("Orchid_Leaf_Normal.png"),
                Color.white, new Color(1.0f, 0.42f, 0.30f), 1.05f, 0.60f, 0.009f, false);

            dict["fern_frond"] = MakeBotanicalSSS("Helecho_Fronda",
                LoadTex("FernFrond_Albedo.png"), LoadTex("FernFrond_Normal.png"),
                Color.white, new Color(0.75f, 1.0f, 0.42f), 0.95f, 0.48f, 0.020f, true, 0.36f);

            dict["tropical_broad"] = MakeBotanicalSSS("Follaje_Tropical",
                LoadTex("TropicalLeaf_Albedo.png"), LoadTex("TropicalLeaf_Normal.png"),
                Color.white, new Color(0.62f, 0.95f, 0.45f), 0.72f, 0.60f, 0.014f, true, 0.40f);

            dict["canopy_leaves"] = MakeBotanicalSSS("Copa_BosqueNuboso",
                LoadTex("CanopyCluster_Albedo.png"), LoadTex("CanopyCluster_Normal.png"),
                Color.white, new Color(0.68f, 0.95f, 0.40f), 0.85f, 0.36f, 0.028f, true, 0.38f);

            // Escaneos Fotogrametricos CC0 Reales (PolyHaven: Helechos, Anturios, Calatheas, Rocas Musgosas, Troncos!)
            dict["ph_fern_02"] = MakeBotanicalSSS("Scan_Helecho_Real",
                LoadTex("Botanica/fern_02_diff_1k.jpg"), LoadTex("Botanica/fern_02_nor_gl_1k.jpg"),
                new Color(1.06f, 1.12f, 1.02f), new Color(0.72f, 1.0f, 0.42f), 0.85f, 0.48f, 0.014f, false);

            dict["ph_anthurium"] = MakeBotanicalSSS("Scan_Anturio_Real",
                LoadTex("Botanica/anthurium_botany_01_diff_1k.jpg"), LoadTex("Botanica/anthurium_botany_01_nor_gl_1k.jpg"),
                new Color(1.08f, 1.14f, 1.05f), new Color(0.65f, 0.95f, 0.42f), 0.72f, 0.62f, 0.010f, false);

            dict["ph_calathea"] = MakeBotanicalSSS("Scan_Calathea_Real",
                LoadTex("Botanica/calathea_orbifolia_01_diff_1k.jpg"), LoadTex("Botanica/calathea_orbifolia_01_nor_gl_1k.jpg"),
                new Color(1.06f, 1.12f, 1.05f), new Color(0.68f, 0.95f, 0.48f), 0.75f, 0.56f, 0.010f, false);

            dict["ph_rock_moss"] = MakeUrpPbr("Scan_Roca_Musgosa", "#E8ECE2", 0.22f, 0.0f,
                LoadTex("Botanica/rock_moss_set_01_diff_1k.jpg"), LoadTex("Botanica/rock_moss_set_01_nor_gl_1k.jpg"), null, null, 1.0f, 0.88f);

            dict["ph_dead_trunk"] = MakeUrpPbr("Scan_Tronco_Epifitas", "#DED8CE", 0.16f, 0.0f,
                LoadTex("Botanica/dead_tree_trunk_diff_1k.jpg"), LoadTex("Botanica/dead_tree_trunk_nor_gl_1k.jpg"), null, null, 1.0f, 0.90f);

            dict["ph_dry_branch"] = MakeUrpPbr("Scan_Rama_Epifitas", "#DDD6CC", 0.18f, 0.0f,
                LoadTex("Botanica/dry_branches_medium_01_diff_1k.jpg"), LoadTex("Botanica/dry_branches_medium_01_nor_gl_1k.jpg"), null, null, 1.0f, 0.85f);

            dict["ph_potted_04"] = MakeUrpPbr("Scan_Maceta_Botanica", "#ECECE6", 0.36f, 0.0f,
                LoadTex("Botanica/potted_plant_04_diff_1k.jpg"), LoadTex("Botanica/potted_plant_04_nor_gl_1k.jpg"), null, null, 1.0f, 0.75f);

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
                if (clean.Contains(kv.Key))
                    return kv.Value;
            }
            foreach (var kv in palette)
            {
                if (objName.Contains(kv.Key))
                    return kv.Value;
            }

            if (objName.Contains("polycarb")) return palette["roof_polycarb"];
            if (objName.Contains("glass")) return palette["glass_conservatory"];
            if (objName.Contains("polisombra")) return palette["polisombra_black"];
            if (objName.Contains("water_surface")) return palette["shallow_water"];
            if (objName.Contains("led")) return palette["led_warm"];
            if (objName.Contains("stone")) return palette["chiseled_stone"];
            if (objName.Contains("paver")) return palette["herringbone_paver"];
            if (objName.Contains("truss") || objName.Contains("column") || objName.Contains("mullion")) return palette["steel_dark"];
            return palette["concrete_light"];
        }

        private static bool ShouldHaveCollider(string n)
        {
            if (n.Contains("paver") || n.Contains("gravel") || n.Contains("apron") || n.Contains("curb")) return true;
            if (n.Contains("plinth") || n.Contains("wall") || n.Contains("gate") || n.Contains("dado")) return true;
            if (n.Contains("water_basin") || n.Contains("water_organic_rim") || n.Contains("furniture") || n.Contains("totem")) return true;
            if (n.Contains("soil") && n.Contains("mound")) return true;
            return false;
        }

        private static void SetupCinematicUrpLighting(Bounds site, Vector3[] moundCenters, Bounds waterWall, Bounds pavilionWall, Vector3 inwardDir, Vector3 wallSideDir)
        {
            var lightRoot = new GameObject("Iluminacion_Andina_V3").transform;

            // 1. Sol matutino andino (La Ceja, 2.100m): calido, suave, proyectando bandas de luz filtrada sobre los monticulos
            var sunGo = new GameObject("Sol_LaCeja_Andino");
            sunGo.transform.SetParent(lightRoot);
            sunGo.transform.rotation = Quaternion.Euler(43f, 214f, 0f);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = Hex("#FFF3DE");
            sun.intensity = 2.15f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.72f;
            sun.shadowBias = 0.05f;
            sun.shadowNormalBias = 0.45f;
            var sunUrp = sunGo.AddComponent<UniversalAdditionalLightData>();
            sunUrp.usePipelineSettings = true;
            RenderSettings.sun = sun;

            // 2. Luz de rebote suave del bosque nuboso (elimina sombras negras duras bajo los helechos y monticulos)
            var bounceGo = new GameObject("Rebote_BosqueNuboso");
            bounceGo.transform.SetParent(lightRoot);
            bounceGo.transform.rotation = Quaternion.Euler(35f, 34f, 0f);
            var bounce = bounceGo.AddComponent<Light>();
            bounce.type = LightType.Directional;
            bounce.color = Hex("#CBE4F2");
            bounce.intensity = 0.34f;
            bounce.shadows = LightShadows.None;

            // 3. Luces calidas arquitectonicas bajo los 5 monticulos (resaltando el LED flotante) + acentos suaves sobre orquideas!
            for (int i = 0; i < moundCenters.Length; i++)
            {
                Vector3 mc = moundCenters[i];
                // Dos luces bajas de borde LED flotante a cada lado del monticulo
                for (int s = -1; s <= 1; s += 2)
                {
                    var ledPtGo = new GameObject($"LED_Monticulo_{i + 1}_{(s > 0 ? "A" : "B")}");
                    ledPtGo.transform.SetParent(lightRoot);
                    ledPtGo.transform.position = new Vector3(mc.x, 0.14f, mc.z) + wallSideDir * (s * 2.1f);
                    var pt = ledPtGo.AddComponent<Light>();
                    pt.type = LightType.Point;
                    pt.color = Hex("#FFC870");
                    pt.range = 4.2f;
                    pt.intensity = 0.95f;
                    pt.shadows = LightShadows.None;
                }

                // Luz cenital calida suave tipo joyeria botanica resaltando las orquideas del monticulo
                var keyGo = new GameObject($"Acento_Orquideas_{i + 1}");
                keyGo.transform.SetParent(lightRoot);
                keyGo.transform.position = new Vector3(mc.x, 3.1f, mc.z);
                var kl = keyGo.AddComponent<Light>();
                kl.type = LightType.Point;
                kl.color = Hex("#FFF4DF");
                kl.range = 6.5f;
                kl.intensity = 1.45f;
                kl.shadows = LightShadows.None;
            }

            // Banadores calidos suaves en el Pabellon de Conservacion Este y Muro de Piedra Norte
            for (int k = -1; k <= 1; k++)
            {
                var pGo = new GameObject($"Bano_Pabellon_{k + 2}");
                pGo.transform.SetParent(lightRoot);
                pGo.transform.position = pavilionWall.center - inwardDir * 1.4f + wallSideDir * (k * 6.3f) + Vector3.up * 1.3f;
                var pl = pGo.AddComponent<Light>();
                pl.type = LightType.Point;
                pl.color = Hex("#FFD494");
                pl.range = 7.5f;
                pl.intensity = 1.6f;
                pl.shadows = LightShadows.None;

                var wGo = new GameObject($"Bano_MuroPiedra_{k + 2}");
                wGo.transform.SetParent(lightRoot);
                wGo.transform.position = waterWall.center - wallSideDir * 2.4f + inwardDir * (k * 9.0f) + Vector3.up * 0.4f;
                var wl = wGo.AddComponent<Light>();
                wl.type = LightType.Point;
                wl.color = Hex("#FFE9C8");
                wl.range = 9.0f;
                wl.intensity = 1.35f;
                wl.shadows = LightShadows.None;
            }

            // 4. Rayos de Sol Volumetricos suaves bajando desde la boveda de policarbonato sobre los monticulos!
            CreateVolumetricSunbeams(lightRoot, moundCenters, sunGo.transform.forward);

            // 5. Particulas sutiles de bruma andina y polen iluminado flotando en el invernadero
            CreateHumidMistParticles(lightRoot, site);

            // 6. Tres Reflection Probes con Box Projection a lo largo del invernadero para reflejos reales en agua, vidrio y petalos
            for (int pi = -1; pi <= 1; pi++)
            {
                var probeGo = new GameObject($"ReflectionProbe_Galeria_{pi + 2}");
                probeGo.transform.SetParent(lightRoot);
                probeGo.transform.position = site.center + inwardDir * (pi * 11.5f) + Vector3.up * 3.2f;
                var probe = probeGo.AddComponent<ReflectionProbe>();
                probe.mode = ReflectionProbeMode.Realtime;
                probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
                probe.boxProjection = true;
                probe.size = new Vector3(16f, 11f, 28f);
                probe.intensity = 0.95f;
                probe.resolution = 256;
            }

            // 7. Rejilla de Light Probes cubriendo todo el recorrido para GI suave en las orquideas dinamicas
            var lpGo = new GameObject("LightProbes_Orquideario");
            lpGo.transform.SetParent(lightRoot);
            var lpg = lpGo.AddComponent<LightProbeGroup>();
            var probePositions = new List<Vector3>();
            for (int ix = -4; ix <= 4; ix++)
            {
                for (int iz = -2; iz <= 2; iz++)
                {
                    foreach (float py in new[] { 0.65f, 1.95f, 3.85f })
                    {
                        Vector3 p = site.center + inwardDir * (ix * 4.2f) + wallSideDir * (iz * 4.8f);
                        p.y = py;
                        probePositions.Add(p);
                    }
                }
            }
            lpg.probePositions = probePositions.ToArray();

            // 8. Global Volume URP (ACES + Bloom sutil + Balance Calido Humedo + Vignette cinematografica)
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, VolumeProfilePath);
            }
            if (!profile.TryGet<Bloom>(out var bloom)) bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.12f);
            bloom.intensity.Override(0.32f);
            bloom.scatter.Override(0.68f);

            if (!profile.TryGet<Tonemapping>(out var tone)) tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);

            if (!profile.TryGet<ColorAdjustments>(out var ca)) ca = profile.Add<ColorAdjustments>(true);
            ca.postExposure.Override(0.10f);
            ca.contrast.Override(8f);
            ca.saturation.Override(10f);

            if (!profile.TryGet<WhiteBalance>(out var wb)) wb = profile.Add<WhiteBalance>(true);
            wb.temperature.Override(4f);
            wb.tint.Override(-2f);

            if (!profile.TryGet<Vignette>(out var vig)) vig = profile.Add<Vignette>(true);
            vig.intensity.Override(0.14f);
            vig.smoothness.Override(0.45f);
            EditorUtility.SetDirty(profile);

            var volGo = new GameObject("Global Volume");
            volGo.transform.SetParent(lightRoot);
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = profile;

            // 9. Skybox HDRI 2K del Bosque Andino (con fallback procedural luminoso)
            var hdriTex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "Cielo_Andino_HDRI.exr");
            var panoShader = Shader.Find("Skybox/Panoramic");
            if (hdriTex != null && panoShader != null)
            {
                var skyMat = CreateOrLoadMat("Cielo_LaCeja", panoShader);
                skyMat.SetTexture("_MainTex", hdriTex);
                skyMat.SetFloat("_Exposure", 1.15f);
                skyMat.SetFloat("_Rotation", 145f);
                skyMat.SetColor("_Tint", new Color(0.95f, 0.98f, 1.0f));
                EditorUtility.SetDirty(skyMat);
                RenderSettings.skybox = skyMat;
            }
            else
            {
                var skyShader = Shader.Find("Skybox/Procedural");
                if (skyShader != null)
                {
                    var skyMat = CreateOrLoadMat("Cielo_LaCeja", skyShader);
                    skyMat.SetFloat("_SunDisk", 2f);
                    skyMat.SetFloat("_SunSize", 0.035f);
                    skyMat.SetFloat("_AtmosphereThickness", 0.85f);
                    skyMat.SetColor("_SkyTint", Hex("#7AB0DC"));
                    skyMat.SetColor("_GroundColor", Hex("#3F5A36"));
                    skyMat.SetFloat("_Exposure", 1.25f);
                    EditorUtility.SetDirty(skyMat);
                    RenderSettings.skybox = skyMat;
                }
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Hex("#A6CBE8");
            RenderSettings.ambientEquatorColor = Hex("#8FA38B");
            RenderSettings.ambientGroundColor = Hex("#525846");
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = Hex("#C6DACF");
            RenderSettings.fogDensity = 0.0032f;
        }

        private static void CreateVolumetricSunbeams(Transform parent, Vector3[] moundCenters, Vector3 sunForward)
        {
            var shader = Shader.Find("AlmaDelBosque/Sunbeam");
            if (shader == null) return;

            var beamMat = CreateOrLoadMat("Rayos_Sol_Volumetricos", shader);
            beamMat.SetColor("_BeamColor", new Color(1.0f, 0.94f, 0.78f, 0.085f));
            beamMat.SetFloat("_EdgeFade", 2.5f);
            beamMat.SetFloat("_VerticalFade", 1.5f);
            EditorUtility.SetDirty(beamMat);

            // Crear malla de cono hueco suave para cada rayo de luz
            Mesh coneMesh = BuildSunbeamConeMesh(1.3f, 2.8f, 9.2f, 20);
            string meshPath = MatDir + "SunbeamCone.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (existing != null) AssetDatabase.DeleteAsset(meshPath);
            AssetDatabase.CreateAsset(coneMesh, meshPath);

            var beamsRoot = new GameObject("Rayos_De_Sol_Andinos").transform;
            beamsRoot.SetParent(parent);
            Quaternion beamRot = Quaternion.FromToRotation(Vector3.down, sunForward.normalized);

            for (int i = 0; i < moundCenters.Length; i++)
            {
                var go = new GameObject($"Rayo_Sol_{i + 1}");
                go.transform.SetParent(beamsRoot);
                // Posicionar el inicio del haz en el tragaluz superior proyectado hacia cada monticulo
                Vector3 target = moundCenters[i] + Vector3.up * 1.1f;
                go.transform.position = target - sunForward.normalized * 4.6f;
                go.transform.rotation = beamRot;
                var mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = coneMesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = beamMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
        }

        private static Mesh BuildSunbeamConeMesh(float topRadius, float bottomRadius, float height, int segments)
        {
            var mesh = new Mesh { name = "SunbeamCone" };
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            float halfH = height * 0.5f;
            for (int i = 0; i <= segments; i++)
            {
                float u = (float)i / segments;
                float a = u * Mathf.PI * 2f;
                float ca = Mathf.Cos(a);
                float sa = Mathf.Sin(a);
                Vector3 n = new Vector3(ca, 0.15f, sa).normalized;

                verts.Add(new Vector3(ca * topRadius, halfH, sa * topRadius));
                normals.Add(n);
                uvs.Add(new Vector2(u, 1f));

                verts.Add(new Vector3(ca * bottomRadius, -halfH, sa * bottomRadius));
                normals.Add(n);
                uvs.Add(new Vector2(u, 0f));
            }
            for (int i = 0; i < segments; i++)
            {
                int i0 = i * 2;
                tris.Add(i0); tris.Add(i0 + 1); tris.Add(i0 + 3);
                tris.Add(i0); tris.Add(i0 + 3); tris.Add(i0 + 2);
            }
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void CreateHumidMistParticles(Transform parent, Bounds site)
        {
            var go = new GameObject("Particulas_BrumaAndina");
            go.transform.SetParent(parent);
            go.transform.position = site.center + Vector3.up * 3.4f;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.maxParticles = 160;
            main.startLifetime = new ParticleSystem.MinMaxCurve(9f, 16f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.03f, 0.10f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.065f);
            main.startColor = new Color(1.0f, 0.96f, 0.85f, 0.28f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.prewarm = true;

            var emission = ps.emission;
            emission.rateOverTime = 12f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(32f, 5.2f, 20f);

            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.96f, 0.86f), 0f), new GradientColorKey(new Color(0.95f, 1f, 0.92f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.32f, 0.25f), new GradientAlphaKey(0.32f, 0.75f), new GradientAlphaKey(0f, 1f) }
            );
            colLife.color = grad;

            var psr = go.GetComponent<ParticleSystemRenderer>();
            var partShader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");
            if (partShader != null)
            {
                var pmat = CreateOrLoadMat("Particula_PolenAndino", partShader);
                pmat.SetColor("_BaseColor", new Color(1f, 0.96f, 0.84f, 0.35f));
                pmat.SetFloat("_Surface", 1f);
                pmat.SetFloat("_Blend", 2f); // Additive
                pmat.renderQueue = (int)RenderQueue.Transparent;
                EditorUtility.SetDirty(pmat);
                psr.sharedMaterial = pmat;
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

        private static Material MakeUrpPbr(string name, string hex, float smoothness, float metallic,
            Texture2D albedo = null, Texture2D normal = null, Texture2D ao = null, Texture2D metallicSmooth = null,
            float tiling = 1f, float bumpScale = 0.5f)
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
            mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");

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
            if (ao != null)
            {
                mat.SetTexture("_OcclusionMap", ao);
                mat.SetFloat("_OcclusionStrength", 0.65f);
                mat.EnableKeyword("_OCCLUSIONMAP");
            }
            if (metallicSmooth != null)
            {
                mat.SetTexture("_MetallicGlossMap", metallicSmooth);
                mat.SetFloat("_Smoothness", smoothness);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material MakeBotanicalSSS(string name, Texture2D albedo, Texture2D normal, Color tint, Color sssTint,
            float sssStrength, float smoothness, float windAmp, bool alphaClip, float cutoff = 0.40f)
        {
            var shader = Shader.Find("AlmaDelBosque/BotanicalSSS") ?? Shader.Find("Universal Render Pipeline/Lit");
            var mat = CreateOrLoadMat(name, shader);
            mat.SetColor("_BaseColor", tint);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", 0f);
            if (albedo != null)
                mat.SetTexture("_BaseMap", albedo);
            if (normal != null)
            {
                mat.SetTexture("_BumpMap", normal);
                mat.SetFloat("_BumpScale", 0.65f);
                mat.EnableKeyword("_NORMALMAP");
            }
            else
            {
                mat.DisableKeyword("_NORMALMAP");
            }

            if (mat.HasProperty("_TranslucencyColor"))
            {
                mat.SetColor("_TranslucencyColor", sssTint);
                mat.SetFloat("_TranslucencyStrength", sssStrength);
                mat.SetFloat("_TranslucencyPower", 3.0f);
                mat.SetFloat("_TranslucencyDistortion", 0.35f);
                mat.SetFloat("_WrapLighting", 0.36f);
                mat.SetFloat("_WindAmplitude", windAmp);
                mat.SetFloat("_WindSpeed", 1.35f);
            }

            if (alphaClip)
            {
                mat.SetFloat("_AlphaClip", 1f);
                mat.SetFloat("_Cutoff", cutoff);
                mat.EnableKeyword("_ALPHATEST_ON");
                mat.SetOverrideTag("RenderType", "TransparentCutout");
                mat.renderQueue = (int)RenderQueue.AlphaTest;
            }
            else
            {
                mat.SetFloat("_AlphaClip", 0f);
                mat.DisableKeyword("_ALPHATEST_ON");
                mat.SetOverrideTag("RenderType", "Opaque");
                mat.renderQueue = (int)RenderQueue.Geometry;
            }

            mat.enableInstancing = true;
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
