using System;
using System.Collections.Generic;
using Mandato.Content;
using Mandato.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Mandato.UI
{
    /// <summary>
    /// Presenter da tela de seleção de personagem (Urna Eletrônica BR-2000) em UI Toolkit.
    ///
    /// Responsabilidades:
    /// - Orquestrar a revelação ordenada em 2 fases (Estrutura física -> Dados em DFS).
    /// - Controlar o carrossel vertical discreto apenas com retratos.
    /// - Exibir detalhes, atributos em degraus discretos e truques de campanha com tooltip ancorado.
    /// - Respeitar gating de foco via SetInteractable(bool) sem abortar animações principais.
    ///
    /// A UI não altera estado de domínio diretamente.
    /// </summary>
    public class CharacterSelectionUIPresenter : MonoBehaviour
    {
        [Header("UI Document e Configurações")]
        [SerializeField] private UIDocument uiDocument;
        [SerializeField] private VisualTreeAsset uxmlAsset;
        [SerializeField] private PanelSettings panelSettings;

        [Header("RenderTexture e Material da Telinha")]
        [SerializeField] private Renderer screenRenderer;
        [SerializeField] private RenderTexture screenRenderTexture;
        [SerializeField] private string texturePropertyName = "_BaseMap";

        [Header("Navegação")]
        [SerializeField] private bool allowKeyboardNavigation = false;

        [Header("Animação da Roleta")]
        [SerializeField] private float carouselAnimationDuration = 0.09f;
        [SerializeField] private float carouselAnimationOvershoot = 1.0f;

        [Header("Animações de Texto e Parâmetros")]
        [SerializeField] private float nameTypewriterSpeed = 65f;
        [SerializeField] private float titleTypewriterSpeed = 55f;
        [SerializeField] private float bioTypewriterSpeed = 70f;
        [SerializeField] private float abilityTypewriterSpeed = 60f;
        [SerializeField] private float statsInterpolationDuration = 0.39f;

        [Header("Áudio / Sons da Urna")]
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip characterChangeSound;
        [Range(0f, 1f)] [SerializeField] private float characterChangeSoundVolume = 0.8f;
        [SerializeField] private AudioClip typewriterSound;
        [Range(0f, 1f)] [SerializeField] private float typewriterSoundVolume = 0.4f;
        [SerializeField] private Vector2 typewriterPitchVariation = new Vector2(0.96f, 1.04f);
        [SerializeField] private float minTypewriterSoundInterval = 0.03f;

        private const string HiddenClass = "is-v-hidden";
        private const string HoveredClass = "hovered";
        private const string FlashActiveClass = "flash-active";
        private const string LedDimClass = "led-dim";

        private VisualElement _root;
        private IPanel _lastSuppressedPanel;

        // Estrutura principal (Fase 1)
        private VisualElement _topCompactBar;
        private VisualElement _statusLed;
        private VisualElement _carouselColumn;
        private VisualElement _detailColumn;
        private VisualElement _bootCurtain;

        // Carrossel (apenas retratos)
        private VisualElement _track;
        private readonly VisualElement[] _slotPortraits = new VisualElement[5];
        private Label _arrowUp;
        private Label _arrowDown;

        // Painel de detalhes
        private Label _detailCode;
        private Label _detailName;
        private Label _detailTitle;
        private Label _detailBio;
        private VisualElement _detailPortraitFrame;
        private VisualElement _detailPortrait;

        private sealed class GlitchOverlayRefs
        {
            public VisualElement Overlay;
            public VisualElement NoiseLayer;
            public readonly VisualElement[] Bands = new VisualElement[3];
        }

        // Atributos
        private VisualElement _statsContainer;
        private readonly VisualElement[] _statBoxes = new VisualElement[5];
        private Label _statClimate;
        private Label _statEconomy;
        private Label _statRelations;
        private Label _statPeople;
        private Label _statCorruption;
        private VisualElement _fillClimate;
        private VisualElement _fillEconomy;
        private VisualElement _fillRelations;
        private VisualElement _fillPeople;
        private VisualElement _fillCorruption;

        // Truques de campanha
        private VisualElement _tricksContainer;
        private readonly VisualElement[] _trickRows = new VisualElement[2];
        private VisualElement _perksRow;
        private VisualElement _contactsRow;
        private Label _trickTooltip;

        // Agendamentos ativos (limpos em OnDisable/OnDestroy)
        private readonly Dictionary<Label, IVisualElementScheduledItem> _activeTypewriters =
            new Dictionary<Label, IVisualElementScheduledItem>();

        private IVisualElementScheduledItem _bootSchedule;
        private IVisualElementScheduledItem _carouselSchedule;
        private IVisualElementScheduledItem _arrowFlashSchedule;
        private IVisualElementScheduledItem _statsDelaySchedule;
        private IVisualElementScheduledItem _statsRevealSchedule;
        private IVisualElementScheduledItem _statsStepSchedule;
        private IVisualElementScheduledItem _tricksRevealSchedule;
        private IVisualElementScheduledItem _tooltipHeightSchedule;
        private IVisualElementScheduledItem _tooltipTypewriterSchedule;

        private readonly Dictionary<VisualElement, IVisualElementScheduledItem> _activeGlitches =
            new Dictionary<VisualElement, IVisualElementScheduledItem>();
        private readonly Dictionary<VisualElement, GlitchOverlayRefs> _glitchOverlays =
            new Dictionary<VisualElement, GlitchOverlayRefs>();

        private Texture2D _portraitNoiseTex;
        private Color32[] _noisePixels;

        private float _displayedClimate;
        private float _displayedEconomy;
        private float _displayedRelations;
        private float _displayedPeople;
        private float _displayedCorruption;

        private List<CharacterDefinition> _characters = new List<CharacterDefinition>();
        private int _currentIndex;
        private bool _isInteractable = true;
        private bool _isAnimating;
        private int _pendingTargetIndex;
        private int _lastNavFrame = -1;
        private float _lastNavTime = -1f;
        private float _lastTypewriterSoundTime = -1f;

        public CharacterDefinition CurrentCharacter =>
            (_characters != null &&
             _characters.Count > 0 &&
             _currentIndex >= 0 &&
             _currentIndex < _characters.Count)
                ? _characters[_currentIndex]
                : null;

        public int CurrentIndex => _currentIndex;
        public int CharacterCount => _characters != null ? _characters.Count : 0;
        public bool IsAnimating => _isAnimating;

        public event Action<CharacterDefinition> OnCharacterChanged;

        /// <summary>Renderer (malha 3D) onde a RenderTexture da UI é projetada.</summary>
        public Renderer ScreenRenderer
        {
            get
            {
                EnsureReferences();
                return screenRenderer;
            }
        }

        // ---------------------------------------------------------------------
        // Unity lifecycle
        // ---------------------------------------------------------------------

        private void Awake()
        {
            EnsureReferences();
            CacheElements();
            ApplyRenderTextureToMaterial();
        }

        private void OnEnable()
        {
            EnsureReferences();
            CacheElements();
            SuppressNativeScreenPicking();
            ResetCarouselTransforms();

            if (_characters != null && _characters.Count > 0)
            {
                RunFullBootSequence();
            }
        }

        private void OnDisable()
        {
            StopAllAnimationsAndCleanStyles();
        }

        private void OnDestroy()
        {
            StopAllAnimationsAndCleanStyles();

            if (_portraitNoiseTex != null)
            {
                if (Application.isPlaying)
                    Destroy(_portraitNoiseTex);
                else
                    DestroyImmediate(_portraitNoiseTex);

                _portraitNoiseTex = null;
                _noisePixels = null;
            }
        }

        private void Update()
        {
            SuppressNativeScreenPicking();

            if (!allowKeyboardNavigation || !_isInteractable)
                return;

            if (_characters == null || _characters.Count <= 1)
                return;

            if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W))
            {
                NavigateUp();
            }
            else if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S))
            {
                NavigateDown();
            }
        }

        // ---------------------------------------------------------------------
        // Setup & Context Gating
        // ---------------------------------------------------------------------

        public void EnsureReferences()
        {
            if (uiDocument == null)
            {
                uiDocument =
                    GetComponent<UIDocument>() ??
                    GetComponentInChildren<UIDocument>();
            }

            if (screenRenderer == null)
            {
                screenRenderer =
                    GetComponent<Renderer>() ??
                    GetComponentInChildren<Renderer>();
            }

            if (uiDocument == null)
                return;

            if (uiDocument.panelSettings == null && panelSettings != null)
            {
                uiDocument.panelSettings = panelSettings;
            }

            if (uiDocument.visualTreeAsset == null && uxmlAsset != null)
            {
                uiDocument.visualTreeAsset = uxmlAsset;
            }

            EnsureAudioSource();
        }

        /// <summary>
        /// Controla o foco de interação da UI (Regra de Cancelamento Seletivo):
        /// ao perder o foco, fecha apenas hovers e tooltip sem interromper animações principais.
        /// </summary>
        public void SetInteractable(bool isInteractable)
        {
            _isInteractable = isInteractable;

            if (_statusLed != null)
            {
                _statusLed.EnableInClassList(LedDimClass, !isInteractable);
            }

            if (!isInteractable)
            {
                ClearAllTrickHovers();
            }
        }

        /// <summary>
        /// Desacopla o painel das coordenadas de tela do jogo (UI projetada em RenderTexture 3D).
        /// </summary>
        private void SuppressNativeScreenPicking()
        {
            if (uiDocument == null || uiDocument.rootVisualElement == null) return;
            var panel = uiDocument.rootVisualElement.panel;
            if (panel == null || _lastSuppressedPanel == panel) return;

            try
            {
                var prop = panel.GetType().GetProperty("screenToPanelSpace",
                    System.Reflection.BindingFlags.Public |
                    System.Reflection.BindingFlags.NonPublic |
                    System.Reflection.BindingFlags.Instance);
                if (prop != null && prop.CanWrite)
                {
                    Func<Vector2, Vector3> offscreen = _ => new Vector3(-99999f, -99999f, 0f);
                    prop.SetValue(panel, offscreen);
                    _lastSuppressedPanel = panel;
                }
            }
            catch
            {
                // Ignorado se a propriedade não estiver acessível
            }
        }

        public void PlayCharacterChangeSound()
        {
            if (characterChangeSound == null) return;
            EnsureAudioSource();
            if (audioSource == null) return;

            audioSource.PlayOneShot(characterChangeSound, characterChangeSoundVolume);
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

        private void ApplyRenderTextureToMaterial()
        {
            if (screenRenderer == null || screenRenderTexture == null)
                return;

            Material material = screenRenderer.material;
            if (material == null)
                return;

            if (material.HasProperty(texturePropertyName))
            {
                material.SetTexture(texturePropertyName, screenRenderTexture);
            }
            else if (material.HasProperty("_MainTex"))
            {
                material.SetTexture("_MainTex", screenRenderTexture);
            }
        }

        private void CacheElements()
        {
            if (uiDocument == null || uiDocument.rootVisualElement == null)
                return;

            _root = uiDocument.rootVisualElement;

            _topCompactBar = _root.Q<VisualElement>("top-compact-bar");
            _statusLed = _root.Q<VisualElement>("status-led");
            _carouselColumn = _root.Q<VisualElement>("carousel-column");
            _detailColumn = _root.Q<VisualElement>("detail-column");
            _bootCurtain = _root.Q<VisualElement>("boot-scan-curtain");

            _track = _root.Q<VisualElement>("carousel-track");
            _slotPortraits[0] = _root.Q<VisualElement>("portrait-far-prev");
            _slotPortraits[1] = _root.Q<VisualElement>("portrait-prev");
            _slotPortraits[2] = _root.Q<VisualElement>("portrait-curr");
            _slotPortraits[3] = _root.Q<VisualElement>("portrait-next");
            _slotPortraits[4] = _root.Q<VisualElement>("portrait-far-next");

            _arrowUp = _root.Q<Label>("arrow-up");
            _arrowDown = _root.Q<Label>("arrow-down");

            _detailCode = _root.Q<Label>("detail-code");
            _detailName = _root.Q<Label>("detail-name");
            _detailTitle = _root.Q<Label>("detail-title");
            _detailBio = _root.Q<Label>("detail-bio");
            _detailPortraitFrame = _root.Q<VisualElement>("detail-portrait-frame");
            _detailPortrait = _root.Q<VisualElement>("detail-portrait-img");

            _glitchOverlays.Clear();
            var portraitGlitch = _root.Q<VisualElement>("detail-portrait-glitch");
            if (_detailPortraitFrame != null && portraitGlitch != null)
            {
                _glitchOverlays[_detailPortraitFrame] = new GlitchOverlayRefs
                {
                    Overlay = portraitGlitch,
                    NoiseLayer = _root.Q<VisualElement>("portrait-noise-layer"),
                    Bands =
                    {
                        [0] = _root.Q<VisualElement>("glitch-band-0"),
                        [1] = _root.Q<VisualElement>("glitch-band-1"),
                        [2] = _root.Q<VisualElement>("glitch-band-2")
                    }
                };
            }

            _statsContainer = _root.Q<VisualElement>("stats-container");
            _statBoxes[0] = _root.Q<VisualElement>("stat-box-climate");
            _statBoxes[1] = _root.Q<VisualElement>("stat-box-economy");
            _statBoxes[2] = _root.Q<VisualElement>("stat-box-relations");
            _statBoxes[3] = _root.Q<VisualElement>("stat-box-people");
            _statBoxes[4] = _root.Q<VisualElement>("corruption-pillar");

            _statClimate = _root.Q<Label>("stat-climate-val");
            _statEconomy = _root.Q<Label>("stat-economy-val");
            _statRelations = _root.Q<Label>("stat-relations-val");
            _statPeople = _root.Q<Label>("stat-people-val");
            _statCorruption = _root.Q<Label>("stat-corruption-val");

            _fillClimate = _root.Q<VisualElement>("fill-climate");
            _fillEconomy = _root.Q<VisualElement>("fill-economy");
            _fillRelations = _root.Q<VisualElement>("fill-relations");
            _fillPeople = _root.Q<VisualElement>("fill-people");
            _fillCorruption = _root.Q<VisualElement>("fill-corruption");

            _tricksContainer = _root.Q<VisualElement>("tricks-container");
            _trickRows[0] = _root.Q<VisualElement>("tricks-row-perks");
            _trickRows[1] = _root.Q<VisualElement>("tricks-row-contacts");
            _perksRow = _root.Q<VisualElement>("perks-row");
            _contactsRow = _root.Q<VisualElement>("contacts-row");
            _trickTooltip = _root.Q<Label>("trick-tooltip");
        }

        // ---------------------------------------------------------------------
        // Inicialização & Navegação
        // ---------------------------------------------------------------------

        public void Initialize(List<CharacterDefinition> characters)
        {
            StopAllAnimationsAndCleanStyles();

            _characters = characters ?? new List<CharacterDefinition>();
            _currentIndex = 0;

            EnsureReferences();
            CacheElements();
            ResetCarouselTransforms();
            RunFullBootSequence();
        }

        public void NavigateUp()
        {
            if (Time.frameCount == _lastNavFrame || (Time.unscaledTime - _lastNavTime) < 0.05f)
                return;

            _lastNavFrame = Time.frameCount;
            _lastNavTime = Time.unscaledTime;

            if (!CanNavigate())
                return;

            int prevIndex = (_currentIndex - 1 + _characters.Count) % _characters.Count;
            PlayCarouselAnimation(prevIndex, -1);
        }

        public void NavigateDown()
        {
            if (Time.frameCount == _lastNavFrame || (Time.unscaledTime - _lastNavTime) < 0.05f)
                return;

            _lastNavFrame = Time.frameCount;
            _lastNavTime = Time.unscaledTime;

            if (!CanNavigate())
                return;

            int nextIndex = (_currentIndex + 1) % _characters.Count;
            PlayCarouselAnimation(nextIndex, 1);
        }

        /// <summary>
        /// Seleciona diretamente um personagem sem transição de carrossel.
        /// </summary>
        public void SetIndex(int index)
        {
            if (_characters == null || _characters.Count == 0)
                return;

            StopAllAnimationsAndCleanStyles();

            _currentIndex = Mathf.Clamp(index, 0, _characters.Count - 1);
            RefreshSlotsContent(_currentIndex);
            RunPhase2CandidateReveal(CurrentCharacter);

            OnCharacterChanged?.Invoke(CurrentCharacter);
        }

        private bool CanNavigate()
        {
            return _characters != null && _characters.Count > 1;
        }

        // ---------------------------------------------------------------------
        // Carrossel em Rolo Cilíndrico (5 Passos Discretos + Flash na Seta)
        // ---------------------------------------------------------------------

        private void PlayCarouselAnimation(int nextIndex, int direction)
        {
            if (_characters == null || _characters.Count <= 1)
                return;

            if (_isAnimating)
            {
                PauseItem(ref _carouselSchedule);
                _currentIndex = _pendingTargetIndex;
                nextIndex = direction > 0
                    ? (_currentIndex + 1) % _characters.Count
                    : (_currentIndex - 1 + _characters.Count) % _characters.Count;
            }

            StopPhase1AndPhase2Only();

            _isAnimating = true;
            _pendingTargetIndex = nextIndex;

            PlayCharacterChangeSound();
            FlashDirectionArrow(direction);
            RefreshSlotsContent(_currentIndex);

            if (_root == null || _track == null)
            {
                _currentIndex = nextIndex;
                RefreshSlotsContent(_currentIndex);
                ResetCarouselTransforms();
                _isAnimating = false;
                OnCharacterChanged?.Invoke(CurrentCharacter);
                RunPhase2CandidateReveal(CurrentCharacter);
                return;
            }

            const int totalSteps = 5;
            const float stepInterval = 0.03f;
            int step = 1;
            ApplyDrumPoseAll((float)step / totalSteps, direction);
            float nextTick = Time.unscaledTime + stepInterval;

            _carouselSchedule = _root.schedule.Execute(() =>
            {
                if (Time.unscaledTime < nextTick)
                    return;

                step++;
                if (step < totalSteps)
                {
                    ApplyDrumPoseAll((float)step / totalSteps, direction);
                    nextTick = Time.unscaledTime + stepInterval;
                    return;
                }

                PauseItem(ref _carouselSchedule);
                _currentIndex = nextIndex;
                RefreshSlotsContent(_currentIndex);
                ResetCarouselTransforms();
                _isAnimating = false;

                OnCharacterChanged?.Invoke(CurrentCharacter);
                RunPhase2CandidateReveal(CurrentCharacter);
            }).Every(0);
        }

        private void ApplyDrumPoseAll(float t, int direction)
        {
            for (int i = 0; i < _slotPortraits.Length; i++)
            {
                var slot = _slotPortraits[i];
                if (slot == null) continue;

                float u = (i - 2) - direction * t;
                EvaluateDrumPose(u, out float y, out float w, out float h, out float opacity);

                slot.style.width = Length.Pixels(w);
                slot.style.height = Length.Pixels(h);
                slot.style.marginLeft = Length.Pixels(-w * 0.5f);
                slot.style.marginTop = Length.Pixels(y - h * 0.5f);
                slot.style.opacity = opacity;
            }
        }

        private static readonly float[] DrumAnchorU = { -3f, -2f, -1f, 0f, 1f, 2f, 3f };
        private static readonly float[] DrumAnchorY = { -355f, -298f, -196f, 0f, 196f, 298f, 355f };
        private static readonly float[] DrumAnchorW = { 48f, 72f, 96f, 256f, 96f, 72f, 48f };
        private static readonly float[] DrumAnchorH = { 26f, 52f, 84f, 256f, 84f, 52f, 26f };
        private static readonly float[] DrumAnchorA = { 0f, 0.25f, 0.60f, 1f, 0.60f, 0.25f, 0f };

        private static void EvaluateDrumPose(float u, out float y, out float w, out float h, out float opacity)
        {
            if (u <= DrumAnchorU[0])
            {
                y = DrumAnchorY[0];
                w = DrumAnchorW[0];
                h = DrumAnchorH[0];
                opacity = DrumAnchorA[0];
                return;
            }

            int last = DrumAnchorU.Length - 1;
            if (u >= DrumAnchorU[last])
            {
                y = DrumAnchorY[last];
                w = DrumAnchorW[last];
                h = DrumAnchorH[last];
                opacity = DrumAnchorA[last];
                return;
            }

            for (int i = 0; i < last; i++)
            {
                if (u <= DrumAnchorU[i + 1])
                {
                    float frac = (u - DrumAnchorU[i]) / (DrumAnchorU[i + 1] - DrumAnchorU[i]);
                    y = Mathf.Lerp(DrumAnchorY[i], DrumAnchorY[i + 1], frac);
                    w = Mathf.Lerp(DrumAnchorW[i], DrumAnchorW[i + 1], frac);
                    h = Mathf.Lerp(DrumAnchorH[i], DrumAnchorH[i + 1], frac);
                    opacity = Mathf.Lerp(DrumAnchorA[i], DrumAnchorA[i + 1], frac);
                    return;
                }
            }

            y = 0f;
            w = 256f;
            h = 256f;
            opacity = 1f;
        }

        private void FlashDirectionArrow(int direction)
        {
            PauseItem(ref _arrowFlashSchedule);

            if (_arrowUp != null) _arrowUp.RemoveFromClassList(FlashActiveClass);
            if (_arrowDown != null) _arrowDown.RemoveFromClassList(FlashActiveClass);

            Label targetArrow = direction < 0 ? _arrowUp : _arrowDown;
            if (targetArrow == null || _root == null)
                return;

            targetArrow.AddToClassList(FlashActiveClass);
            float endTime = Time.unscaledTime + 0.16f;

            _arrowFlashSchedule = _root.schedule.Execute(() =>
            {
                if (Time.unscaledTime < endTime)
                    return;

                targetArrow.RemoveFromClassList(FlashActiveClass);
                PauseItem(ref _arrowFlashSchedule);
            }).Every(0);
        }

        private void ResetCarouselTransforms()
        {
            if (_track != null)
            {
                _track.style.translate = StyleKeyword.Null;
            }

            for (int i = 0; i < _slotPortraits.Length; i++)
            {
                var slot = _slotPortraits[i];
                if (slot == null) continue;
                slot.style.width = StyleKeyword.Null;
                slot.style.height = StyleKeyword.Null;
                slot.style.marginLeft = StyleKeyword.Null;
                slot.style.marginTop = StyleKeyword.Null;
                slot.style.opacity = StyleKeyword.Null;
            }

            if (_arrowUp != null) _arrowUp.RemoveFromClassList(FlashActiveClass);
            if (_arrowDown != null) _arrowDown.RemoveFromClassList(FlashActiveClass);
        }

        private void RefreshSlotsContent(int centerIndex)
        {
            if (_characters == null || _characters.Count == 0) return;
            int count = _characters.Count;

            int[] indices =
            {
                ((centerIndex - 2) % count + count) % count,
                ((centerIndex - 1) % count + count) % count,
                centerIndex,
                (centerIndex + 1) % count,
                (centerIndex + 2) % count
            };

            for (int i = 0; i < 5; i++)
            {
                var portraitEl = _slotPortraits[i];
                var c = _characters[indices[i]];
                if (portraitEl == null || c == null) continue;

                portraitEl.style.backgroundImage = c.portrait != null
                    ? new StyleBackground(c.portrait)
                    : StyleKeyword.None;
            }
        }

        // ---------------------------------------------------------------------
        // Hierarquia Ordenada de Revelação (Fase 1 Estrutura -> Fase 2 DFS)
        // ---------------------------------------------------------------------

        private void RunFullBootSequence()
        {
            StopPhase1AndPhase2Only();

            if (_characters == null || _characters.Count == 0)
                return;

            var candidate = CurrentCharacter;
            RefreshSlotsContent(_currentIndex);
            HidePhase2Content(candidate);

            if (_root == null || _bootCurtain == null)
            {
                ShowPhase1StructureImmediate();
                RunPhase2CandidateReveal(candidate);
                return;
            }

            SetHidden(_topCompactBar, true);
            SetHidden(_carouselColumn, true);
            SetHidden(_detailColumn, true);

            _bootCurtain.style.display = DisplayStyle.Flex;
            _bootCurtain.style.height = Length.Percent(100f);

            int scanStep = 0;
            float nextTick = Time.unscaledTime + 0.075f;

            _bootSchedule = _root.schedule.Execute(() =>
            {
                if (Time.unscaledTime < nextTick)
                    return;

                scanStep++;
                if (scanStep == 1)
                {
                    _bootCurtain.style.height = Length.Percent(72f);
                    SetHidden(_topCompactBar, false);
                    nextTick = Time.unscaledTime + 0.075f;
                }
                else if (scanStep == 2)
                {
                    _bootCurtain.style.height = Length.Percent(42f);
                    SetHidden(_carouselColumn, false);
                    nextTick = Time.unscaledTime + 0.075f;
                }
                else if (scanStep == 3)
                {
                    _bootCurtain.style.height = Length.Percent(12f);
                    SetHidden(_detailColumn, false);
                    nextTick = Time.unscaledTime + 0.075f;
                }
                else
                {
                    PauseItem(ref _bootSchedule);
                    _bootCurtain.style.display = DisplayStyle.None;
                    _bootCurtain.style.height = StyleKeyword.Null;
                    RunPhase2CandidateReveal(candidate);
                }
            }).Every(0);
        }

        private void ShowPhase1StructureImmediate()
        {
            SetHidden(_topCompactBar, false);
            SetHidden(_carouselColumn, false);
            SetHidden(_detailColumn, false);
            if (_bootCurtain != null)
            {
                _bootCurtain.style.display = DisplayStyle.None;
                _bootCurtain.style.height = StyleKeyword.Null;
            }
        }

        private void HidePhase2Content(
            CharacterDefinition character,
            out List<VisualElement> perksNodes,
            out List<VisualElement> contactsNodes)
        {
            ResetStatsVisualToZero();
            StopAllElementGlitches();

            SetHidden(_detailCode, true);
            SetHidden(_detailName, true);
            SetHidden(_detailTitle, true);
            SetHidden(_detailPortraitFrame, true);
            SetHidden(_detailPortrait, false);
            SetHidden(_detailBio, true);

            for (int i = 0; i < _statBoxes.Length; i++)
                SetHidden(_statBoxes[i], true);

            for (int i = 0; i < _trickRows.Length; i++)
                SetHidden(_trickRows[i], true);

            if (_detailCode != null)
            {
                _detailCode.text = $"CODIGO #{_currentIndex + 1:D2}";
            }

            if (character != null)
            {
                if (_detailName != null) _detailName.text = SanitizeRetroText(character.displayName).ToUpperInvariant();
                if (_detailTitle != null)
                {
                    _detailTitle.text = !string.IsNullOrEmpty(character.title)
                        ? SanitizeRetroText(character.title).ToUpperInvariant()
                        : "CANDIDATO(A)";
                }
                if (_detailBio != null) _detailBio.text = SanitizeRetroText(character.biography);
                if (_detailPortrait != null)
                {
                    _detailPortrait.style.backgroundImage = character.portrait != null
                        ? new StyleBackground(character.portrait)
                        : StyleKeyword.None;
                }
            }

            bool hasStats = HasCharacterStats(character);
            SetHidden(_statsContainer, !hasStats);

            PopulateTricksHidden(character, out perksNodes, out contactsNodes);
        }

        private void HidePhase2Content(CharacterDefinition character)
        {
            HidePhase2Content(character, out _, out _);
        }

        private void RunPhase2CandidateReveal(CharacterDefinition character)
        {
            StopPhase2Only();

            HidePhase2Content(character, out var perksNodes, out var contactsNodes);

            if (character == null || _root == null)
                return;

            SetHidden(_detailCode, false);

            string nameText = SanitizeRetroText(character.displayName).ToUpperInvariant();
            string titleText = !string.IsNullOrEmpty(character.title)
                ? SanitizeRetroText(character.title).ToUpperInvariant()
                : "CANDIDATO(A)";
            string bioText = SanitizeRetroText(character.biography);

            // Passo 2.1: Nome
            PlayTypewriterChunks(_detailName, nameText, 2, 0.022f, () =>
            {
                // Passo 2.2: Cargo/Título
                PlayTypewriterChunks(_detailTitle, titleText, 2, 0.022f, () =>
                {
                    // Passo 2.3: Retrato + borda (com glitch + noise rápido) + Biografia
                    PlayElementGlitch(_detailPortraitFrame, 1.0f);

                    float statsDelayEnd = Time.unscaledTime + 0.14f;
                    _statsDelaySchedule = _root.schedule.Execute(() =>
                    {
                        if (Time.unscaledTime < statsDelayEnd)
                            return;

                        PauseItem(ref _statsDelaySchedule);

                        // Passo 2.4: Cards de atributo -> Barras em degraus -> Passo 2.5: Perks e Contatos
                        RevealStatBoxesSequentially(character, () =>
                        {
                            AnimateStatsStepped(character, () =>
                            {
                                RevealTricksSequentially(perksNodes, contactsNodes);
                            });
                        });
                    }).Every(0);

                    PlayTypewriterChunks(_detailBio, bioText, 5, 0.022f);
                });
            });
        }

        private void RevealStatBoxesSequentially(CharacterDefinition character, Action onDone)
        {
            if (!HasCharacterStats(character) || _root == null)
            {
                onDone?.Invoke();
                return;
            }

            int idx = 0;
            while (idx < _statBoxes.Length && _statBoxes[idx] == null) idx++;
            if (idx >= _statBoxes.Length)
            {
                onDone?.Invoke();
                return;
            }

            PlayElementGlitch(_statBoxes[idx], 0.7f);
            idx++;

            float nextTick = Time.unscaledTime + 0.045f;
            _statsRevealSchedule = _root.schedule.Execute(() =>
            {
                if (Time.unscaledTime < nextTick)
                    return;

                while (idx < _statBoxes.Length && _statBoxes[idx] == null) idx++;
                if (idx < _statBoxes.Length)
                {
                    PlayElementGlitch(_statBoxes[idx], 0.7f);
                    idx++;
                    nextTick = Time.unscaledTime + 0.045f;
                    return;
                }

                PauseItem(ref _statsRevealSchedule);
                onDone?.Invoke();
            }).Every(0);
        }

        private void AnimateStatsStepped(CharacterDefinition character, Action onDone)
        {
            PauseItem(ref _statsStepSchedule);

            if (!HasCharacterStats(character) || _root == null)
            {
                onDone?.Invoke();
                return;
            }

            bool isRandomStats = character.randomizeInitialStats;
            bool isRandomCorruption = character.randomizeCorruption;

            float targetClimate = isRandomStats ? 50f : Mathf.Clamp(character.initialStats.climaticChanges, 0, 100);
            float targetEconomy = isRandomStats ? 50f : Mathf.Clamp(character.initialStats.economy, 0, 100);
            float targetRelations = isRandomStats ? 50f : Mathf.Clamp(character.initialStats.internationalRelations, 0, 100);
            float targetPeople = isRandomStats ? 50f : Mathf.Clamp(character.initialStats.popularApproval, 0, 100);
            float targetCorruption = isRandomCorruption ? 25f : Mathf.Clamp(character.initialStats.corruption, 0, 100);

            float startClimate = _displayedClimate;
            float startEconomy = _displayedEconomy;
            float startRelations = _displayedRelations;
            float startPeople = _displayedPeople;
            float startCorruption = _displayedCorruption;

            const int totalSteps = 6;
            int currentStep = 0;
            float nextTick = Time.unscaledTime + 0.065f;

            _statsStepSchedule = _root.schedule.Execute(() =>
            {
                if (Time.unscaledTime < nextTick)
                    return;

                currentStep++;
                float ratio = (float)currentStep / totalSteps;
                bool isLast = currentStep >= totalSteps;

                _displayedClimate = isLast ? targetClimate : SnapStep5(Mathf.Lerp(startClimate, targetClimate, ratio));
                _displayedEconomy = isLast ? targetEconomy : SnapStep5(Mathf.Lerp(startEconomy, targetEconomy, ratio));
                _displayedRelations = isLast ? targetRelations : SnapStep5(Mathf.Lerp(startRelations, targetRelations, ratio));
                _displayedPeople = isLast ? targetPeople : SnapStep5(Mathf.Lerp(startPeople, targetPeople, ratio));
                _displayedCorruption = isLast ? targetCorruption : SnapStep5(Mathf.Lerp(startCorruption, targetCorruption, ratio));

                ApplyStatVisual(_fillClimate, _statClimate, _displayedClimate, isRandomStats);
                ApplyStatVisual(_fillEconomy, _statEconomy, _displayedEconomy, isRandomStats);
                ApplyStatVisual(_fillRelations, _statRelations, _displayedRelations, isRandomStats);
                ApplyStatVisual(_fillPeople, _statPeople, _displayedPeople, isRandomStats);
                ApplyStatVisual(_fillCorruption, _statCorruption, _displayedCorruption, isRandomCorruption);

                if (isLast)
                {
                    PauseItem(ref _statsStepSchedule);
                    onDone?.Invoke();
                }
                else
                {
                    nextTick = Time.unscaledTime + 0.065f;
                }
            }).Every(0);
        }

        private void RevealTricksSequentially(List<VisualElement> perksNodes, List<VisualElement> contactsNodes)
        {
            var steps = new List<Action>();

            if (_trickRows[0] != null)
            {
                VisualElement firstPerk = perksNodes.Count > 0 ? perksNodes[0] : null;
                steps.Add(() =>
                {
                    SetHidden(_trickRows[0], false);
                    RevealTrickNode(firstPerk);
                });
                for (int i = 1; i < perksNodes.Count; i++)
                {
                    var node = perksNodes[i];
                    steps.Add(() => RevealTrickNode(node));
                }
            }

            if (_trickRows[1] != null)
            {
                VisualElement firstContact = contactsNodes.Count > 0 ? contactsNodes[0] : null;
                steps.Add(() =>
                {
                    SetHidden(_trickRows[1], false);
                    RevealTrickNode(firstContact);
                });
                for (int i = 1; i < contactsNodes.Count; i++)
                {
                    var node = contactsNodes[i];
                    steps.Add(() => RevealTrickNode(node));
                }
            }

            if (steps.Count == 0 || _root == null)
                return;

            steps[0]();
            int sIdx = 1;
            if (sIdx >= steps.Count)
                return;

            float nextTick = Time.unscaledTime + 0.06f;
            _tricksRevealSchedule = _root.schedule.Execute(() =>
            {
                if (Time.unscaledTime < nextTick)
                    return;

                steps[sIdx]();
                sIdx++;

                if (sIdx >= steps.Count)
                {
                    PauseItem(ref _tricksRevealSchedule);
                }
                else
                {
                    nextTick = Time.unscaledTime + 0.06f;
                }
            }).Every(0);
        }

        private static bool HasCharacterStats(CharacterDefinition character)
        {
            return character != null &&
                   (character.overrideInitialStats || character.randomizeInitialStats) &&
                   character.initialStats != null;
        }

        private static float SnapStep5(float value)
        {
            return Mathf.Round(value / 5f) * 5f;
        }

        private void ResetStatsVisualToZero()
        {
            PauseItem(ref _statsDelaySchedule);
            PauseItem(ref _statsRevealSchedule);
            PauseItem(ref _statsStepSchedule);

            _displayedClimate = 0f;
            _displayedEconomy = 0f;
            _displayedRelations = 0f;
            _displayedPeople = 0f;
            _displayedCorruption = 0f;

            ApplyStatVisual(_fillClimate, _statClimate, 0f, false);
            ApplyStatVisual(_fillEconomy, _statEconomy, 0f, false);
            ApplyStatVisual(_fillRelations, _statRelations, 0f, false);
            ApplyStatVisual(_fillPeople, _statPeople, 0f, false);
            ApplyStatVisual(_fillCorruption, _statCorruption, 0f, false);
        }

        private static void ApplyStatVisual(VisualElement fill, Label valLabel, float percent, bool isUnknown)
        {
            if (fill != null) fill.style.height = Length.Percent(percent);
            if (valLabel != null) valLabel.text = isUnknown ? "??" : $"{Mathf.RoundToInt(percent)}%";
        }

        // ---------------------------------------------------------------------
        // Truques de Campanha & Tooltip Animado Ancorado
        // ---------------------------------------------------------------------

        private void PopulateTricksHidden(
            CharacterDefinition character,
            out List<VisualElement> perksNodes,
            out List<VisualElement> contactsNodes)
        {
            perksNodes = new List<VisualElement>();
            contactsNodes = new List<VisualElement>();

            ClearAllTrickHovers();

            if (_perksRow != null)
            {
                CleanupChildGlitchOverlays(_perksRow);
                _perksRow.Clear();
            }
            if (_contactsRow != null)
            {
                CleanupChildGlitchOverlays(_contactsRow);
                _contactsRow.Clear();
            }

            if (character == null)
                return;

            // Perks iniciais
            if (_perksRow != null)
            {
                if (character.startingPerks != null)
                {
                    foreach (var perk in character.startingPerks)
                    {
                        if (perk == null) continue;
                        string title = !string.IsNullOrEmpty(perk.title) ? perk.title : perk.name;
                        perksNodes.Add(AddTrickIcon(_perksRow, perk.icon, title, perk.description, null, null));
                    }
                }
                if (character.startingPerkIds != null)
                {
                    foreach (var pid in character.startingPerkIds)
                    {
                        if (string.IsNullOrEmpty(pid)) continue;
                        perksNodes.Add(AddTrickIcon(_perksRow, null, pid, string.Empty, "P", null));
                    }
                }
                if (character.randomStartingPerksCount > 0)
                {
                    perksNodes.Add(AddTrickIcon(_perksRow, null, "Perk Aleatório",
                        $"Sorteia {character.randomStartingPerksCount} perk(s) no início da partida.",
                        "?", character.randomStartingPerksCount > 1 ? $"{character.randomStartingPerksCount}x" : null));
                }
                if (perksNodes.Count == 0)
                {
                    perksNodes.Add(AddNoneLabel(_perksRow));
                }
            }

            // Contatos iniciais (ações do Flip-Phone)
            if (_contactsRow != null)
            {
                var shown = new HashSet<FlipPhoneActionDefinition>();

                if (character.startingActionCharges != null)
                {
                    foreach (var charge in character.startingActionCharges)
                    {
                        if (charge.action == null) continue;
                        shown.Add(charge.action);
                        contactsNodes.Add(AddContactIcon(charge.action, charge.charges));
                    }
                }
                if (character.extraUnlockedActions != null)
                {
                    foreach (var act in character.extraUnlockedActions)
                    {
                        if (act == null || !shown.Add(act)) continue;
                        contactsNodes.Add(AddContactIcon(act, 0));
                    }
                }
                if (character.extraUnlockedActionIds != null)
                {
                    foreach (var aid in character.extraUnlockedActionIds)
                    {
                        if (string.IsNullOrEmpty(aid)) continue;
                        contactsNodes.Add(AddTrickIcon(_contactsRow, null, aid, string.Empty, "C", null));
                    }
                }
                if (character.randomStartingActionsCount > 0)
                {
                    contactsNodes.Add(AddTrickIcon(_contactsRow, null, "Contato Aleatório",
                        $"Sorteia {character.randomStartingActionsCount} contato(s) no início da partida.",
                        "?", character.randomStartingActionsCount > 1 ? $"{character.randomStartingActionsCount}x" : null));
                }
                if (contactsNodes.Count == 0)
                {
                    contactsNodes.Add(AddNoneLabel(_contactsRow));
                }
            }
        }

        private VisualElement AddContactIcon(FlipPhoneActionDefinition action, int charges)
        {
            string title = !string.IsNullOrEmpty(action.displayName) ? action.displayName : action.name;
            return AddTrickIcon(_contactsRow, action.icon, title, action.description, null,
                charges > 1 ? $"{charges}x" : null);
        }

        private static Label AddNoneLabel(VisualElement row)
        {
            var none = new Label("NENHUM");
            none.AddToClassList("trick-none");
            none.AddToClassList(HiddenClass);
            none.pickingMode = PickingMode.Ignore;
            row.Add(none);
            return none;
        }

        private VisualElement AddTrickIcon(
            VisualElement row,
            Sprite icon,
            string title,
            string description,
            string fallbackText,
            string badge)
        {
            var slot = new VisualElement();
            slot.AddToClassList("trick-icon");
            slot.AddToClassList(HiddenClass);
            slot.pickingMode = PickingMode.Position;

            if (icon != null)
            {
                slot.style.backgroundImage = new StyleBackground(icon);
            }
            else
            {
                var txt = new Label(string.IsNullOrEmpty(fallbackText)
                    ? (string.IsNullOrEmpty(title) ? "?" : title.Substring(0, 1).ToUpperInvariant())
                    : fallbackText);
                txt.AddToClassList("trick-icon-text");
                txt.pickingMode = PickingMode.Ignore;
                slot.Add(txt);
            }

            if (!string.IsNullOrEmpty(badge))
            {
                var b = new Label(badge);
                b.AddToClassList("trick-icon-charges");
                b.pickingMode = PickingMode.Ignore;
                slot.Add(b);
            }

            string tip = string.IsNullOrEmpty(description)
                ? title
                : $"{title}: {description}";

            slot.RegisterCallback<PointerEnterEvent>(_ =>
            {
                if (!_isInteractable) return;
                ClearAllTrickHovers();
                slot.AddToClassList(HoveredClass);
                ShowTrickTooltipAnimated(tip);
            });
            slot.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                slot.RemoveFromClassList(HoveredClass);
                HideTrickTooltip();
            });

            row.Add(slot);
            return slot;
        }

        private void ClearAllTrickHovers()
        {
            if (_tricksContainer != null)
            {
                _tricksContainer.Query<VisualElement>(className: HoveredClass).ForEach(node =>
                {
                    node.RemoveFromClassList(HoveredClass);
                });
            }
            HideTrickTooltip();
        }

        private void ShowTrickTooltipAnimated(string rawText)
        {
            if (_trickTooltip == null)
                return;

            HideTrickTooltip();

            string text = SanitizeRetroText(rawText);
            if (string.IsNullOrEmpty(text))
                return;

            _trickTooltip.enableRichText = true;
            _trickTooltip.text = $"<color=#00000000>{EscapeRichText(text)}</color>";
            _trickTooltip.style.display = DisplayStyle.Flex;
            _trickTooltip.style.visibility = Visibility.Hidden;
            _trickTooltip.style.top = StyleKeyword.Null;
            _trickTooltip.style.bottom = StyleKeyword.Null;
            _trickTooltip.style.maxHeight = StyleKeyword.Null;
            _trickTooltip.style.overflow = StyleKeyword.Null;

            bool layoutReady = false;
            float fullH = 0f;
            int hStep = 0;
            const int heightSteps = 4;
            float waitStart = Time.unscaledTime;
            float nextTick = 0f;

            _tooltipHeightSchedule = _trickTooltip.schedule.Execute(() =>
            {
                if (!layoutReady)
                {
                    float rh = _trickTooltip.resolvedStyle.height;
                    if (rh <= 1f && Time.unscaledTime - waitStart < 0.12f)
                        return;

                    fullH = rh > 1f ? rh : 48f;
                    layoutReady = true;

                    // Trava o topo durante maxHeight para evitar salto vertical (tooltip bottom: 100%)
                    _trickTooltip.style.top = Length.Pixels(_trickTooltip.layout.y);
                    _trickTooltip.style.bottom = StyleKeyword.Auto;
                    _trickTooltip.style.overflow = Overflow.Hidden;
                    _trickTooltip.style.maxHeight = Length.Pixels(0f);
                    _trickTooltip.style.visibility = Visibility.Visible;
                    nextTick = Time.unscaledTime + 0.035f;
                    return;
                }

                if (Time.unscaledTime < nextTick)
                    return;

                hStep++;
                _trickTooltip.style.maxHeight = Length.Pixels(Mathf.Ceil((fullH * hStep) / heightSteps));

                if (hStep < heightSteps)
                {
                    nextTick = Time.unscaledTime + 0.035f;
                    return;
                }

                PauseItem(ref _tooltipHeightSchedule);
                _trickTooltip.style.maxHeight = StyleKeyword.Null;
                _trickTooltip.style.top = StyleKeyword.Null;
                _trickTooltip.style.bottom = StyleKeyword.Null;
                _trickTooltip.style.overflow = StyleKeyword.Null;

                int chars = 0;
                float charTick = Time.unscaledTime;
                _tooltipTypewriterSchedule = _trickTooltip.schedule.Execute(() =>
                {
                    if (Time.unscaledTime < charTick)
                        return;

                    chars = Mathf.Min(text.Length, chars + 6);
                    _trickTooltip.text = BuildHiddenTailRichText(text, chars);

                    if (chars >= text.Length)
                    {
                        PauseItem(ref _tooltipTypewriterSchedule);
                        _trickTooltip.text = text;
                    }
                    else
                    {
                        charTick = Time.unscaledTime + 0.025f;
                    }
                }).Every(0);
            }).Every(0);
        }

        private void HideTrickTooltip()
        {
            PauseItem(ref _tooltipHeightSchedule);
            PauseItem(ref _tooltipTypewriterSchedule);

            if (_trickTooltip == null)
                return;

            _trickTooltip.style.display = DisplayStyle.None;
            _trickTooltip.style.visibility = StyleKeyword.Null;
            _trickTooltip.style.maxHeight = StyleKeyword.Null;
            _trickTooltip.style.top = StyleKeyword.Null;
            _trickTooltip.style.bottom = StyleKeyword.Null;
            _trickTooltip.style.overflow = StyleKeyword.Null;
            _trickTooltip.text = string.Empty;
        }

        // ---------------------------------------------------------------------
        // Typewriter Zero Layout Shift (<color=#00000000>) & Áudio
        // ---------------------------------------------------------------------

        public void PlayTypewriterSound()
        {
            if (typewriterSound == null) return;
            if (Time.unscaledTime - _lastTypewriterSoundTime < minTypewriterSoundInterval) return;
            _lastTypewriterSoundTime = Time.unscaledTime;

            EnsureAudioSource();
            if (audioSource == null) return;

            float originalPitch = audioSource.pitch;
            audioSource.pitch = UnityEngine.Random.Range(typewriterPitchVariation.x, typewriterPitchVariation.y);
            audioSource.PlayOneShot(typewriterSound, typewriterSoundVolume);
            audioSource.pitch = originalPitch;
        }

        private void PlayTypewriterChunks(Label label, string fullText, int chunkSize, float intervalSec, Action onDone = null)
        {
            if (label == null)
            {
                onDone?.Invoke();
                return;
            }

            if (_activeTypewriters.TryGetValue(label, out var prevSchedule) && prevSchedule != null)
            {
                prevSchedule.Pause();
                _activeTypewriters.Remove(label);
            }

            SetHidden(label, false);

            if (string.IsNullOrEmpty(fullText))
            {
                label.text = string.Empty;
                onDone?.Invoke();
                return;
            }

            label.enableRichText = true;
            int count = 0;
            label.text = BuildHiddenTailRichText(fullText, 0);
            float nextTick = Time.unscaledTime + intervalSec;

            var schedule = label.schedule.Execute(() =>
            {
                if (Time.unscaledTime < nextTick)
                    return;

                int prevCount = count;
                count = Mathf.Min(fullText.Length, count + chunkSize);

                for (int i = prevCount; i < count; i++)
                {
                    if (!char.IsWhiteSpace(fullText[i]))
                    {
                        PlayTypewriterSound();
                        break;
                    }
                }

                if (count >= fullText.Length)
                {
                    label.text = fullText;
                    if (_activeTypewriters.TryGetValue(label, out var s) && s != null)
                    {
                        s.Pause();
                        _activeTypewriters.Remove(label);
                    }
                    onDone?.Invoke();
                }
                else
                {
                    label.text = BuildHiddenTailRichText(fullText, count);
                    nextTick = Time.unscaledTime + intervalSec;
                }
            }).Every(0);

            _activeTypewriters[label] = schedule;
        }

        private static string EscapeRichText(string text)
        {
            return string.IsNullOrEmpty(text) ? string.Empty : text.Replace("<", "‹").Replace(">", "›");
        }

        private static string BuildHiddenTailRichText(string fullText, int visibleCount)
        {
            string safe = EscapeRichText(fullText);
            if (visibleCount >= safe.Length)
                return safe;

            string visible = safe.Substring(0, visibleCount);
            string hidden = safe.Substring(visibleCount);
            return $"{visible}<color=#00000000>{hidden}</color>";
        }

        private void StopAllTypewriters()
        {
            foreach (var kvp in _activeTypewriters)
            {
                kvp.Value?.Pause();
            }
            _activeTypewriters.Clear();
        }

        // ---------------------------------------------------------------------
        // Limpeza & Helpers
        // ---------------------------------------------------------------------

        private void RevealTrickNode(VisualElement node)
        {
            if (node == null) return;
            if (node.ClassListContains("trick-icon"))
                PlayElementGlitch(node, 0.55f);
            else
                SetHidden(node, false);
        }

        private void CleanupChildGlitchOverlays(VisualElement container)
        {
            if (container == null) return;
            int count = container.childCount;
            for (int i = 0; i < count; i++)
            {
                var child = container[i];
                StopElementGlitch(child);
                _glitchOverlays.Remove(child);
            }
        }

        private GlitchOverlayRefs GetOrCreateGlitchOverlay(VisualElement host)
        {
            if (_glitchOverlays.TryGetValue(host, out var existing) && existing != null && existing.Overlay != null)
                return existing;

            var overlay = new VisualElement { pickingMode = PickingMode.Ignore };
            overlay.AddToClassList("portrait-glitch-overlay");

            var noise = new VisualElement { pickingMode = PickingMode.Ignore };
            noise.AddToClassList("portrait-noise-layer");
            overlay.Add(noise);

            var refs = new GlitchOverlayRefs
            {
                Overlay = overlay,
                NoiseLayer = noise
            };

            for (int i = 0; i < 3; i++)
            {
                var band = new VisualElement { pickingMode = PickingMode.Ignore };
                band.AddToClassList("glitch-band");
                overlay.Add(band);
                refs.Bands[i] = band;
            }

            host.Add(overlay);
            _glitchOverlays[host] = refs;
            return refs;
        }

        private void PlayElementGlitch(VisualElement host, float jitterScale)
        {
            if (host == null) return;

            StopElementGlitch(host);
            SetHidden(host, false);

            if (_root == null) return;

            var refs = GetOrCreateGlitchOverlay(host);
            EnsureNoiseTexture();
            RegenerateNoiseTexture();

            if (refs.NoiseLayer != null && _portraitNoiseTex != null)
            {
                refs.NoiseLayer.style.backgroundImage = new StyleBackground(_portraitNoiseTex);
            }

            refs.Overlay.style.display = DisplayStyle.Flex;
            refs.Overlay.BringToFront();

            int frame = 0;
            ApplyElementGlitchFrame(host, refs, frame, jitterScale);
            float nextTick = Time.unscaledTime + 0.026f;

            var schedule = host.schedule.Execute(() =>
            {
                if (Time.unscaledTime < nextTick)
                    return;

                frame++;
                if (frame < 4)
                {
                    if (frame <= 2) RegenerateNoiseTexture();
                    ApplyElementGlitchFrame(host, refs, frame, jitterScale);
                    nextTick = Time.unscaledTime + 0.026f;
                    return;
                }

                StopElementGlitch(host);
            }).Every(0);

            _activeGlitches[host] = schedule;
        }

        private static void ApplyElementGlitchFrame(VisualElement host, GlitchOverlayRefs refs, int frame, float jitterScale)
        {
            Color dark = new Color(30f / 255f, 58f / 255f, 138f / 255f, 0.72f);
            Color bright = new Color(37f / 255f, 99f / 255f, 235f / 255f, 0.68f);
            Color light = new Color(244f / 255f, 246f / 255f, 249f / 255f, 0.85f);

            switch (frame)
            {
                case 0:
                    host.style.translate = new Translate(14f * jitterScale, 0f, 0f);
                    if (refs.NoiseLayer != null) refs.NoiseLayer.style.opacity = 0.72f;
                    SetGlitchBand(refs, 0, true, 16f, Mathf.Max(2f, 18f * jitterScale), dark);
                    SetGlitchBand(refs, 1, true, 46f, Mathf.Max(2f, 10f * jitterScale), light);
                    SetGlitchBand(refs, 2, true, 72f, Mathf.Max(2f, 22f * jitterScale), bright);
                    break;
                case 1:
                    host.style.translate = new Translate(-10f * jitterScale, 0f, 0f);
                    if (refs.NoiseLayer != null) refs.NoiseLayer.style.opacity = 0.52f;
                    SetGlitchBand(refs, 0, true, 8f, Mathf.Max(2f, 14f * jitterScale), bright);
                    SetGlitchBand(refs, 1, true, 34f, Mathf.Max(2f, 20f * jitterScale), dark);
                    SetGlitchBand(refs, 2, true, 82f, Mathf.Max(2f, 12f * jitterScale), light);
                    break;
                case 2:
                    host.style.translate = new Translate(6f * jitterScale, 0f, 0f);
                    if (refs.NoiseLayer != null) refs.NoiseLayer.style.opacity = 0.30f;
                    SetGlitchBand(refs, 0, true, 26f, Mathf.Max(2f, 10f * jitterScale), light);
                    SetGlitchBand(refs, 1, true, 64f, Mathf.Max(2f, 8f * jitterScale), bright);
                    SetGlitchBand(refs, 2, false, 0f, 0f, Color.clear);
                    break;
                default:
                    host.style.translate = new Translate(-3f * jitterScale, 0f, 0f);
                    if (refs.NoiseLayer != null) refs.NoiseLayer.style.opacity = 0.14f;
                    SetGlitchBand(refs, 0, true, 52f, Mathf.Max(2f, 5f * jitterScale), bright);
                    SetGlitchBand(refs, 1, false, 0f, 0f, Color.clear);
                    SetGlitchBand(refs, 2, false, 0f, 0f, Color.clear);
                    break;
            }
        }

        private static void SetGlitchBand(GlitchOverlayRefs refs, int index, bool visible, float topPercent, float heightPx, Color color)
        {
            if (refs == null || index < 0 || index >= refs.Bands.Length) return;
            var band = refs.Bands[index];
            if (band == null) return;

            if (!visible)
            {
                band.style.display = DisplayStyle.None;
                return;
            }

            band.style.display = DisplayStyle.Flex;
            band.style.top = Length.Percent(topPercent);
            band.style.height = Length.Pixels(heightPx);
            band.style.backgroundColor = new StyleColor(color);
        }

        private void StopElementGlitch(VisualElement host)
        {
            if (host == null) return;

            if (_activeGlitches.TryGetValue(host, out var sched) && sched != null)
            {
                sched.Pause();
            }
            _activeGlitches.Remove(host);

            host.style.translate = StyleKeyword.Null;

            if (_glitchOverlays.TryGetValue(host, out var refs) && refs != null)
            {
                if (refs.Overlay != null) refs.Overlay.style.display = DisplayStyle.None;
                if (refs.NoiseLayer != null) refs.NoiseLayer.style.opacity = StyleKeyword.Null;
                for (int i = 0; i < refs.Bands.Length; i++)
                {
                    var band = refs.Bands[i];
                    if (band == null) continue;
                    band.style.display = DisplayStyle.None;
                    band.style.top = StyleKeyword.Null;
                    band.style.height = StyleKeyword.Null;
                    band.style.backgroundColor = StyleKeyword.Null;
                }
            }
        }

        private void StopAllElementGlitches()
        {
            var keys = new List<VisualElement>(_activeGlitches.Keys);
            for (int i = 0; i < keys.Count; i++)
            {
                StopElementGlitch(keys[i]);
            }
            _activeGlitches.Clear();
        }

        private void EnsureNoiseTexture()
        {
            const int size = 64;
            if (_portraitNoiseTex != null) return;

            _portraitNoiseTex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Repeat,
                hideFlags = HideFlags.HideAndDontSave
            };
            _noisePixels = new Color32[size * size];
        }

        private void RegenerateNoiseTexture()
        {
            if (_portraitNoiseTex == null || _noisePixels == null) return;

            var ink = new Color32(15, 23, 42, 210);
            var accent = new Color32(30, 58, 138, 190);
            var light = new Color32(203, 213, 225, 220);
            var clear = new Color32(0, 0, 0, 0);

            for (int i = 0; i < _noisePixels.Length; i++)
            {
                int r = UnityEngine.Random.Range(0, 100);
                if (r < 18) _noisePixels[i] = ink;
                else if (r < 40) _noisePixels[i] = accent;
                else if (r < 65) _noisePixels[i] = light;
                else _noisePixels[i] = clear;
            }

            _portraitNoiseTex.SetPixels32(_noisePixels);
            _portraitNoiseTex.Apply(false, false);
        }

        private void StopPhase2Only()
        {
            StopAllTypewriters();
            StopAllElementGlitches();
            PauseItem(ref _statsDelaySchedule);
            PauseItem(ref _statsRevealSchedule);
            PauseItem(ref _statsStepSchedule);
            PauseItem(ref _tricksRevealSchedule);
        }

        private void StopPhase1AndPhase2Only()
        {
            PauseItem(ref _bootSchedule);
            StopPhase2Only();
        }

        private void StopAllAnimationsAndCleanStyles()
        {
            PauseItem(ref _carouselSchedule);
            PauseItem(ref _arrowFlashSchedule);
            StopPhase1AndPhase2Only();
            ClearAllTrickHovers();
            ResetCarouselTransforms();
            _isAnimating = false;

            if (_bootCurtain != null)
            {
                _bootCurtain.style.display = DisplayStyle.None;
                _bootCurtain.style.height = StyleKeyword.Null;
            }
        }

        private static void PauseItem(ref IVisualElementScheduledItem item)
        {
            if (item != null)
            {
                item.Pause();
                item = null;
            }
        }

        private static void SetHidden(VisualElement element, bool hidden)
        {
            if (element == null) return;
            element.EnableInClassList(HiddenClass, hidden);
        }

        /// <summary>
        /// Normaliza e remove diacríticos/acentos e caracteres especiais não suportados nativamente
        /// pela fonte RETROTECH (8-bit ASCII), evitando acionamento de fonte de fallback do TextCore
        /// que causa deslocamento vertical / offsets de altura indesejados nas linhas de texto.
        /// </summary>
        public static string SanitizeRetroText(string text)
        {
            if (string.IsNullOrEmpty(text))
                return string.Empty;

            text = text.Replace('•', '-');

            string normalized = text.Normalize(System.Text.NormalizationForm.FormD);
            var sb = new System.Text.StringBuilder(normalized.Length);

            for (int i = 0; i < normalized.Length; i++)
            {
                char c = normalized[i];
                var category = System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c);
                if (category != System.Globalization.UnicodeCategory.NonSpacingMark)
                {
                    sb.Append(c);
                }
            }

            return sb.ToString().Normalize(System.Text.NormalizationForm.FormC);
        }
    }
}
