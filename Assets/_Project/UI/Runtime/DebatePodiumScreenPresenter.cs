using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.UIElements;

namespace Mandato.UI
{
    /// <summary>
    /// Presenter World-Space (RenderTexture) da tela vertical CRT afixada no palanque de cada candidato
    /// no minigame de Debate Presidencial. Exibe apenas nome do candidato e placar atual na MD3.
    /// </summary>
    public class DebatePodiumScreenPresenter : MonoBehaviour
    {
        [Header("UI Document & Assets")]
        [SerializeField] private UIDocument uiDocument;
        [SerializeField] private VisualTreeAsset uxmlAsset;
        [SerializeField] private PanelSettings panelSettings;

        [Header("Identidade do Palanque")]
        [SerializeField] private bool isPlayerSide = true;

        public bool IsPlayerSide => isPlayerSide;

        private VisualElement root;
        private VisualElement podiumRoot;
        private Label candidateNameLabel;
        private Label scoreValueLabel;

        private string cachedCandidateName;
        private int cachedScore;
        private bool isInitialized;
        private object lastSuppressedPanel;

        private void Awake()
        {
            EnsureInitialized();
            ApplyCachedState();
        }

        private void OnEnable()
        {
            EnsureInitialized();
            ApplyCachedState();
        }

        public bool EnsureInitialized()
        {
            if (isInitialized && root != null)
            {
                SuppressNativeScreenPicking();
                return true;
            }

            if (uiDocument == null)
                uiDocument = GetComponent<UIDocument>() ?? GetComponentInChildren<UIDocument>();

            if (uiDocument == null) return false;

            if (uiDocument.panelSettings == null && panelSettings != null)
                uiDocument.panelSettings = panelSettings;

            if (uiDocument.visualTreeAsset == null)
            {
                if (uxmlAsset != null)
                {
                    uiDocument.visualTreeAsset = uxmlAsset;
                }
#if UNITY_EDITOR
                else
                {
                    var loaded = UnityEditor.AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/Debate/DebatePodiumScreen.uxml");
                    if (loaded != null) uiDocument.visualTreeAsset = loaded;
                }
#endif
            }

            root = uiDocument.rootVisualElement;
            if (root == null) return false;

            podiumRoot = root.Q<VisualElement>("podium-root");
            candidateNameLabel = root.Q<Label>("podium-candidate-name");
            scoreValueLabel = root.Q<Label>("podium-score-value");

            if (podiumRoot != null)
            {
                podiumRoot.RemoveFromClassList("podium-player");
                podiumRoot.RemoveFromClassList("podium-rival");
                podiumRoot.AddToClassList(isPlayerSide ? "podium-player" : "podium-rival");
            }

            SuppressNativeScreenPicking();
            isInitialized = true;
            return true;
        }

        /// <summary>
        /// Atualiza o nome exibido na tela vertical do palanque.
        /// </summary>
        public void SetCandidate(string displayName)
        {
            string fallback = isPlayerSide ? "CANDIDATO" : "OPONENTE";
            cachedCandidateName = string.IsNullOrWhiteSpace(displayName) ? fallback : displayName.Trim();

            EnsureInitialized();
            ApplyCandidateName();
        }

        /// <summary>
        /// Atualiza o placar exibido na tela vertical do palanque.
        /// </summary>
        public void SetScore(int score)
        {
            cachedScore = Mathf.Max(0, score);

            EnsureInitialized();
            ApplyScore();
        }

        private void ApplyCachedState()
        {
            if (string.IsNullOrEmpty(cachedCandidateName))
                cachedCandidateName = isPlayerSide ? "CANDIDATO" : "OPONENTE";

            ApplyCandidateName();
            ApplyScore();
        }

        private void ApplyCandidateName()
        {
            if (candidateNameLabel != null && !string.IsNullOrEmpty(cachedCandidateName))
            {
                candidateNameLabel.text = cachedCandidateName.ToUpperInvariant();
            }
        }

        private void ApplyScore()
        {
            if (scoreValueLabel != null)
            {
                scoreValueLabel.text = cachedScore.ToString();
            }
        }

        /// <summary>
        /// Desacopla o painel de RenderTexture da tela principal para impedir eventos fantasma de ponteiro.
        /// </summary>
        private void SuppressNativeScreenPicking()
        {
            if (uiDocument == null || uiDocument.rootVisualElement == null) return;
            var panel = uiDocument.rootVisualElement.panel;
            if (panel == null || lastSuppressedPanel == panel) return;

            try
            {
                var prop = panel.GetType().GetProperty(
                    "screenToPanelSpace",
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (prop != null && prop.CanWrite)
                {
                    Func<Vector2, Vector3> offscreen = _ => new Vector3(-99999f, -99999f, 0f);
                    prop.SetValue(panel, offscreen);
                    lastSuppressedPanel = panel;
                }
            }
            catch
            {
                // Ignorado se a propriedade não estiver acessível
            }
        }
    }
}
