using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Mandato.UI
{
    /// <summary>
    /// Presenter do modal de pausa (ESC) reutilizável em todas as cenas de jogo e eventos.
    /// Segue exatamente a identidade visual do modal de créditos do Menu Principal.
    /// Apenas exibe/oculta o modal e dispara intenções (OnResumeRequested / OnReturnToMenuRequested).
    /// </summary>
    public class PauseMenuPresenter : MonoBehaviour
    {
        private const string PANEL_SETTINGS_RESOURCE = "UI/PauseMenuPanelSettings";
        private const string UXML_RESOURCE = "UI/PauseMenu";
        private const string USS_RESOURCE = "UI/PauseMenu";

        [Header("UI Toolkit")]
        [SerializeField] private UIDocument uiDocument;
        [SerializeField] private VisualTreeAsset uxmlAsset;
        [SerializeField] private PanelSettings panelSettings;

        [Header("Áudio / Sons (Opcional)")]
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip hoverSound;
        [SerializeField] private AudioClip clickSound;
        [Range(0f, 1f)] [SerializeField] private float hoverSoundVolume = 0.5f;
        [Range(0f, 1f)] [SerializeField] private float clickSoundVolume = 1f;

        public event Action OnResumeRequested;
        public event Action OnReturnToMenuRequested;

        public bool IsOpen { get; private set; }

        private VisualElement root;
        private VisualElement pauseModal;
        private Button btnResume;
        private Button btnMenu;

        private void Awake()
        {
            EnsureDocument();
            CacheElements();
            SetVisible(false);
        }

        private void OnEnable()
        {
            EnsureDocument();
            CacheElements();
            SubscribeEvents();
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
        }

        public void EnsureDocument()
        {
            if (uiDocument == null)
            {
                uiDocument = GetComponent<UIDocument>() ?? GetComponentInChildren<UIDocument>();
            }

            if (uiDocument == null)
            {
                uiDocument = gameObject.AddComponent<UIDocument>();
            }

            if (audioSource == null)
            {
                audioSource = GetComponent<AudioSource>() ?? GetComponentInChildren<AudioSource>();
            }

            if (uiDocument.panelSettings == null)
            {
                if (panelSettings != null)
                {
                    uiDocument.panelSettings = panelSettings;
                }
                else
                {
                    var loadedPanel = Resources.Load<PanelSettings>(PANEL_SETTINGS_RESOURCE);
                    if (loadedPanel != null)
                    {
                        uiDocument.panelSettings = loadedPanel;
                    }
#if UNITY_EDITOR
                    else
                    {
                        var fallbackPanel = UnityEditor.AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/UI/Decision/DecisionPanelSettings.asset");
                        if (fallbackPanel != null) uiDocument.panelSettings = fallbackPanel;
                    }
#endif
                }
            }

            if (uiDocument.panelSettings != null && uiDocument.panelSettings.targetTexture == null)
            {
                uiDocument.panelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                uiDocument.panelSettings.referenceResolution = new Vector2Int(1920, 1080);
                uiDocument.panelSettings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
                uiDocument.panelSettings.match = 0.5f;
            }

            if (uiDocument.visualTreeAsset == null)
            {
                if (uxmlAsset != null)
                {
                    uiDocument.visualTreeAsset = uxmlAsset;
                }
                else
                {
                    var loadedUxml = Resources.Load<VisualTreeAsset>(UXML_RESOURCE);
                    if (loadedUxml != null)
                    {
                        uiDocument.visualTreeAsset = loadedUxml;
                    }
                }
            }

            uiDocument.sortingOrder = 1000;

            var docRoot = uiDocument.rootVisualElement;
            if (docRoot != null)
            {
                docRoot.pickingMode = PickingMode.Ignore;

                if (uiDocument.visualTreeAsset != null && docRoot.childCount == 0)
                {
                    uiDocument.visualTreeAsset.CloneTree(docRoot);
                }

                var styleSheet = Resources.Load<StyleSheet>(USS_RESOURCE);
                if (styleSheet != null && !docRoot.styleSheets.Contains(styleSheet))
                {
                    docRoot.styleSheets.Add(styleSheet);
                }
            }
        }

        private void CacheElements()
        {
            if (uiDocument == null || uiDocument.rootVisualElement == null) return;

            root = uiDocument.rootVisualElement;
            root.pickingMode = PickingMode.Ignore;

            pauseModal = root.Q<VisualElement>("pause-modal");
            btnResume = root.Q<Button>("btn-pause-resume");
            btnMenu = root.Q<Button>("btn-pause-menu");
        }

        private void SubscribeEvents()
        {
            if (btnResume != null)
            {
                btnResume.clicked -= HandleResumeClicked;
                btnResume.clicked += HandleResumeClicked;
                btnResume.UnregisterCallback<PointerEnterEvent>(HandleButtonHover);
                btnResume.RegisterCallback<PointerEnterEvent>(HandleButtonHover);
            }

            if (btnMenu != null)
            {
                btnMenu.clicked -= HandleReturnToMenuClicked;
                btnMenu.clicked += HandleReturnToMenuClicked;
                btnMenu.UnregisterCallback<PointerEnterEvent>(HandleButtonHover);
                btnMenu.RegisterCallback<PointerEnterEvent>(HandleButtonHover);
            }
        }

        private void UnsubscribeEvents()
        {
            if (btnResume != null)
            {
                btnResume.clicked -= HandleResumeClicked;
                btnResume.UnregisterCallback<PointerEnterEvent>(HandleButtonHover);
            }

            if (btnMenu != null)
            {
                btnMenu.clicked -= HandleReturnToMenuClicked;
                btnMenu.UnregisterCallback<PointerEnterEvent>(HandleButtonHover);
            }
        }

        private void HandleButtonHover(PointerEnterEvent evt)
        {
            PlayHoverSound();
        }

        private void PlayHoverSound()
        {
            if (hoverSound == null) return;
            EnsureAudioSource();
            audioSource?.PlayOneShot(hoverSound, hoverSoundVolume);
        }

        private void PlayClickSound()
        {
            if (clickSound == null) return;
            EnsureAudioSource();
            audioSource?.PlayOneShot(clickSound, clickSoundVolume);
        }

        private void EnsureAudioSource()
        {
            if (audioSource == null)
            {
                audioSource = GetComponent<AudioSource>() ?? GetComponentInChildren<AudioSource>();
            }

            if (audioSource == null && gameObject != null)
            {
                audioSource = gameObject.AddComponent<AudioSource>();
                audioSource.playOnAwake = false;
            }
        }

        public void Show()
        {
            EnsureDocument();
            if (uiDocument != null)
            {
                uiDocument.enabled = true;
            }
            CacheElements();
            SubscribeEvents();
            SetVisible(true);
        }

        public void Hide()
        {
            SetVisible(false);
        }

        public void SetVisible(bool visible)
        {
            IsOpen = visible;

            if (pauseModal != null)
            {
                if (visible)
                {
                    pauseModal.AddToClassList("open");
                    pauseModal.style.display = DisplayStyle.Flex;
                    pauseModal.pickingMode = PickingMode.Position;
                }
                else
                {
                    pauseModal.RemoveFromClassList("open");
                    pauseModal.style.display = DisplayStyle.None;
                    pauseModal.pickingMode = PickingMode.Ignore;
                }
            }
        }

        public void HandleResumeClicked()
        {
            PlayClickSound();
            OnResumeRequested?.Invoke();
        }

        public void HandleReturnToMenuClicked()
        {
            PlayClickSound();
            OnReturnToMenuRequested?.Invoke();
        }
    }
}
