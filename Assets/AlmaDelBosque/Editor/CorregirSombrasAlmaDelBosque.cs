using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace AlmaDelBosque.Editor
{
    /// <summary>
    /// Corrige de forma NO destructiva el parpadeo de sombras y Z-fighting en la escena abierta de Alma del Bosque
    /// sin perder ningun ajuste manual de rotacion o posicion que hayas hecho en el Editor.
    /// </summary>
    [InitializeOnLoad]
    public static class CorregirSombrasAlmaDelBosque
    {
        private const string MarkerPath = "Assets/AlmaDelBosque/Vistas/shadows_fixed_v1.txt";
        private static int retries;

        static CorregirSombrasAlmaDelBosque()
        {
            EditorApplication.delayCall += TryAutoFixOnce;
        }

        private static void TryAutoFixOnce()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                if (retries++ < 30)
                    EditorApplication.delayCall += TryAutoFixOnce;
                return;
            }

            if (File.Exists(MarkerPath))
                return;

            var active = SceneManager.GetActiveScene();
            if (!active.IsValid() || !active.name.Contains("AlmaDelBosque"))
                return;

            try
            {
                FixActiveSceneShadows();
            }
            catch (Exception ex)
            {
                Debug.LogError("[AlmaDelBosque] Error corrigiendo sombras: " + ex);
            }
        }

        [MenuItem("Alma del Bosque/Corregir Parpadeo de Sombras (Escena Actual)")]
        public static void FixActiveSceneShadows()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[AlmaDelBosque] Sal del modo Play para aplicar el arreglo de sombras.");
                return;
            }

            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid())
                return;

            int plinthFixed = 0;
            int mossLifted = 0;
            int shadowCastersCleaned = 0;
            int lightsTuned = 0;
            int camerasTuned = 0;

            foreach (var root in scene.GetRootGameObjects())
            {
                // 1. Separar superficies coplanares que causan Z-fighting (parpadeo oscuro sobre el adoquin)
                foreach (var mr in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var go = mr.gameObject;
                    string n = go.name.ToLowerInvariant();

                    // CAUSA PRINCIPAL DEL PARPADEO EN EL PISO: site_plinth y main_paver_deck tenian ambos su cara superior en Y = 0.000m!
                    if (n.Contains("site_plinth"))
                    {
                        if (mr.bounds.max.y > -0.02f)
                        {
                            Undo.RecordObject(go.transform, "Separar site_plinth para eliminar Z-fighting");
                            go.transform.position += Vector3.down * 0.09f;
                            plinthFixed++;
                        }
                        if (mr.shadowCastingMode != ShadowCastingMode.Off)
                        {
                            Undo.RecordObject(mr, "Desactivar sombra en site_plinth");
                            mr.shadowCastingMode = ShadowCastingMode.Off;
                            shadowCastersCleaned++;
                        }
                    }
                    else if (n.Contains("concrete_apron"))
                    {
                        if (mr.bounds.max.y < 0.015f)
                        {
                            Undo.RecordObject(go.transform, "Elevar concrete_apron ligeramente");
                            go.transform.position += Vector3.up * 0.012f;
                        }
                        mr.shadowCastingMode = ShadowCastingMode.Off;
                        shadowCastersCleaned++;
                    }
                    else if (n.Contains("gravel_approach") || n.Contains("water_basin_floor"))
                    {
                        mr.shadowCastingMode = ShadowCastingMode.Off;
                        shadowCastersCleaned++;
                    }
                    else if (n.EndsWith("_moss") || (n.Contains("mound") && n.Contains("moss")))
                    {
                        if (mr.shadowCastingMode != ShadowCastingMode.Off)
                        {
                            Undo.RecordObject(go.transform, "Separar musgo ligeramente del sustrato");
                            go.transform.position += Vector3.up * 0.010f;
                            Undo.RecordObject(mr, "Desactivar sombra propia en musgo");
                            mr.shadowCastingMode = ShadowCastingMode.Off;
                            mossLifted++;
                            shadowCastersCleaned++;
                        }
                    }
                    // Evitar micro-aliasing/parpadeo de sombras de petalos pequenos y colinas lejanas
                    else if (n.Contains("orchid") || n.Contains("andean_enclosing_hills") || n.Contains("water_surface") || n.Contains("polycarb") || n.Contains("glass") || n.Contains("polisombra"))
                    {
                        if (mr.shadowCastingMode != ShadowCastingMode.Off)
                        {
                            Undo.RecordObject(mr, "Optimizar shadow caster anti-parpadeo");
                            mr.shadowCastingMode = ShadowCastingMode.Off;
                            shadowCastersCleaned++;
                        }
                    }
                }

                // 2. Afinar la luz direccional principal para usar los parametros estables 4K del Pipeline URP
                foreach (var light in root.GetComponentsInChildren<Light>(true))
                {
                    if (light.type == LightType.Directional && light.shadows != LightShadows.None)
                    {
                        Undo.RecordObject(light, "Ajustar bias estable del sol");
                        light.shadowBias = 0.05f;
                        light.shadowNormalBias = 0.45f;
                        light.shadowStrength = 0.72f;
                        var uld = light.GetComponent<UniversalAdditionalLightData>();
                        if (uld != null)
                        {
                            Undo.RecordObject(uld, "Usar Pipeline Shadow Settings URP");
                            uld.usePipelineSettings = true;
                        }
                        lightsTuned++;
                    }
                }

                // 3. Aumentar 3x la precision del Z-buffer en la camara (nearClip 0.05 -> 0.15, farClip 500 -> 220)
                foreach (var cam in root.GetComponentsInChildren<Camera>(true))
                {
                    Undo.RecordObject(cam, "Mejorar precision de profundidad de camara");
                    if (cam.nearClipPlane < 0.12f) cam.nearClipPlane = 0.15f;
                    if (cam.farClipPlane > 240f) cam.farClipPlane = 220f;
                    camerasTuned++;
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            if (!string.IsNullOrEmpty(scene.path))
                EditorSceneManager.SaveScene(scene);

            Directory.CreateDirectory(Path.GetDirectoryName(MarkerPath));
            File.WriteAllText(
                MarkerPath,
                $"SHADOW_FLICKER_FIXED_V1\nPlinthFixed: {plinthFixed}\nMossLifted: {mossLifted}\nShadowCastersCleaned: {shadowCastersCleaned}\nLightsTuned: {lightsTuned}\nCamerasTuned: {camerasTuned}\n"
            );
            AssetDatabase.Refresh();
            if (SceneView.lastActiveSceneView != null)
                SceneView.lastActiveSceneView.Repaint();

            Debug.Log($"[AlmaDelBosque] Parpadeo de sombras corregido! Plinth={plinthFixed}, Musgo={mossLifted}, Casters={shadowCastersCleaned}, Luces={lightsTuned}, Camaras={camerasTuned}.");
        }
    }
}
