using System.Collections.Generic;
using System.IO;
using Mandato.Content;
using Mandato.Core;
using Mandato.Infrastructure;
using Mandato.Presentation;
using Mandato.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Mandato.Editor
{
    /// <summary>
    /// Ferramenta idempotente de Editor para gerar os assets padrão da Campanha Eleitoral 2029
    /// e a cena aditiva do Estúdio de TV (<c>Event_ElectionDebate.unity</c>), registrando-a no Build Settings.
    /// </summary>
    public static class ElectionCampaignSetupTool
    {
        private const string ElectionAssetPath = "Assets/_Project/Content/Definitions/ElectionCampaignDefinition.asset";
        private const string TutorialCardPath = "Assets/_Project/Content/Definitions/Cards/Card_Tutorial_Campanha2029.asset";
        private const string EndingsDir = "Assets/_Project/Content/Definitions/Endings";
        private const string DebateScenePath = "Assets/Scenes/MandatoV2/Event_ElectionDebate.unity";

        [MenuItem("Mandato/Configuração/Gerar Assets e Cena da Campanha Eleitoral 2029")]
        public static void GenerateCampaignAssetsAndDebateScene()
        {
            EnsureDirectory("Assets/_Project/Content/Definitions/Cards");
            EnsureDirectory(EndingsDir);
            EnsureDirectory("Assets/Scenes/MandatoV2");

            // 1. Carta-tutorial da campanha
            var tutorialCard = AssetDatabase.LoadAssetAtPath<CardDefinition>(TutorialCardPath);
            if (tutorialCard == null)
            {
                tutorialCard = ElectionCampaignDefinition.CreateDefaultTutorialCard("card_tutorial_campanha_2029");
                AssetDatabase.CreateAsset(tutorialCard, TutorialCardPath);
            }

            // 2. ElectionCampaignDefinition.asset
            var campaignDef = AssetDatabase.LoadAssetAtPath<ElectionCampaignDefinition>(ElectionAssetPath);
            if (campaignDef == null)
            {
                campaignDef = ScriptableObject.CreateInstance<ElectionCampaignDefinition>();
                campaignDef.balance = ElectionBalance.CreateDefault();
                campaignDef.balance.campaignTutorialCard = tutorialCard;
                LinkRealRivalNpcs(campaignDef.balance);
                AssetDatabase.CreateAsset(campaignDef, ElectionAssetPath);
            }
            else if (campaignDef.balance != null)
            {
                bool dirty = false;
                if (campaignDef.balance.campaignTutorialCard == null)
                {
                    campaignDef.balance.campaignTutorialCard = tutorialCard;
                    dirty = true;
                }
                if (LinkRealRivalNpcs(campaignDef.balance))
                {
                    dirty = true;
                }
                if (dirty)
                {
                    EditorUtility.SetDirty(campaignDef);
                }
            }

            // 3. Finais padrão da eleição (Reeleito e Derrota Eleitoral)
            CreateEndingIfMissing(
                Path.Combine(EndingsDir, "Ending_Reelected.asset").Replace('\\', '/'),
                id: "ending_reelected_2029",
                title: "Reeleição Conquistada",
                epilogue: "Sua chapa superou a meta nas urnas de 2029 e garantiu a renovação do mandato presidencial por mais quatro anos.",
                victory: true,
                outcome: ElectionOutcome.Reelected,
                priority: 10
            );

            CreateEndingIfMissing(
                Path.Combine(EndingsDir, "Ending_ElectionDefeat.asset").Replace('\\', '/'),
                id: "ending_election_defeat_2029",
                title: "Derrota Eleitoral",
                epilogue: "Apesar de chegar ao fim do quarto ano, sua chapa não alcançou a taxa de elegibilidade necessária nas urnas de 2029 e perdeu a presidência.",
                victory: false,
                outcome: ElectionOutcome.Defeated,
                priority: 10
            );

            // 4. Cena aditiva do Estúdio de TV (paleta neutra, primeira pessoa no púlpito)
            CreateOrUpdateDebateScene();

            // 5. Registra a cena do debate no Build Settings
            EnsureSceneInBuildSettings(DebateScenePath);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[ElectionCampaignSetupTool] ✅ Assets da Campanha 2029 e cena Event_ElectionDebate prontos.");
        }

        private static bool LinkRealRivalNpcs(ElectionBalance balance)
        {
            if (balance == null || balance.rivals == null) return false;

            var npcMapping = new[]
            {
                "Assets/_Project/Content/Definitions/NPCs/DeputadoSuspeito.asset",
                "Assets/_Project/Content/Definitions/NPCs/CandidatoPopulista.asset",
                "Assets/_Project/Content/Definitions/NPCs/CandidatoMilitar.asset",
                "Assets/_Project/Content/Definitions/NPCs/PoliticoInfluencer.asset"
            };

            bool changed = false;
            int count = Mathf.Min(balance.rivals.Count, npcMapping.Length);
            for (int i = 0; i < count; i++)
            {
                var rival = balance.rivals[i];
                if (rival == null || rival.npc != null) continue;

                var npcAsset = AssetDatabase.LoadAssetAtPath<NpcDefinition>(npcMapping[i]);
                if (npcAsset != null)
                {
                    rival.npc = npcAsset;
                    rival.displayNameOverride = string.Empty;
                    changed = true;
                }
            }
            return changed;
        }

        private static GameObject LoadDefaultRivalPrefab()
        {
            var milNpc = AssetDatabase.LoadAssetAtPath<NpcDefinition>("Assets/_Project/Content/Definitions/NPCs/CandidatoMilitar.asset");
            if (milNpc != null && milNpc.prefab != null)
                return milNpc.prefab;

            return AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Candidato Militar.prefab");
        }

        private static void CreateEndingIfMissing(
            string assetPath,
            string id,
            string title,
            string epilogue,
            bool victory,
            ElectionOutcome outcome,
            int priority)
        {
            if (AssetDatabase.LoadAssetAtPath<EndingDefinition>(assetPath) != null) return;

            var ending = EndingDefinition.CreateRuntimeInstance(id, title, epilogue, victory, string.Empty, priority);
            ending.requiredElectionOutcome = outcome;
            AssetDatabase.CreateAsset(ending, assetPath);
        }

        private static void CreateOrUpdateDebateScene()
        {
            GameObject defaultRivalPrefab = LoadDefaultRivalPrefab();

            if (File.Exists(DebateScenePath))
            {
                Scene activeBefore = EditorSceneManager.GetActiveScene();
                bool reopenPrev = activeBefore.IsValid() && !string.IsNullOrEmpty(activeBefore.path);
                Scene existingScene = EditorSceneManager.OpenScene(
                    DebateScenePath,
                    reopenPrev ? OpenSceneMode.Additive : OpenSceneMode.Single);
                EditorSceneManager.SetActiveScene(existingScene);

                var anchor = GameObject.Find("RivalSpawnAnchor");
                if (anchor != null)
                {
                    anchor.transform.position = new Vector3(0f, 0.1f, 2.35f);
                    anchor.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                }

                var pres = Object.FindFirstObjectByType<DebateStudioPresentation>(FindObjectsInactive.Include);
                if (pres != null && defaultRivalPrefab != null)
                {
                    var presSoExisting = new SerializedObject(pres);
                    var defProp = presSoExisting.FindProperty("defaultRivalPrefab");
                    if (defProp != null)
                    {
                        defProp.objectReferenceValue = defaultRivalPrefab;
                        presSoExisting.ApplyModifiedPropertiesWithoutUndo();
                    }
                    EditorUtility.SetDirty(pres);
                }

                EditorSceneManager.SaveScene(existingScene, DebateScenePath);
                if (reopenPrev)
                {
                    EditorSceneManager.SetActiveScene(activeBefore);
                    EditorSceneManager.CloseScene(existingScene, removeScene: true);
                }
                return;
            }

            Scene prevScene = EditorSceneManager.GetActiveScene();
            bool useAdditive = prevScene.IsValid() && !string.IsNullOrEmpty(prevScene.path);
            Scene debateScene = EditorSceneManager.NewScene(
                NewSceneSetup.EmptyScene,
                useAdditive ? NewSceneMode.Additive : NewSceneMode.Single);
            EditorSceneManager.SetActiveScene(debateScene);

            // Ambiente neutro de estúdio de TV
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.32f, 0.34f, 0.38f, 1f);

            // Câmera em primeira pessoa atrás do púlpito do jogador
            var camGo = new GameObject("StudioFirstPersonCamera");
            camGo.tag = "MainCamera";
            camGo.transform.position = new Vector3(0f, 1.55f, -3.2f);
            camGo.transform.rotation = Quaternion.Euler(4f, 0f, 0f);
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.14f, 0.16f, 0.19f, 1f);
            cam.fieldOfView = 52f;
            camGo.AddComponent<AudioListener>();

            // Iluminação neutra de estúdio
            var keyLightGo = new GameObject("StudioKeyLight");
            keyLightGo.transform.position = new Vector3(2.5f, 4.5f, -1.5f);
            keyLightGo.transform.rotation = Quaternion.Euler(45f, -25f, 0f);
            var keyLight = keyLightGo.AddComponent<Light>();
            keyLight.type = LightType.Directional;
            keyLight.intensity = 1.15f;
            keyLight.color = new Color(0.92f, 0.93f, 0.95f, 1f);

            // Geometria neutra base do estúdio (chão, fundo e púlpitos)
            var studioRoot = new GameObject("TVStudioStage");
            CreateStageBlock("StudioFloor", studioRoot.transform, new Vector3(0f, 0f, 0f), new Vector3(14f, 0.2f, 12f), new Color(0.22f, 0.24f, 0.27f));
            CreateStageBlock("StudioBackdrop", studioRoot.transform, new Vector3(0f, 2.8f, 4.5f), new Vector3(14f, 5.6f, 0.3f), new Color(0.28f, 0.30f, 0.34f));
            CreateStageBlock("PlayerPodium", studioRoot.transform, new Vector3(0f, 0.55f, -2.35f), new Vector3(1.1f, 1.1f, 0.6f), new Color(0.36f, 0.38f, 0.42f));
            CreateStageBlock("RivalPodium", studioRoot.transform, new Vector3(0f, 0.55f, 1.8f), new Vector3(1.1f, 1.1f, 0.6f), new Color(0.36f, 0.38f, 0.42f));

            var rivalAnchor = new GameObject("RivalSpawnAnchor");
            rivalAnchor.transform.SetParent(studioRoot.transform, false);
            rivalAnchor.transform.position = new Vector3(0f, 0.1f, 2.35f);
            rivalAnchor.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

            // Controlador, Apresentação e HUD do Debate
            var controllerGo = new GameObject("DebateEventController");
            var audioSource = controllerGo.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;

            var presentation = controllerGo.AddComponent<DebateStudioPresentation>();
            var presSo = new SerializedObject(presentation);
            presSo.FindProperty("studioCamera").objectReferenceValue = cam;
            presSo.FindProperty("rivalSpawnAnchor").objectReferenceValue = rivalAnchor.transform;
            presSo.FindProperty("defaultRivalPrefab").objectReferenceValue = defaultRivalPrefab;
            presSo.FindProperty("studioKeyLight").objectReferenceValue = keyLight;
            presSo.FindProperty("sfxSource").objectReferenceValue = audioSource;
            presSo.ApplyModifiedPropertiesWithoutUndo();

            var hudGo = new GameObject("DebateHUD");
            hudGo.transform.SetParent(controllerGo.transform, false);
            var uiDoc = hudGo.AddComponent<UIDocument>();
            var uxml = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/Debate/DebateHud.uxml");
            var panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/UI/Decision/DecisionPanelSettings.asset");
            uiDoc.visualTreeAsset = uxml;
            uiDoc.panelSettings = panelSettings;
            uiDoc.sortingOrder = 50;

            var hudPresenter = hudGo.AddComponent<DebateHudPresenter>();
            var hudSo = new SerializedObject(hudPresenter);
            hudSo.FindProperty("uiDocument").objectReferenceValue = uiDoc;
            hudSo.FindProperty("uxmlAsset").objectReferenceValue = uxml;
            hudSo.FindProperty("panelSettings").objectReferenceValue = panelSettings;
            hudSo.ApplyModifiedPropertiesWithoutUndo();

            var controller = controllerGo.AddComponent<DebateEventController>();
            var ctrlSo = new SerializedObject(controller);
            ctrlSo.FindProperty("hudPresenter").objectReferenceValue = hudPresenter;
            ctrlSo.FindProperty("studioPresentation").objectReferenceValue = presentation;
            ctrlSo.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(debateScene, DebateScenePath);
            if (useAdditive)
            {
                EditorSceneManager.SetActiveScene(prevScene);
                EditorSceneManager.CloseScene(debateScene, removeScene: true);
            }
        }

        private static void CreateStageBlock(string name, Transform parent, Vector3 pos, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;

            var renderer = go.GetComponent<Renderer>();
            if (renderer != null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                if (shader != null)
                {
                    var mat = new Material(shader) { color = color };
                    renderer.sharedMaterial = mat;
                }
            }
        }

        private static void EnsureSceneInBuildSettings(string scenePath)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            for (int i = 0; i < scenes.Count; i++)
            {
                if (string.Equals(scenes[i].path, scenePath, System.StringComparison.OrdinalIgnoreCase))
                {
                    scenes[i].enabled = true;
                    EditorBuildSettings.scenes = scenes.ToArray();
                    return;
                }
            }

            scenes.Add(new EditorBuildSettingsScene(scenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static void EnsureDirectory(string unityRelativePath)
        {
            if (!Directory.Exists(unityRelativePath))
            {
                Directory.CreateDirectory(unityRelativePath);
            }
        }
    }
}
