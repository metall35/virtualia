using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SieteCuartos.Editor
{
    public static class ActualizarMiradorURP
    {
        private const string MiradorScene = "Assets/SieteCuartos/Mirador.unity";
        private const string Marker = "Assets/SieteCuartos/urp_upgraded_v1.txt";

        [MenuItem("Siete Cuartos/Actualizar Mirador a URP")]
        public static void UpgradeMiradorToURP()
        {
            var urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null)
            {
                Debug.LogWarning("[SieteCuartos URP] No se encontro Universal Render Pipeline/Lit.");
                return;
            }

            var waterNormal = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/AlmaDelBosque/Texturas/Water_Normal.png");

            // 1. Convertir todos los materiales Standard / SieteCuartos/Agua de SieteCuartos a URP Lit
            string[] guids = AssetDatabase.FindAssets("t:Material", new[] { "Assets/SieteCuartos" });
            int upgraded = 0;

            foreach (var guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null || mat.shader == null) continue;
                string shaderName = mat.shader.name;
                if (shaderName == "Universal Render Pipeline/Lit") continue;

                bool isCustomWater = shaderName.Contains("Agua") || mat.name.ToLowerInvariant().Contains("agua") || mat.name.ToLowerInvariant().Contains("water") || mat.name.ToLowerInvariant().Contains("sea");
                bool isTransparent = mat.HasProperty("_Mode") && mat.GetFloat("_Mode") >= 2f;
                if (mat.name.ToLowerInvariant().Contains("glass") || mat.name.ToLowerInvariant().Contains("vidrio"))
                    isTransparent = true;

                Color color = mat.HasProperty("_Color") ? mat.GetColor("_Color") : Color.white;
                if (isCustomWater && mat.HasProperty("_Shallow"))
                    color = mat.GetColor("_Shallow");

                Texture mainTex = mat.HasProperty("_MainTex") ? mat.GetTexture("_MainTex") : null;
                Vector2 mainScale = mat.HasProperty("_MainTex") ? mat.GetTextureScale("_MainTex") : Vector2.one;
                Texture bumpTex = mat.HasProperty("_BumpMap") ? mat.GetTexture("_BumpMap") : null;
                float bumpScale = mat.HasProperty("_BumpScale") ? mat.GetFloat("_BumpScale") : 0.4f;
                float smoothness = mat.HasProperty("_Glossiness") ? mat.GetFloat("_Glossiness") : 0.3f;
                float metallic = mat.HasProperty("_Metallic") ? mat.GetFloat("_Metallic") : 0f;
                bool hasEmission = mat.IsKeywordEnabled("_EMISSION");
                Color emissionColor = mat.HasProperty("_EmissionColor") ? mat.GetColor("_EmissionColor") : Color.black;

                mat.shader = urpLit;
                mat.SetColor("_BaseColor", color);
                mat.color = color;
                mat.SetFloat("_Smoothness", isCustomWater ? 0.94f : smoothness);
                mat.SetFloat("_Metallic", isCustomWater ? 0.05f : metallic);

                if (mainTex != null)
                {
                    mat.SetTexture("_BaseMap", mainTex);
                    mat.SetTextureScale("_BaseMap", mainScale);
                }
                if (bumpTex != null)
                {
                    mat.SetTexture("_BumpMap", bumpTex);
                    mat.SetTextureScale("_BumpMap", mainScale);
                    mat.SetFloat("_BumpScale", bumpScale);
                    mat.EnableKeyword("_NORMALMAP");
                }
                else if (isCustomWater && waterNormal != null)
                {
                    mat.SetTexture("_BumpMap", waterNormal);
                    mat.SetTextureScale("_BumpMap", Vector2.one * 0.6f);
                    mat.SetFloat("_BumpScale", 0.25f);
                    mat.EnableKeyword("_NORMALMAP");
                }

                if (hasEmission)
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", emissionColor);
                }

                if (isTransparent || isCustomWater)
                {
                    Color tc = color;
                    if (isCustomWater && tc.a > 0.92f) tc.a = 0.78f;
                    mat.SetColor("_BaseColor", tc);
                    mat.color = tc;
                    mat.SetFloat("_Surface", 1f);
                    mat.SetFloat("_Blend", 0f);
                    mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                    mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                    mat.SetFloat("_ZWrite", 0f);
                    mat.SetOverrideTag("RenderType", "Transparent");
                    mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    mat.renderQueue = (int)RenderQueue.Transparent;
                }
                else
                {
                    mat.SetFloat("_Surface", 0f);
                    mat.SetFloat("_ZWrite", 1f);
                    mat.SetOverrideTag("RenderType", "Opaque");
                    mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    mat.renderQueue = (int)RenderQueue.Geometry;
                }

                EditorUtility.SetDirty(mat);
                upgraded++;
            }

            // 2. Actualizar Mirador.unity (agregar UniversalAdditionalCameraData y volver a la escena previa)
            string previousScene = EditorSceneManager.GetActiveScene().path;
            bool hadDirty = EditorSceneManager.GetActiveScene().isDirty;

            if (!hadDirty)
            {
                var scene = EditorSceneManager.OpenScene(MiradorScene, OpenSceneMode.Single);
                foreach (var cam in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
                {
                    var urpCam = cam.GetComponent<UniversalAdditionalCameraData>();
                    if (urpCam == null) urpCam = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
                    urpCam.renderPostProcessing = true;
                }
                EditorSceneManager.SaveScene(scene);

                if (!string.IsNullOrEmpty(previousScene) && File.Exists(previousScene) && previousScene != MiradorScene)
                    EditorSceneManager.OpenScene(previousScene, OpenSceneMode.Single);
            }

            AssetDatabase.SaveAssets();
            File.WriteAllText(Marker, $"MIRADOR_URP_OK\nUpgradedMaterials: {upgraded}\n");
            AssetDatabase.Refresh();
            Debug.Log($"[SieteCuartos URP] {upgraded} materiales actualizados a URP Lit en Mirador.");
        }
    }
}
